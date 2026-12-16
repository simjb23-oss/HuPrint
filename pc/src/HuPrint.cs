// HuPrint (휴프린트) v1.0 — 有道(유다오) 口袋 프린터를 로그인 없이 PC 블루투스로 바로 쓰는 프로그램
// 원칙: 인터넷 연결 없음 · 설치 없이 exe 하나 · 윈도우 기본 블루투스만 쓴다
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle("HuPrint")]
[assembly: AssemblyVersion("1.0.1.0")]
[assembly: AssemblyFileVersion("1.0.1.0")]
[assembly: AssemblyCompany("Hurom")]
[assembly: AssemblyProduct("HuPrint 휴프린트")]

public class HuApp : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest") { Environment.Exit(SelfTest.Run(args.Length > 1 ? args[1] : null)); return; }
        HuApp app = new HuApp();
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--print-file") MainWin.AutoFileArg = args[i + 1];
        MainWin mw = new MainWin();
        if (args.Length > 1 && args[0] == "--demo") mw.DemoDir = args[1];   // 양식마다 미리보기 PNG 를 찍고 닫는다(시험용)
        // 자동 인쇄: HuPrint.exe --print-file 글.txt [--style head,box] [--dry 그림.png] — 저장해 둔 「내 프린터」로 찍고 닫는다(회의 자동 인쇄에 씀)
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--print-file") mw.AutoFile = args[i + 1];
            if (args[i] == "--style") mw.AutoStyle = args[i + 1];
            if (args[i] == "--dry") mw.AutoDry = args[i + 1];
        }
        if (mw.AutoFile != null) { mw.ShowInTaskbar = false; mw.ShowActivated = false; mw.WindowStartupLocation = WindowStartupLocation.Manual; mw.Left = -20000; mw.Top = -20000; }
        app.Run(mw);
    }
}

public class MainWin : Window
{
    static SolidColorBrush B(byte r, byte g, byte b) { return new SolidColorBrush(Color.FromRgb(r, g, b)); }
    static readonly Brush Green = B(95, 168, 0), Light = B(246, 250, 240), Line = B(214, 230, 196), Dark = B(40, 48, 32), Gray = B(110, 120, 100);

    Ble ble;
    List<Found> found = new List<Found>();
    ComboBox devBox = new ComboBox();
    Button scanBtn, connBtn, printBtn;
    TextBlock devState = new TextBlock(), msg = new TextBlock();
    TabControl tabs = new TabControl();
    TextBox textBox = new TextBox();
    Slider fontSize = new Slider(), bright = new Slider();
    CheckBox boldChk = new CheckBox(), centerChk = new CheckBox(), rotateChk = new CheckBox(), ditherChk = new CheckBox(), qrChk;
    // 글꼴 · 꾸미기 · 양식 (유다오 앱의 글꼴 · 양식을 따라)
    ComboBox fontBox = new ComboBox(), alignBox = new ComboBox(), tplBox = new ComboBox();
    CheckBox italicChk = new CheckBox { Content = "기울임" }, underChk = new CheckBox { Content = "밑줄" }, headChk = new CheckBox { Content = "첫 줄 제목 띠" },
        boxChk = new CheckBox { Content = "테두리" }, bannerChk = new CheckBox { Content = "큰 글씨 띠(옆으로 길게)" }, invertChk = new CheckBox { Content = "흑백 뒤집기" };
    Slider lineGap = new Slider();
    TextBox qrBox = new TextBox();
    ComboBox frameBox = new ComboBox(), bgBox = new ComboBox(), tplCat = new ComboBox();
    static readonly string Symbols = "★☆♥♡☺☻☀☁☂☃✿❀♪♫✔✘☐☑➜➤✈☕✉☎⌚⚑⚠✂✏♨☘♠♣♦♤◆◇●○■□▲△▼▽※〒♀♂∞";
    static readonly string[] FontPrefer = { "맑은 고딕", "Malgun Gothic", "나눔고딕", "NanumGothic", "나눔명조", "나눔손글씨 펜", "나눔손글씨 붓", "나눔스퀘어", "배달의민족 주아", "배달의민족 도현", "굴림", "Gulim", "돋움", "Dotum", "바탕", "Batang", "궁서", "Gungsuh", "휴먼명조", "HY견고딕", "HY헤드라인M", "Segoe UI", "Arial", "Consolas", "Comic Sans MS", "Impact" };
    static readonly string[][] Templates = {
        new[] { "할 일 목록", "오늘 할 일\n☐ \n☐ \n☐ \n☐ ", "head" },
        new[] { "회의 메모", "회의 메모\n일시: {date}\n장소: \n참석: \n\n■ 내용\n- \n- \n\n■ 할 일\n☐ \n☐ ", "head" },
        new[] { "장보기 목록", "장보기\n☐ \n☐ \n☐ \n☐ \n☐ ", "head" },
        new[] { "메모지(테두리)", "메모\n\n", "box" },
        new[] { "포스트잇 한 줄", "잊지 마세요!", "box,center,big" },
        new[] { "이름표", "홍길동\n휴롬 · 부서", "box,center,big" },
        new[] { "큰 글씨 띠", "휴롬 슬로우 주서", "banner" },
        new[] { "택배 · 보관 라벨", "받는 분: \n연락처: \n내용물: \n날짜: {date}", "box" },
        new[] { "오늘의 한 줄", "{date}\n오늘의 한 줄\n\n", "head,center" },
        new[] { "레시피 카드", "레시피\n재료\n- \n- \n\n만드는 법\n1. \n2. \n3. ", "head" },
        // ── 계획 · 기록
        new[] { "주간 계획표", "이번 주 계획\n월  ☐ \n화  ☐ \n수  ☐ \n목  ☐ \n금  ☐ \n토  ☐ \n일  ☐ ", "head,lines" },
        new[] { "하루 시간표", "{date} 일정\n09:00 \n10:00 \n11:00 \n12:00 점심\n13:00 \n14:00 \n15:00 \n16:00 \n17:00 \n18:00 ", "head,lines" },
        new[] { "습관 체크 (7일)", "습관 체크\n물 2L      ☐☐☐☐☐☐☐\n운동 30분  ☐☐☐☐☐☐☐\n책 10쪽    ☐☐☐☐☐☐☐\n일찍 자기  ☐☐☐☐☐☐☐", "head" },
        new[] { "물 마시기", "물 마시기 💧\n☐ 1잔  ☐ 2잔  ☐ 3잔  ☐ 4잔\n☐ 5잔  ☐ 6잔  ☐ 7잔  ☐ 8잔", "head,box" },
        new[] { "약 먹기 체크", "약 먹기\n      아침  점심  저녁\n월   ☐    ☐    ☐\n화   ☐    ☐    ☐\n수   ☐    ☐    ☐\n목   ☐    ☐    ☐\n금   ☐    ☐    ☐\n토   ☐    ☐    ☐\n일   ☐    ☐    ☐", "head" },
        new[] { "운동 기록", "운동 기록 {date}\n종목: \n시간: \n횟수 · 세트: \n느낌: ☆☆☆☆☆", "head,lines" },
        new[] { "독서 기록", "독서 기록\n책: \n지은이: \n읽은 날: {date}\n별점: ☆☆☆☆☆\n\n한 줄 느낌\n", "head,lines" },
        new[] { "가계부 한 장", "가계부 {date}\n수입\n- \n지출\n- \n- \n- \n합계: ", "head,lines" },
        new[] { "영어 단어장", "오늘의 단어\n1. \n2. \n3. \n4. \n5. ", "head,lines" },
        new[] { "공부 계획", "공부 계획\n과목: \n범위: \n목표 시간: \n☐ 개념 \n☐ 문제 \n☐ 오답 정리", "head" },
        // ── 회사
        new[] { "회의 안건", "회의 안건\n{date}\n1. \n2. \n3. \n\n결정 사항\n- ", "head" },
        new[] { "전화 메모", "전화 메모\n받은 때: {date}\n누구: \n연락처: \n용건: \n☐ 다시 전화 부탁 ☐ 다시 전화 옴", "head,box" },
        new[] { "자리 비움", "자리 비움\n\n잠시 자리를 비웠습니다.\n돌아올 시각: ", "box,center,big" },
        new[] { "회의 중", "회의 중\n들어오지 말아 주세요", "box,center,big,invert" },
        new[] { "출장 준비물", "출장 준비물\n☐ 노트북 · 충전기\n☐ 명함\n☐ 신분증 · 여권\n☐ 서류\n☐ 갈아입을 옷\n☐ 세면도구", "head" },
        new[] { "택배 받음 알림", "택배 왔어요 📦\n받는 분: \n받은 날: {date}\n보관 자리: ", "head,box" },
        new[] { "공지", "공지\n\n", "head,box,big" },
        new[] { "명함", "홍길동\n휴롬 · 부서 · 직함\n전화 010-0000-0000\n메일 @hurom.com", "box,center", "https://hurom.com" },
        new[] { "와이파이 안내", "와이파이\n이름: \n비밀번호: ", "head,box,center", "WIFI:T:WPA;S:와이파이이름;P:비밀번호;;" },
        // ── 휴롬 · 주방
        new[] { "주스 레시피 (휴롬)", "오늘의 주스 🍊\n재료\n- 사과 1개\n- 당근 1개\n- 오렌지 1개\n\n착즙 순서\n1. 단단한 재료부터\n2. 부드러운 재료 나중에\n휴롬 슬로우 주서", "head,box" },
        new[] { "냉장고 보관 라벨", "보관 라벨\n내용: \n만든 날: {date}\n먹을 때까지: ", "box" },
        new[] { "유통기한 라벨", "유통기한\n{date}\n까지", "box,center,big" },
        new[] { "도시락 메모", "오늘 도시락 🍱\n- \n- \n맛있게 먹어요!", "head,box" },
        // ── 마음 · 선물
        new[] { "생일 카드", "생일 축하해요! 🎂\n\n늘 건강하고 행복하세요.\n\n- 보내는 사람", "head,box,center" },
        new[] { "고마워요 카드", "고마워요 ♥\n\n\n- ", "box,center,big" },
        new[] { "응원 한마디", "힘내요!\n오늘도 잘하고 있어요 ★", "box,center,big" },
        new[] { "쿠폰", "쿠폰\n\n안마 10분 무료\n\n유효: {date}부터 한 달", "head,box,center" },
        new[] { "사랑의 쪽지", "♡ ♡ ♡\n\n\n♡ ♡ ♡", "box,center,big" },
        new[] { "영수증 모양", "영 수 증\n────────────\n품목            금액\n\n────────────\n합계\n{date}", "center" },
    };
    ComboBox densityBox = new ComboBox(), copiesBox = new ComboBox();
    Image preview = new Image();
    // ── 용지 · 확대 (시험판 5) ──
    // 용지: 이름, 종이 폭 mm, 길이 mm(0 = 내용 따라 늘어나는 연속 용지)
    static readonly object[][] Papers = {
        new object[] { "G4 일반 용지 57mm 연속 (기본)", 57.0, 0.0 },   // G4 일반 감열지 57mm 폭 · 지름 30mm 롤(57×30) — 길이는 롤이 끝날 때까지 연속
        new object[] { "57 × 30mm", 57.0, 30.0 }, new object[] { "57 × 40mm", 57.0, 40.0 }, new object[] { "57 × 50mm", 57.0, 50.0 },
        new object[] { "57 × 80mm", 57.0, 80.0 }, new object[] { "57 × 100mm", 57.0, 100.0 },
        new object[] { "50 × 30mm 라벨", 50.0, 30.0 }, new object[] { "50 × 50mm 라벨", 50.0, 50.0 },
        new object[] { "40 × 30mm 라벨", 40.0, 30.0 }, new object[] { "40 × 60mm 라벨", 40.0, 60.0 },
        new object[] { "30 × 40mm 라벨", 30.0, 40.0 },
    };
    const double FeedMm = 18;   // 프린터가 앞뒤로 더 내보내는 종이(펌웨어 고정, 위 9 · 아래 9 로 본다)
    const double DipPerMm = 96 / 25.4;   // 화면 100% = 실제 mm
    ComboBox paperBox = new ComboBox(), modelBox = new ComboBox();
    TextBlock zoomText = new TextBlock(), paperText = new TextBlock();
    Canvas sheet = new Canvas();
    ScaleTransform zoomT = new ScaleTransform(1, 1);
    ScrollViewer pvScroll;
    double zoom = 1; bool fitWidth = true;
    double paperW = 57, paperL = 0, printMm = 48, contentMm; int contentY;   // 지금 그린 용지
    Point dragFrom; double dragH, dragV; bool dragging;
    TextBlock sizeText = new TextBlock(), picName = new TextBlock();
    ProgressBar bar = new ProgressBar();
    BitmapSource picture;
    byte[] lastRaw; int lastH;
    bool busy;

    public MainWin()
    {
        Title = "휴프린트 — 유다오 미니 프린터 (시험판 5)";
        if (AutoFileArg == null) Proto.Width = 576;   // 처음 켤 때는 G4(576점 · 300dpi) 기준 — 다른 기종을 연결하면 저절로 바뀐다
        Width = 960; Height = 800; MinWidth = 760; MinHeight = 560;
        Background = Light; FontFamily = new FontFamily("Malgun Gothic"); FontSize = 13;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; AllowDrop = true;
        try { Icon = BitmapFrame.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("huprint.png")); } catch { }

        Grid root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 머리
        Border head = new Border { Padding = new Thickness(20, 14, 20, 14) };
        head.Background = new LinearGradientBrush(Color.FromRgb(95, 168, 0), Color.FromRgb(134, 200, 40), 0);
        StackPanel hs = new StackPanel();
        hs.Children.Add(new TextBlock { Text = "휴프린트", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        hs.Children.Add(new TextBlock { Text = "유다오(有道) 미니 프린터를 로그인 없이 PC 블루투스로 바로 — 인터넷 연결 없음", Foreground = B(236, 248, 220) });
        head.Child = hs; root.Children.Add(head);

        // 몸통: 왼쪽 설정 · 오른쪽 미리보기
        Grid body = new Grid { Margin = new Thickness(14) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(body, 1); root.Children.Add(body);

        StackPanel left = new StackPanel();
        ScrollViewer lsv = new ScrollViewer { Content = left, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 14, 0) };
        body.Children.Add(lsv);

        // 1. 프린터
        StackPanel p1 = new StackPanel();
        DockPanel dr = new DockPanel();
        scanBtn = Btn("찾기", false, Scan); DockPanel.SetDock(scanBtn, Dock.Right); dr.Children.Add(scanBtn);
        devBox.SelectionChanged += (s, e) => { if (devBox.SelectedIndex >= 0 && devBox.SelectedIndex < found.Count) SetWidth(found[devBox.SelectedIndex].Name); };
        devBox.Margin = new Thickness(0, 0, 8, 0); devBox.Padding = new Thickness(6, 4, 6, 4); dr.Children.Add(devBox);
        p1.Children.Add(dr);
        DockPanel cr = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        connBtn = Btn("연결", false, ToggleConnect); DockPanel.SetDock(connBtn, Dock.Right); cr.Children.Add(connBtn);
        devState.Foreground = Gray; devState.VerticalAlignment = VerticalAlignment.Center; devState.TextWrapping = TextWrapping.Wrap; devState.Text = "프린터를 켜고 [찾기]를 누르세요.";
        cr.Children.Add(devState);
        p1.Children.Add(cr);
        left.Children.Add(Card("1. 프린터", p1));

        // 2. 내용
        TabItem tText = new TabItem { Header = "  글  " }, tPic = new TabItem { Header = "  그림  " };
        StackPanel ts = new StackPanel { Margin = new Thickness(4, 8, 4, 4) };
        textBox.AcceptsReturn = true; textBox.TextWrapping = TextWrapping.Wrap; textBox.Height = 130; textBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        textBox.Padding = new Thickness(6); textBox.FontSize = 14; textBox.Text = "안녕하세요!\n휴프린트 시험 인쇄입니다.";
        textBox.TextChanged += (s, e) => Render();
        ts.Children.Add(textBox);
        fontSize.Minimum = 14; fontSize.Maximum = 72; fontSize.Value = 26; fontSize.ValueChanged += (s, e) => Render();
        ts.Children.Add(Row("글자 크기", fontSize));
        StackPanel opts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        boldChk.Content = "굵게"; boldChk.IsChecked = true; boldChk.Margin = new Thickness(0, 0, 16, 0); boldChk.Click += (s, e) => Render();
        centerChk.Content = "가운데"; centerChk.Margin = new Thickness(0, 0, 16, 0); centerChk.Click += (s, e) => Render();   // (옛 칸 — 정렬 칸으로 대신해 화면에는 안 넣는다)
        qrChk = new CheckBox { Content = "날짜 · 시각 붙이기" }; qrChk.Click += (s, e) => Render();
        opts.Children.Add(boldChk); opts.Children.Add(italicChk); opts.Children.Add(underChk); opts.Children.Add(qrChk);
        italicChk.Margin = underChk.Margin = new Thickness(0, 0, 16, 0);
        ts.Children.Add(opts);
        // 글꼴: 이 PC 에 있는 것 — 한글 글꼴을 먼저
        HashSet<string> have = new HashSet<string>();
        List<string> fams = new List<string>();
        foreach (FontFamily f in Fonts.SystemFontFamilies)
        {
            string ko = null;
            foreach (KeyValuePair<System.Windows.Markup.XmlLanguage, string> kv in f.FamilyNames) if (kv.Key.IetfLanguageTag.StartsWith("ko")) ko = kv.Value;
            string n = ko ?? f.Source;
            if (have.Add(n)) fams.Add(n);
        }
        List<string> order = FontPrefer.Where(n => have.Contains(n)).ToList();
        order.AddRange(fams.Where(n => !order.Contains(n)).OrderBy(n => System.Text.RegularExpressions.Regex.IsMatch(n, "[가-힣]") ? 0 : 1).ThenBy(n => n));
        foreach (string n in order) fontBox.Items.Add(n);
        fontBox.SelectedIndex = 0; fontBox.MaxDropDownHeight = 360;
        fontBox.SelectionChanged += (s, e) => Render();
        ts.Children.Add(Row("글꼴", fontBox));
        foreach (string a in new[] { "왼쪽", "가운데", "오른쪽" }) alignBox.Items.Add(a);
        alignBox.SelectedIndex = 0; alignBox.SelectionChanged += (s, e) => Render();
        ts.Children.Add(Row("정렬", alignBox));
        lineGap.Minimum = 0.8; lineGap.Maximum = 2.0; lineGap.Value = 1.15; lineGap.ValueChanged += (s, e) => Render();
        ts.Children.Add(Row("줄 간격", lineGap));
        WrapPanel deco = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (CheckBox c in new[] { headChk, boxChk, invertChk, bannerChk }) { c.Margin = new Thickness(0, 0, 14, 4); c.Click += (s, e) => Render(); deco.Children.Add(c); }
        ts.Children.Add(deco);
        foreach (string a in new[] { "실선", "점선", "두 줄", "굵은 선", "물결" }) frameBox.Items.Add(a);
        frameBox.SelectedIndex = 0; frameBox.SelectionChanged += (s, e) => Render();
        ts.Children.Add(Row("테두리 모양", frameBox));
        foreach (string a in new[] { "없음", "줄 공책", "모눈", "점 노트" }) bgBox.Items.Add(a);
        bgBox.SelectedIndex = 0; bgBox.SelectionChanged += (s, e) => Render();
        ts.Children.Add(Row("바탕", bgBox));
        qrBox.Padding = new Thickness(4, 2, 4, 2); qrBox.TextChanged += (s, e) => Render();
        qrBox.ToolTip = "주소 · 와이파이 · 글을 넣으면 아래에 QR 코드가 붙습니다";
        ts.Children.Add(Row("QR 코드", qrBox));
        WrapPanel sym = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (char ch in Symbols)
        {
            string t = ch.ToString();
            Button b = new Button { Content = t, Width = 26, Height = 24, Margin = new Thickness(0, 0, 2, 2), Padding = new Thickness(0), FontSize = 13, Background = Brushes.White, BorderBrush = Line, ToolTip = "넣기" };
            b.Click += (s, e) => { int c = textBox.CaretIndex; textBox.Text = textBox.Text.Insert(c, t); textBox.CaretIndex = c + t.Length; textBox.Focus(); };
            sym.Children.Add(b);
        }
        ts.Children.Add(new TextBlock { Text = "기호 넣기", Foreground = Gray, Margin = new Thickness(0, 6, 0, 0) });
        ts.Children.Add(sym);
        // 양식
        foreach (string[] t in Templates) tplBox.Items.Add(t[0]);
        tplBox.SelectedIndex = 0; tplBox.MaxDropDownHeight = 420;
        DockPanel tp = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        Button useTpl = Btn("양식 넣기", false, UseTemplate); useTpl.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(useTpl, Dock.Right);
        tp.Children.Add(useTpl);
        tp.Children.Add(new TextBlock { Text = "양식", Width = 70, VerticalAlignment = VerticalAlignment.Center });
        tp.Children.Add(tplBox);
        ts.Children.Add(tp);
        tText.Content = ts;

        StackPanel ps = new StackPanel { Margin = new Thickness(4, 8, 4, 4) };
        StackPanel pb = new StackPanel { Orientation = Orientation.Horizontal };
        pb.Children.Add(Btn("그림 열기", false, OpenPicture));
        Button paste = Btn("붙여넣기 (Ctrl+V)", false, PastePicture); paste.Margin = new Thickness(8, 0, 0, 0); pb.Children.Add(paste);
        ps.Children.Add(pb);
        picName.Foreground = Gray; picName.Margin = new Thickness(0, 6, 0, 0); picName.Text = "그림 파일을 창에 끌어 놓아도 됩니다. 화면 캡처 후 Ctrl+V 도 됩니다.";
        picName.TextWrapping = TextWrapping.Wrap; ps.Children.Add(picName);
        bright.Minimum = -80; bright.Maximum = 80; bright.Value = 0; bright.ValueChanged += (s, e) => Render();
        ps.Children.Add(Row("밝기", bright));
        StackPanel po = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        rotateChk.Content = "가로 그림은 세로로 돌리기"; rotateChk.IsChecked = true; rotateChk.Margin = new Thickness(0, 0, 16, 0); rotateChk.Click += (s, e) => Render();
        ditherChk.Content = "사진처럼(점 섞기)"; ditherChk.IsChecked = true; ditherChk.Click += (s, e) => Render();
        po.Children.Add(rotateChk); po.Children.Add(ditherChk);
        ps.Children.Add(po);
        tPic.Content = ps;
        tabs.Items.Add(tText); tabs.Items.Add(tPic);
        tabs.SelectionChanged += (s, e) => { if (e.Source == tabs) Render(); };
        left.Children.Add(Card("2. 내용", tabs));

        // 3. 인쇄
        StackPanel p3 = new StackPanel();
        for (int i = 1; i <= 10; i++) densityBox.Items.Add(i.ToString());
        densityBox.SelectedIndex = 9;
        for (int i = 1; i <= 5; i++) copiesBox.Items.Add(i + "장");
        copiesBox.SelectedIndex = 0;
        StackPanel dsp = new StackPanel { Orientation = Orientation.Horizontal };
        dsp.Children.Add(new TextBlock { Text = "진하기", VerticalAlignment = VerticalAlignment.Center, Width = 60 });
        densityBox.Width = 60; dsp.Children.Add(densityBox);
        dsp.Children.Add(new TextBlock { Text = "   매수", VerticalAlignment = VerticalAlignment.Center, Width = 50 });
        copiesBox.Width = 60; dsp.Children.Add(copiesBox);
        p3.Children.Add(dsp);
        p3.Children.Add(new TextBlock { Text = "긴 그림이 중간에 끊기면 진하기를 5~6 으로 낮춰 보세요.", Foreground = Gray, FontSize = 12, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
        printBtn = Btn("인쇄", true, Print); printBtn.Margin = new Thickness(0, 10, 0, 0); printBtn.FontSize = 16; printBtn.Padding = new Thickness(0, 9, 0, 9);
        p3.Children.Add(printBtn);
        bar.Height = 6; bar.Margin = new Thickness(0, 8, 0, 0); bar.Foreground = Green; bar.Maximum = 1; p3.Children.Add(bar);
        msg.Margin = new Thickness(0, 6, 0, 0); msg.TextWrapping = TextWrapping.Wrap; msg.Foreground = Dark; p3.Children.Add(msg);
        left.Children.Add(Card("3. 인쇄", p3));

        // 미리보기 — 용지 크기(mm) 기준 · 확대
        Border pv = new Border { Background = B(232, 236, 226), CornerRadius = new CornerRadius(10), Padding = new Thickness(12) };
        DockPanel pvd = new DockPanel();
        // 줄 1: 용지 · 기종
        DockPanel pr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        TextBlock pl = new TextBlock { Text = "용지", FontWeight = FontWeights.Bold, Foreground = Dark, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        DockPanel.SetDock(pl, Dock.Left); pr.Children.Add(pl);
        foreach (string m in new[] { "작은 기종 (384점)", "G4 · HD (576점)" }) modelBox.Items.Add(m);
        modelBox.SelectedIndex = Proto.Width >= 576 ? 1 : 0; modelBox.Width = 190; modelBox.Margin = new Thickness(8, 0, 0, 0);
        modelBox.ToolTip = "프린터를 연결하면 저절로 맞춰집니다";
        modelBox.SelectionChanged += (s, e) => { int w = modelBox.SelectedIndex == 1 ? 576 : 384; if (w != Proto.Width) { Proto.Width = w; Render(); } };
        DockPanel.SetDock(modelBox, Dock.Right); pr.Children.Add(modelBox);
        foreach (object[] p in Papers) paperBox.Items.Add((string)p[0]);
        paperBox.SelectedIndex = 0; paperBox.MaxDropDownHeight = 400;
        paperBox.SelectionChanged += (s, e) => { fitWidth = true; Render(); };
        pr.Children.Add(paperBox);
        DockPanel.SetDock(pr, Dock.Top); pvd.Children.Add(pr);
        // 줄 2: 크기 글
        paperText.FontWeight = FontWeights.Bold; paperText.FontSize = 15; paperText.Foreground = Dark;
        DockPanel.SetDock(paperText, Dock.Top); pvd.Children.Add(paperText);
        sizeText.Foreground = Gray; sizeText.Margin = new Thickness(0, 2, 0, 6); sizeText.TextWrapping = TextWrapping.Wrap; DockPanel.SetDock(sizeText, Dock.Top);
        pvd.Children.Add(sizeText);
        // 줄 3: 확대 단추
        StackPanel zr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        Button zOut = Btn("−", false, () => ZoomBy(1 / 1.25, null)); zOut.Width = 34; zOut.Padding = new Thickness(0, 3, 0, 3); zOut.ToolTip = "축소 (Ctrl+휠 · Ctrl+-)";
        Button zIn = Btn("+", false, () => ZoomBy(1.25, null)); zIn.Width = 34; zIn.Padding = new Thickness(0, 3, 0, 3); zIn.ToolTip = "확대 (Ctrl+휠 · Ctrl++)";
        zoomText.Width = 58; zoomText.TextAlignment = TextAlignment.Center; zoomText.VerticalAlignment = VerticalAlignment.Center; zoomText.FontWeight = FontWeights.Bold; zoomText.Foreground = Dark;
        Button zFit = Btn("폭 맞춤", false, () => { fitWidth = true; FitWidth(); }); zFit.Margin = new Thickness(10, 0, 0, 0); zFit.ToolTip = "용지 폭을 미리보기 칸에 맞춥니다 (Ctrl+0)";
        Button z100 = Btn("실제 크기", false, () => SetZoom(1, null)); z100.Margin = new Thickness(6, 0, 0, 0); z100.ToolTip = "100% = 화면에서 실제 mm 크기 (Ctrl+1, 모니터에 따라 조금 다를 수 있습니다)";
        zr.Children.Add(zOut); zr.Children.Add(zoomText); zr.Children.Add(zIn); zr.Children.Add(zFit); zr.Children.Add(z100);
        zr.Children.Add(new TextBlock { Text = "   Ctrl+휠 확대 · 끌어서 옮기기", Foreground = Gray, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        DockPanel.SetDock(zr, Dock.Top); pvd.Children.Add(zr);
        // 용지 그림
        preview.Stretch = Stretch.Fill; RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.NearestNeighbor);
        sheet.Background = Brushes.White; sheet.ClipToBounds = true;
        Border sheetBox = new Border { Child = sheet, LayoutTransform = zoomT, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(24) };
        sheetBox.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 1, Opacity = 0.3 };
        pvScroll = new ScrollViewer { Content = sheetBox, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Cursor = Cursors.Hand, Background = Brushes.Transparent };
        pvScroll.PreviewMouseWheel += (s, e) =>
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
            ZoomBy(Math.Pow(1.15, e.Delta / 120.0), e.GetPosition(pvScroll)); e.Handled = true;
        };
        pvScroll.PreviewMouseLeftButtonDown += (s, e) =>
        {
            if (e.OriginalSource is System.Windows.Controls.Primitives.Thumb || e.OriginalSource is System.Windows.Controls.Primitives.RepeatButton) return;
            dragging = true; dragFrom = e.GetPosition(pvScroll); dragH = pvScroll.HorizontalOffset; dragV = pvScroll.VerticalOffset;
            pvScroll.CaptureMouse(); pvScroll.Cursor = Cursors.SizeAll; e.Handled = true;
        };
        pvScroll.PreviewMouseMove += (s, e) =>
        {
            if (!dragging) return;
            Point p = e.GetPosition(pvScroll);
            pvScroll.ScrollToHorizontalOffset(dragH - (p.X - dragFrom.X)); pvScroll.ScrollToVerticalOffset(dragV - (p.Y - dragFrom.Y));
        };
        pvScroll.PreviewMouseLeftButtonUp += (s, e) => { if (dragging) { dragging = false; pvScroll.ReleaseMouseCapture(); pvScroll.Cursor = Cursors.Hand; } };
        pvScroll.SizeChanged += (s, e) => { if (fitWidth) FitWidth(); };
        pvd.Children.Add(pvScroll);
        pv.Child = pvd;
        Grid.SetColumn(pv, 1); body.Children.Add(pv);

        Border ad = HuromAd.Make(false); Grid.SetRow(ad, 2); root.Children.Add(ad);
        Content = root;

        Drop += (s, e) =>
        {
            string[] f = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (f != null && f.Length > 0) LoadPicture(f[0]);
        };
        PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && !(textBox.IsKeyboardFocusWithin && tabs.SelectedIndex == 0 && !Clipboard.ContainsImage()))
            { if (Clipboard.ContainsImage() || Clipboard.ContainsFileDropList()) { PastePicture(); e.Handled = true; } }
            if (e.Key == Key.P && Keyboard.Modifiers == ModifierKeys.Control) { Print(); e.Handled = true; }
            if (Keyboard.Modifiers == ModifierKeys.Control && !textBox.IsKeyboardFocusWithin && !qrBox.IsKeyboardFocusWithin)
            {
                if (e.Key == Key.OemPlus || e.Key == Key.Add) { ZoomBy(1.25, null); e.Handled = true; }
                else if (e.Key == Key.OemMinus || e.Key == Key.Subtract) { ZoomBy(1 / 1.25, null); e.Handled = true; }
                else if (e.Key == Key.D0 || e.Key == Key.NumPad0) { fitWidth = true; FitWidth(); e.Handled = true; }
                else if (e.Key == Key.D1 || e.Key == Key.NumPad1) { SetZoom(1, null); e.Handled = true; }
            }
        };
        Closing += (s, e) => { if (ble != null) ble.Dispose(); };
        Loaded += (s, e) =>
        {
            Render();
            if (DemoDir != null)
            {
                Directory.CreateDirectory(DemoDir);
                for (int i = 0; i < Templates.Length; i++)
                {
                    tplBox.SelectedIndex = i; UseTemplate();
                    if (lastRaw != null) SavePng(RawToBitmap(lastRaw, Proto.Width, lastH), Path.Combine(DemoDir, "tpl" + i + ".png"));
                }
                // 용지별 창 화면(시험판 5)
                int[][] shots = { new[] { 0, 1 }, new[] { 4, 5 }, new[] { 6, 5 }, new[] { 8, 26 }, new[] { 2, 89 } };
                foreach (int[] sh in shots)
                {
                    paperBox.SelectedIndex = sh[0]; tplBox.SelectedIndex = sh[1] == 89 ? 28 : sh[1]; UseTemplate();
                    if (sh[1] == 89) SetZoom(2.5, null); else { fitWidth = true; }
                    Render(); UpdateLayout(); if (fitWidth) FitWidth(); UpdateLayout();
                    SaveWindow(Path.Combine(DemoDir, "paper" + sh[0] + (sh[1] == 89 ? "_zoom" : "") + ".png"));
                }
                paperBox.SelectedIndex = 0; fitWidth = true;
                Proto.Width = 576; tplBox.SelectedIndex = 1; UseTemplate(); fontBox.SelectedIndex = Math.Min(3, fontBox.Items.Count - 1); italicChk.IsChecked = true; Render();
                SavePng(RawToBitmap(lastRaw, Proto.Width, lastH), Path.Combine(DemoDir, "w576_font.png"));
                File.WriteAllText(Path.Combine(DemoDir, "fonts.txt"), string.Join("\n", fontBox.Items.Cast<string>()));
                Close(); return;
            }
            if (AutoFile != null) { AutoPrint(); return; }
            string mine = MyPrinter();
            Bg(() =>
            {
                bool ok = Ble.HasAdapter();
                Ui(() =>
                {
                    if (!ok) { devState.Text = "이 PC 에서 블루투스를 찾지 못했습니다. 블루투스가 켜져 있는지, 없으면 USB 블루투스 동글을 꽂아 주세요."; return; }
                    if (mine != null) AutoConnect(mine);   // 1.0.1: 한 번 붙은 프린터는 켜면 저절로 다시 연결
                });
            });
        };
    }

    // ── 화면 부품 ──
    Border Card(string title, UIElement content)
    {
        StackPanel s = new StackPanel();
        s.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Bold, FontSize = 14, Foreground = Green, Margin = new Thickness(0, 0, 0, 8) });
        s.Children.Add(content);
        return new Border { Child = s, Background = Brushes.White, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 12) };
    }
    UIElement Row(string label, FrameworkElement c)
    {
        DockPanel d = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        TextBlock t = new TextBlock { Text = label, Width = 70, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(t, Dock.Left); d.Children.Add(t); d.Children.Add(c); return d;
    }
    Button Btn(string text, bool primary, Action a)
    {
        Button b = new Button { Content = text, Padding = new Thickness(14, 5, 14, 5), Cursor = Cursors.Hand };
        b.Background = primary ? Green : B(240, 246, 232); b.Foreground = primary ? Brushes.White : Dark;
        b.BorderBrush = primary ? Green : Line; b.FontWeight = primary ? FontWeights.Bold : FontWeights.Normal;
        b.Click += (s, e) => a();
        return b;
    }
    void Ui(Action a) { Dispatcher.BeginInvoke(a); }
    void Bg(Action a) { Thread t = new Thread(() => { try { a(); } catch (Exception ex) { Ui(() => Say(ex.Message, true)); } }); t.IsBackground = true; t.Start(); }
    void Say(string t, bool bad = false) { msg.Text = t; msg.Foreground = bad ? B(200, 40, 30) : Dark; }

    // ── 프린터 ──
    void Scan()
    {
        if (busy) return;
        busy = true; scanBtn.IsEnabled = false; devState.Text = "주변을 찾는 중… (6초)";
        Bg(() =>
        {
            List<Found> f = null; string err = null;
            try
            {
                List<Found> classic = Ble.PairedClassic();   // 짝지어 둔 클래식 기종(G4 등)
                f = Ble.Scan(6, false);
                if (f.Count == 0 && classic.Count == 0) f = Ble.Scan(4, true).Where(x => x.Name.Length > 0).ToList();
                f = classic.Concat(f.Where(x => !classic.Any(c => c.Name == x.Name))).ToList();
            }
            catch (Exception ex) { err = ex.Message; }
            Ui(() =>
            {
                busy = false; scanBtn.IsEnabled = true;
                if (err != null) { devState.Text = "찾기 실패: " + err; return; }
                found = f; devBox.Items.Clear();
                foreach (Found x in found) devBox.Items.Add((x.Name.Length > 0 ? x.Name : "(이름 없음)") + "  " + (x.RfcommId != null ? "클래식" : x.Address.ToString("X12").Substring(6)) + (x.HasService ? "  ✓프린터" : ""));
                if (found.Count > 0) { devBox.SelectedIndex = 0; devState.Text = found[0].HasService ? "프린터를 찾았습니다. [연결]을 누르세요." : "목록에서 프린터를 고르고 [연결]을 누르세요."; }
                else devState.Text = "프린터가 보이지 않습니다. 켜져 있는지, 휴대폰 앱이 붙잡고 있지 않은지 확인해 주세요.";
            });
        });
    }

    // 1.0.1: 연결이 안 되면 4초 간격으로 저절로 몇 번 더(휴대폰 앱이 잠깐 잡고 있을 때가 많다).
    // BLE 로 안 붙으면 같은 이름으로 짝지어 둔 클래식(SPP) 길도 한 번 본다.
    const int Tries = 4, TryGapMs = 4000;
    const string PhoneHint = "연결이 안 됩니다. 휴대폰 블루투스를 잠깐 꺼 주세요.";
    static Ble ConnectRetry(Found f, Action<int> onTry, out Proto.Status st, out string lastErr)
    {
        st = null; lastErr = null;
        for (int i = 1; i <= Tries; i++)
        {
            if (i > 1) { onTry(i); Thread.Sleep(TryGapMs); }
            List<Found> ways = new List<Found> { f };
            if (f.RfcommId == null)
                try { ways.AddRange(Ble.PairedClassic().Where(c => c.Name == f.Name)); } catch { }
            foreach (Found w in ways)
            {
                Ble b = new Ble();
                try { b.Connect(w); st = b.ReadStatus(); return b; }
                catch (Exception ex) { lastErr = ex.Message; b.Dispose(); }
            }
        }
        return null;
    }

    void AutoConnect(string mine)
    {
        if (busy || (ble != null && ble.Connected)) return;
        busy = true; connBtn.IsEnabled = false; scanBtn.IsEnabled = false;
        devState.Text = "내 프린터(" + mine + ")에 저절로 연결하는 중…";
        Bg(() =>
        {
            Found hit = null;
            for (int t = 0; t < 2 && hit == null; t++)
            {
                List<Found> all = new List<Found>();
                try { all.AddRange(Ble.PairedClassic()); } catch { }
                try { all.AddRange(Ble.Scan(5, false)); } catch { }
                hit = all.FirstOrDefault(x => x.Name == mine);
            }
            if (hit == null)
            {
                Ui(() => { busy = false; connBtn.IsEnabled = true; scanBtn.IsEnabled = true; devState.Text = "내 프린터(" + mine + ")가 안 보입니다. 프린터를 켜고 [찾기]를 눌러 주세요."; });
                return;
            }
            Ui(() => { found = new List<Found> { hit }; devBox.Items.Clear(); devBox.Items.Add(hit.Name); devBox.SelectedIndex = 0; });
            Proto.Status st; string err;
            Ble b = ConnectRetry(hit, n => Ui(() => devState.Text = "다시 연결해 보는 중… (" + n + "/" + Tries + ")"), out st, out err);
            Ui(() => { busy = false; scanBtn.IsEnabled = true; Connected(b, hit, st, err); });
        });
    }

    void ToggleConnect()
    {
        if (busy) return;
        if (ble != null && ble.Connected) { ble.Dispose(); ble = null; connBtn.Content = "연결"; devState.Text = "연결을 끊었습니다."; return; }
        if (devBox.SelectedIndex < 0 || devBox.SelectedIndex >= found.Count) { Scan(); return; }
        Found f = found[devBox.SelectedIndex];
        busy = true; connBtn.IsEnabled = false; devState.Text = "연결하는 중…";
        Bg(() =>
        {
            Proto.Status st; string err;
            Ble b = ConnectRetry(f, n => Ui(() => devState.Text = "다시 연결해 보는 중… (" + n + "/" + Tries + ")"), out st, out err);
            Ui(() => { busy = false; Connected(b, f, st, err); });
        });
    }

    void Connected(Ble b, Found f, Proto.Status st, string err)
    {
        connBtn.IsEnabled = true;
                if (b == null) { devState.Text = PhoneHint; devState.ToolTip = err; return; }
                devState.ToolTip = null;
                if (ble != null) ble.Dispose();
                ble = b; connBtn.Content = "끊기"; SetWidth(b.Name);
                SaveMyPrinter(f.Name);
                b.OnLost += () => Ui(() => { if (ble == b) { connBtn.Content = "연결"; devState.Text = "프린터 연결이 끊겼습니다. 인쇄하면 다시 연결합니다."; } });
                ShowStatus(st);
    }

    // 기종에 따라 인쇄 폭(384 · 576점)이 다르다 — 바뀌면 미리보기를 다시 만든다
    void SetWidth(string name)
    {
        int w = Proto.WidthFor(name);
        if (w != Proto.Width) { Proto.Width = w; Render(); }
        modelBox.SelectedIndex = Proto.Width >= 576 ? 1 : 0;
    }

    void ShowStatus(Proto.Status st)
    {
        string name = ble != null ? ble.Name : "";
        if (st == null) { devState.Text = "연결됨: " + name; return; }
        List<string> p = new List<string> { "연결됨: " + name + (ble != null && ble.Channel.Length > 0 ? " (통로 " + ble.Channel + ")" : "") };
        int pct = Proto.BatteryPct(st.Volt);
        if (pct >= 0) p.Add("배터리 약 " + pct + "%");
        if (st.PaperOut == true) p.Add("⚠ 종이 없음");
        devState.Text = string.Join(" · ", p);
    }

    // ── 내용 → 1bpp ──
    void OpenPicture()
    {
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog { Filter = "그림|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|모든 파일|*.*" };
        if (d.ShowDialog(this) == true) LoadPicture(d.FileName);
    }
    void PastePicture()
    {
        try
        {
            if (Clipboard.ContainsImage()) { SetPicture(Clipboard.GetImage(), "붙여넣은 그림"); return; }
            if (Clipboard.ContainsFileDropList() && Clipboard.GetFileDropList().Count > 0) { LoadPicture(Clipboard.GetFileDropList()[0]); return; }
            Say("클립보드에 그림이 없습니다.", true);
        }
        catch (Exception ex) { Say("붙여넣기 실패: " + ex.Message, true); }
    }
    void LoadPicture(string path)
    {
        try
        {
            BitmapImage bi = new BitmapImage();
            bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(path); bi.EndInit(); bi.Freeze();
            SetPicture(bi, Path.GetFileName(path));
        }
        catch { Say("이 파일은 그림으로 열 수 없습니다: " + Path.GetFileName(path), true); }
    }
    void SetPicture(BitmapSource b, string name) { picture = b; picName.Text = name + "  (" + b.PixelWidth + "×" + b.PixelHeight + ")"; tabs.SelectedIndex = 1; Render(); }

    static byte[] Pixels(BitmapSource src, out int w, out int h)
    {
        FormatConvertedBitmap g = new FormatConvertedBitmap(src, PixelFormats.Gray8, null, 0);
        w = g.PixelWidth; h = g.PixelHeight;
        byte[] px = new byte[w * h]; g.CopyPixels(px, w, 0);
        return px;
    }

    // 투명한 부분은 흰 종이로 보이게 흰 바탕 위에 그린다
    static BitmapSource OnWhite(BitmapSource src, int w, int h)
    {
        DrawingVisual dv = new DrawingVisual();
        using (DrawingContext dc = dv.RenderOpen()) { dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h)); dc.DrawImage(src, new Rect(0, 0, w, h)); }
        RenderTargetBitmap r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(dv); return r;
    }

    // 지금 고른 용지에서 인쇄되는 폭(점) — 좁은 라벨은 좌우 2mm 를 남기고 가운데에 둔다
    int ContentW()
    {
        object[] p = Papers[Math.Max(0, paperBox.SelectedIndex)];
        double headMm = Proto.Width / Proto.DotsPerMm;
        double mm = Math.Min(headMm, (double)p[1] - 4);
        return Math.Max(64, Math.Min(Proto.Width, (int)Math.Round(mm * Proto.DotsPerMm)));
    }
    // 고정 길이 용지면 인쇄할 수 있는 높이(점), 연속 용지면 0
    int ContentHMax()
    {
        double L = (double)Papers[Math.Max(0, paperBox.SelectedIndex)][2];
        return L <= 0 ? 0 : Math.Max(8, (int)Math.Round((L - FeedMm) * Proto.DotsPerMm));
    }
    // 내용 크기에 맞춘 글자 크기 배율(48mm 폭 = 1)
    double ContentScale() { return ContentW() / (48.0 * Proto.DotsPerMm) * (Proto.DotsPerMm / 8.0); }

    static BitmapSource GrayToBitmap(byte[] g, int w, int h) { BitmapSource b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Gray8, null, g, w); b.Freeze(); return b; }

    void Render()
    {
        if (!IsLoaded) return;
        int cw = ContentW(), cmax = ContentHMax();
        byte[] gray; int w, h; bool dither; bool center = false;
        if (tabs.SelectedIndex == 1)
        {
            if (picture == null) { lastRaw = null; DrawSheet(null, 0, "그림을 열어 주세요."); return; }
            BitmapSource src = picture;
            if (rotateChk.IsChecked == true && src.PixelWidth > src.PixelHeight * 1.15) src = new TransformedBitmap(src, new RotateTransform(90));
            double k = cw / (double)src.PixelWidth;
            if (cmax > 0 && src.PixelHeight * k > cmax) k = cmax / (double)src.PixelHeight;   // 라벨 길이에 들어가게 줄인다
            int sw = Math.Max(1, (int)Math.Round(src.PixelWidth * k)); h = Math.Max(1, (int)Math.Round(src.PixelHeight * k));
            BitmapSource scaled = OnWhite(new TransformedBitmap(src, new ScaleTransform(k, k)), sw, h);
            gray = Pixels(scaled, out w, out h);
            int add = (int)bright.Value;
            if (add != 0) for (int i = 0; i < gray.Length; i++) gray[i] = (byte)Math.Max(0, Math.Min(255, gray[i] + add));
            dither = ditherChk.IsChecked == true; center = true;
        }
        else
        {
            string text = textBox.Text;
            if (qrChk.IsChecked == true) text += "\n" + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            if (text.Trim().Length == 0) { lastRaw = null; DrawSheet(null, 0, "글을 써 주세요."); return; }
            // 길이가 정해진 용지 — 글자를 줄여 가며 길이 안에 다시 배치하고, 테두리는 용지 높이에 맞춘다
            double mul = 1; BitmapSource r = DrawText(text, cw, 1, cmax);
            for (int t = 0; t < 12 && cmax > 0 && r.PixelHeight > cmax; t++) { mul *= 0.9; r = DrawText(text, cw, mul, cmax); }
            gray = Pixels(r, out w, out h);
            if (invertChk.IsChecked == true) for (int i = 0; i < gray.Length; i++) gray[i] = (byte)(255 - gray[i]);
            if (cmax > 0 && h > cmax)
            {   // 길이가 정해진 용지 — 넘치면 비율 그대로 줄여 맞춘다
                double k = cmax / (double)h;
                int nw = Math.Max(1, (int)Math.Round(w * k)), nh = Math.Max(1, (int)Math.Round(h * k));
                gray = Pixels(OnWhite(new TransformedBitmap(GrayToBitmap(gray, w, h), new ScaleTransform(k, k)), nw, nh), out w, out h);
            }
            dither = false; center = alignBox.SelectedIndex == 1;
        }
        // 인쇄 헤드 폭(Proto.Width)에 가운데로 놓고, 고정 길이면 그 길이로 채운다
        int H = cmax > 0 ? cmax : h;
        byte[] full = new byte[Proto.Width * H];
        for (int i = 0; i < full.Length; i++) full[i] = 255;
        int ox = (Proto.Width - w) / 2, oy = cmax > 0 && center ? (H - h) / 2 : 0;
        for (int y = 0; y < Math.Min(h, H); y++) Buffer.BlockCopy(gray, y * w, full, (y + oy) * Proto.Width + Math.Max(0, ox), Math.Min(w, Proto.Width));
        lastRaw = Proto.Dither(full, Proto.Width, H, dither, 150); lastH = H;
        DrawSheet(RawToBitmap(lastRaw, Proto.Width, H), H, null);
    }

    // 용지를 mm 기준으로 그린다: 종이 · 인쇄 영역(점선) · 여백
    void DrawSheet(BitmapSource img, int H, string empty)
    {
        object[] p = Papers[Math.Max(0, paperBox.SelectedIndex)];
        double dpm = Proto.DotsPerMm, headMm = Proto.Width / dpm, cwMm = ContentW() / dpm, top = FeedMm / 2;
        paperW = (double)p[1]; bool fixedLen = (double)p[2] > 0;
        contentMm = H / dpm;
        paperL = fixedLen ? (double)p[2] : Math.Max(contentMm, 10) + FeedMm;
        double K = DipPerMm;
        sheet.Children.Clear();
        sheet.Width = paperW * K; sheet.Height = paperL * K;
        double ax = (paperW - cwMm) / 2, ah = paperL - FeedMm;
        // 여백(회색 엷게) — 위아래 내보내는 종이 · 좌우
        Brush mg = new SolidColorBrush(Color.FromArgb(40, 120, 130, 110));
        foreach (Rect r in new[] { new Rect(0, 0, paperW, top), new Rect(0, paperL - top, paperW, top), new Rect(0, top, ax, ah), new Rect(ax + cwMm, top, paperW - ax - cwMm, ah) })
        { System.Windows.Shapes.Rectangle m = new System.Windows.Shapes.Rectangle { Width = Math.Max(0, r.Width * K), Height = Math.Max(0, r.Height * K), Fill = mg }; Canvas.SetLeft(m, r.X * K); Canvas.SetTop(m, r.Y * K); sheet.Children.Add(m); }
        if (img != null)
        {
            preview.Source = img; preview.Width = headMm * K; preview.Height = contentMm * K;
            Canvas.SetLeft(preview, (paperW - headMm) / 2 * K); Canvas.SetTop(preview, top * K);
            sheet.Children.Add(preview);
        }
        else
        {
            TextBlock t = new TextBlock { Text = empty, Foreground = Gray, FontSize = 4, Width = paperW * K, TextAlignment = TextAlignment.Center };
            Canvas.SetTop(t, top * K + 4); sheet.Children.Add(t);
        }
        // 인쇄 영역 점선 · 종이 테두리
        System.Windows.Shapes.Rectangle area = new System.Windows.Shapes.Rectangle { Width = cwMm * K, Height = ah * K, Stroke = Green, StrokeThickness = 0.4, StrokeDashArray = new DoubleCollection { 4, 3 } };
        Canvas.SetLeft(area, ax * K); Canvas.SetTop(area, top * K); sheet.Children.Add(area);
        sheet.Children.Add(new System.Windows.Shapes.Rectangle { Width = paperW * K, Height = paperL * K, Stroke = B(150, 160, 140), StrokeThickness = 0.5 });
        if (fixedLen && img != null && contentMm > ah + 0.2)
        { TextBlock t = new TextBlock { Text = "넘침", Foreground = Brushes.Red, FontSize = 4 }; Canvas.SetLeft(t, 1); Canvas.SetTop(t, (paperL - top) * K); sheet.Children.Add(t); }

        paperText.Text = string.Format("{0:0.#}mm × {1:0}mm{2}", paperW, paperL, fixedLen ? "" : "  (길이는 내용 따라)");
        sizeText.Text = img == null ? empty : string.Format("인쇄 영역 {0:0.#} × {1:0.#}mm · 여백 좌우 {2:0.#}mm · 위아래 {3:0}mm(프린터가 더 내보냄) · {4} × {5} 점",
            cwMm, ah, ax, top, ContentW(), H);
        if (fitWidth) FitWidth(); else ShowZoom();
    }

    void ShowZoom() { zoomT.ScaleX = zoomT.ScaleY = zoom; zoomText.Text = Math.Round(zoom * 100) + "%"; }
    void FitWidth()
    {
        if (pvScroll == null || pvScroll.ViewportWidth <= 0 && pvScroll.ActualWidth <= 0) { ShowZoom(); return; }
        double vw = (pvScroll.ViewportWidth > 0 ? pvScroll.ViewportWidth : pvScroll.ActualWidth) - 48 - 20;
        zoom = Math.Max(0.1, Math.Min(8, vw / (paperW * DipPerMm)));
        ShowZoom();
    }
    void SetZoom(double z, Point? at)
    {
        z = Math.Max(0.1, Math.Min(8, z));
        Point c = at ?? new Point(pvScroll.ViewportWidth / 2, pvScroll.ViewportHeight / 2);
        double fx = (pvScroll.HorizontalOffset + c.X) / Math.Max(1, pvScroll.ExtentWidth), fy = (pvScroll.VerticalOffset + c.Y) / Math.Max(1, pvScroll.ExtentHeight);
        fitWidth = false; zoom = z; ShowZoom();
        pvScroll.UpdateLayout();
        pvScroll.ScrollToHorizontalOffset(fx * pvScroll.ExtentWidth - c.X); pvScroll.ScrollToVerticalOffset(fy * pvScroll.ExtentHeight - c.Y);
    }
    void ZoomBy(double f, Point? at) { SetZoom(zoom * f, at); }

    public string DemoDir;
    // ── 내 프린터 · 자동 인쇄 ──
    public string AutoFile, AutoStyle, AutoDry;
    public static string AutoFileArg;
    static string MyDir { get { string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HuPrint"); Directory.CreateDirectory(d); return d; } }
    static string MyPrinter() { try { string f = Path.Combine(MyDir, "my_printer.txt"); return File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8).Trim() : null; } catch { return null; } }
    static void SaveMyPrinter(string name) { try { if (!string.IsNullOrEmpty(name)) File.WriteAllText(Path.Combine(MyDir, "my_printer.txt"), name, Encoding.UTF8); } catch { } }
    void AutoDone(int code, string why)
    {
        try { File.AppendAllText(Path.Combine(MyDir, "auto.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + code + "] " + Path.GetFileName(AutoFile) + " " + why + "\r\n", Encoding.UTF8); } catch { }
        if (ble != null) ble.Dispose();
        Environment.Exit(code);
    }
    void AutoPrint()
    {
        string text;
        try { text = File.ReadAllText(AutoFile, Encoding.UTF8); } catch (Exception ex) { AutoDone(3, "글 파일을 못 읽음: " + ex.Message); return; }
        string fl = "," + (AutoStyle ?? "head") + ",";
        headChk.IsChecked = fl.Contains(",head,"); boxChk.IsChecked = fl.Contains(",box,"); alignBox.SelectedIndex = fl.Contains(",center,") ? 1 : 0;
        string mine = MyPrinter();
        if (mine != null) Proto.Width = Proto.WidthFor(mine);
        tabs.SelectedIndex = 0; textBox.Text = text.Replace("\r\n", "\n"); Render();
        if (AutoDry != null) { SavePng(RawToBitmap(lastRaw, Proto.Width, lastH), AutoDry); AutoDone(0, "미리보기만 " + AutoDry); return; }
        if (mine == null) { AutoDone(4, "내 프린터가 없음 — 휴프린트에서 한 번 연결해 두세요"); return; }
        Bg(() =>
        {
            Found hit = null;
            for (int t = 0; t < 2 && hit == null; t++)
            {
                List<Found> all = Ble.PairedClassic();
                all.AddRange(Ble.Scan(6, false));
                hit = all.FirstOrDefault(x => x.Name == mine);
            }
            Ui(() =>
            {
                if (hit == null) { AutoDone(5, "내 프린터(" + mine + ")가 안 보임 — 꺼져 있거나 멀리 있음"); return; }
                found = new List<Found> { hit }; devBox.Items.Clear(); devBox.Items.Add(hit.Name); devBox.SelectedIndex = 0;
                Print();
            });
        });
    }
    void SaveWindow(string path)
    {
        FrameworkElement el = (FrameworkElement)Content;
        RenderTargetBitmap r = new RenderTargetBitmap((int)el.ActualWidth, (int)el.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        r.Render(el); SavePng(r, path);
    }
    static void SavePng(BitmapSource b, string path) { PngBitmapEncoder en = new PngBitmapEncoder(); en.Frames.Add(BitmapFrame.Create(b)); using (FileStream f = File.Create(path)) en.Save(f); }

    FontFamily PickFont()
    {
        string n = fontBox.SelectedItem as string;
        return new FontFamily(string.IsNullOrEmpty(n) ? "Malgun Gothic" : n + ", Malgun Gothic, Segoe UI Symbol, Segoe UI Emoji");
    }

    FormattedText Ft(string text, double size, bool bold, Brush ink, double maxW, TextAlignment al)
    {
        FormattedText ft = new FormattedText(text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(PickFont(), italicChk.IsChecked == true ? FontStyles.Italic : FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
            size, ink);
        if (maxW > 0) ft.MaxTextWidth = maxW;
        ft.TextAlignment = al;
        ft.LineHeight = Math.Max(1, size * lineGap.Value * 1.0);
        if (underChk.IsChecked == true) ft.SetTextDecorations(TextDecorations.Underline);
        return ft;
    }

    // 글 → 그림. 제목 띠 · 테두리 · 큰 글씨 띠(옆으로 돌려 길게)
    BitmapSource DrawText(string text, int W, double mul, int minH)
    {
        bool bold = boldChk.IsChecked == true;
        double size = fontSize.Value * ContentScale() * mul;   // 용지 폭 · 기종 점 밀도에 맞춰 키우고 줄인다
        TextAlignment al = alignBox.SelectedIndex == 1 ? TextAlignment.Center : alignBox.SelectedIndex == 2 ? TextAlignment.Right : TextAlignment.Left;
        DrawingVisual dv = new DrawingVisual();
        int pw, ph;
        if (bannerChk.IsChecked == true)
        {
            // 한 줄로 이어 종이 폭을 글자 높이로 쓰고, 옆으로 돌려 길게 찍는다
            string one = string.Join("  ", text.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0));
            double em = (W - 16) / 1.35 * Math.Min(1, mul);
            FormattedText ft = Ft(one, em, bold, Brushes.Black, 0, TextAlignment.Left);
            ft.LineHeight = double.NaN;
            int len = (int)Math.Ceiling(ft.WidthIncludingTrailingWhitespace) + 24;
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.PushTransform(new MatrixTransform(0, 1, -1, 0, W, 0));   // 90° 돌림: (x,y) → (W - y, x)
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, len, W));
                dc.DrawText(ft, new Point(12, (W - ft.Height) / 2));
                if (boxChk.IsChecked == true) dc.DrawRectangle(null, new Pen(Brushes.Black, 4), new Rect(4, 4, len - 8, W - 8));
                dc.Pop();
            }
            pw = W; ph = len;
        }
        else
        {
            bool box = boxChk.IsChecked == true, head = headChk.IsChecked == true;
            double pad = box ? 14 : 4;
            double inner = W - pad * 2;
            string body = text, title = null;
            if (head) { int k = text.IndexOf('\n'); title = k < 0 ? text : text.Substring(0, k); body = k < 0 ? "" : text.Substring(k + 1); }
            FormattedText tf = title != null ? Ft(title, size * 1.15, true, Brushes.White, inner - 12, al) : null;
            FormattedText bf = body.Trim().Length > 0 ? Ft(body, size, bold, Brushes.Black, inner, al) : null;
            double y = pad;
            double th = tf != null ? tf.Height + 12 : 0;
            bool[,] qr = qrBox.Text.Trim().Length > 0 ? Qr.Encode(qrBox.Text.Trim()) : null;
            int qn = qr == null ? 0 : qr.GetLength(0), qs = qn == 0 ? 0 : Math.Max(2, (int)(W * 0.62 * mul) / (qn + 8));
            double qh = qn == 0 ? 0 : (qn + 8) * qs;
            double total = pad + th + (tf != null && bf != null ? 8 : 0) + (bf != null ? bf.Height : 0) + qh + pad;
            ph = Math.Max((int)Math.Ceiling(total), minH); pw = W;
            if (ph > total) y += Math.Floor((ph - total) / 2);   // 고정 길이 용지 — 위아래 가운데
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, W, ph));
                if (tf != null)
                {
                    dc.DrawRoundedRectangle(Brushes.Black, null, new Rect(pad, y, inner, th), 6, 6);
                    dc.DrawText(tf, new Point(pad + 6, y + 6));
                    y += th + 8;
                }
                if (bf != null)
                {
                    DrawBackground(dc, new Rect(pad, y, inner, Math.Max(bf.Height, 1)), size * lineGap.Value);
                    dc.DrawText(bf, new Point(pad, y));
                    y += bf.Height;
                }
                if (qn > 0)
                {
                    double qx = (W - qn * qs) / 2.0, qy = y + 4 * qs;
                    for (int yy = 0; yy < qn; yy++)
                        for (int xx = 0; xx < qn; xx++)
                            if (qr[yy, xx]) dc.DrawRectangle(Brushes.Black, null, new Rect(qx + xx * qs, qy + yy * qs, qs, qs));
                }
                if (box) DrawFrame(dc, new Rect(4, 4, W - 8, ph - 8));
            }
        }
        RenderTargetBitmap r = new RenderTargetBitmap(pw, Math.Max(1, ph), 96, 96, PixelFormats.Pbgra32);
        TextOptions.SetTextRenderingMode(dv, TextRenderingMode.Grayscale);
        r.Render(dv);
        return r;
    }

    void DrawFrame(DrawingContext dc, Rect r)
    {
        switch (frameBox.SelectedIndex)
        {
            case 1: { Pen p = new Pen(Brushes.Black, 3) { DashStyle = new DashStyle(new double[] { 3, 2 }, 0) }; dc.DrawRectangle(null, p, r); break; }
            case 2: dc.DrawRectangle(null, new Pen(Brushes.Black, 2), r); r.Inflate(-6, -6); dc.DrawRectangle(null, new Pen(Brushes.Black, 2), r); break;
            case 3: dc.DrawRoundedRectangle(null, new Pen(Brushes.Black, 7), new Rect(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), 14, 14); break;
            case 4:
                {
                    StreamGeometry g = new StreamGeometry();
                    using (StreamGeometryContext c = g.Open())
                    {
                        double a = 4, step = 14;
                        c.BeginFigure(new Point(r.Left, r.Top), false, true);
                        for (double x = r.Left; x < r.Right; x += step) c.QuadraticBezierTo(new Point(x + step / 2, r.Top + ((int)(x / step) % 2 == 0 ? -a : a)), new Point(Math.Min(x + step, r.Right), r.Top), true, true);
                        for (double yv = r.Top; yv < r.Bottom; yv += step) c.QuadraticBezierTo(new Point(r.Right + ((int)(yv / step) % 2 == 0 ? a : -a), yv + step / 2), new Point(r.Right, Math.Min(yv + step, r.Bottom)), true, true);
                        for (double x = r.Right; x > r.Left; x -= step) c.QuadraticBezierTo(new Point(x - step / 2, r.Bottom + ((int)(x / step) % 2 == 0 ? a : -a)), new Point(Math.Max(x - step, r.Left), r.Bottom), true, true);
                        for (double yv = r.Bottom; yv > r.Top; yv -= step) c.QuadraticBezierTo(new Point(r.Left + ((int)(yv / step) % 2 == 0 ? -a : a), yv - step / 2), new Point(r.Left, Math.Max(yv - step, r.Top)), true, true);
                    }
                    dc.DrawGeometry(null, new Pen(Brushes.Black, 2.5), g);
                    break;
                }
            default: dc.DrawRoundedRectangle(null, new Pen(Brushes.Black, 3), r, 10, 10); break;
        }
    }

    void DrawBackground(DrawingContext dc, Rect r, double gap)
    {
        if (bgBox.SelectedIndex <= 0 || gap < 6) return;
        Pen thin = new Pen(Brushes.Black, 1);
        if (bgBox.SelectedIndex == 1)
            for (double y = r.Top + gap; y <= r.Bottom + 1; y += gap) dc.DrawLine(thin, new Point(r.Left, y), new Point(r.Right, y));
        else if (bgBox.SelectedIndex == 2)
        {
            double c = gap / 2;
            Pen p = new Pen(Brushes.Black, 0.8) { DashStyle = new DashStyle(new double[] { 1, 2 }, 0) };
            for (double y = r.Top; y <= r.Bottom; y += c) dc.DrawLine(p, new Point(r.Left, y), new Point(r.Right, y));
            for (double x = r.Left; x <= r.Right; x += c) dc.DrawLine(p, new Point(x, r.Top), new Point(x, r.Bottom));
        }
        else
            for (double y = r.Top + gap / 2; y <= r.Bottom; y += gap / 2)
                for (double x = r.Left; x <= r.Right; x += gap / 2) dc.DrawEllipse(Brushes.Black, null, new Point(x, y), 1.1, 1.1);
    }

    void UseTemplate()
    {
        int i = tplBox.SelectedIndex; if (i < 0) return;
        string[] t = Templates[i];
        string flags = "," + t[2] + ",";
        headChk.IsChecked = flags.Contains(",head,");
        boxChk.IsChecked = flags.Contains(",box,");
        bannerChk.IsChecked = flags.Contains(",banner,");
        alignBox.SelectedIndex = flags.Contains(",center,") ? 1 : 0;
        invertChk.IsChecked = flags.Contains(",invert,");
        bgBox.SelectedIndex = flags.Contains(",lines,") ? 1 : 0;
        qrBox.Text = t.Length > 3 ? t[3] : "";
        if (flags.Contains(",big,")) fontSize.Value = 44; else if (!flags.Contains(",banner,")) fontSize.Value = 26;
        textBox.Text = t[1].Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd (ddd)", new System.Globalization.CultureInfo("ko-KR")));
        textBox.Focus(); textBox.CaretIndex = textBox.Text.Length;
        Render();
    }

    static BitmapSource RawToBitmap(byte[] raw, int w, int h)
    {
        int rb = (w + 7) / 8; byte[] inv = new byte[raw.Length];
        for (int i = 0; i < raw.Length; i++) inv[i] = (byte)~raw[i];   // BlackWhite 형식은 1=흰색
        BitmapSource b = BitmapSource.Create(w, h, 96, 96, PixelFormats.BlackWhite, null, inv, rb); b.Freeze(); return b;
    }

    // ── 인쇄 ──
    void Print()
    {
        if (busy) return;
        if (lastRaw == null) { Say("인쇄할 내용이 없습니다.", true); return; }
        if (ble == null && (devBox.SelectedIndex < 0 || devBox.SelectedIndex >= found.Count)) { Say("먼저 [찾기] → [연결] 해 주세요.", true); return; }
        byte[] raw = lastRaw; int h = lastH; int density = densityBox.SelectedIndex + 1; int copies = copiesBox.SelectedIndex + 1;
        Found target = devBox.SelectedIndex >= 0 && devBox.SelectedIndex < found.Count ? found[devBox.SelectedIndex] : null;
        busy = true; printBtn.IsEnabled = false; bar.Value = 0; Say("보내는 중…");
        Bg(() =>
        {
            string result = null; bool bad = false;
            try
            {
                if (ble == null || !ble.Connected)
                {
                    if (ble != null) ble.Dispose();
                    Ble b = new Ble(); b.Connect(target); ble = b;
                    Ui(() => { connBtn.Content = "끊기"; });
                }
                Proto.Status st = ble.ReadStatus();
                if (st != null && st.PaperOut == true) throw new Exception("종이가 없습니다. 종이를 넣고 다시 인쇄해 주세요.");
                if (st == null || st.Density != density) { ble.Write(Proto.DensityFrame(density)); Thread.Sleep(300); }
                List<List<byte[]>> jobs = Proto.PagesToJobs(raw, Proto.Width, h);
                int done = 0, all = jobs.Count * copies;
                for (int c = 0; c < copies; c++)
                    foreach (List<byte[]> job in jobs)
                    {
                        int d0 = done;
                        bool? ok = ble.SendJob(job, p => Ui(() => bar.Value = (d0 + p) / all));
                        if (ok == null) throw new Exception("프린터가 인쇄를 멈췄습니다. 종이가 없거나 덮개가 열려 있는지 확인해 주세요.");
                        done++;
                        Thread.Sleep(900);
                    }
                Thread.Sleep(400);
                Proto.Status after = ble.ReadStatus();
                Ui(() => ShowStatus(after));
                result = copies > 1 ? copies + "장 인쇄를 보냈습니다." : "인쇄를 보냈습니다.";
                if (after != null && after.PaperOut == true) { result = "종이가 떨어졌습니다. 종이를 넣고 다시 인쇄해 주세요."; bad = true; }
            }
            catch (Exception ex) { result = ex.Message; bad = true; }
            Ui(() => { busy = false; printBtn.IsEnabled = true; bar.Value = bad ? 0 : 1; Say(result, bad); if (AutoFile != null) AutoDone(bad ? 2 : 0, result); });
        });
    }
}
