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
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyCompany("Hurom")]
[assembly: AssemblyProduct("HuPrint 휴프린트")]

public class HuApp : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest") { Environment.Exit(SelfTest.Run(args.Length > 1 ? args[1] : null)); return; }
        HuApp app = new HuApp();
        app.Run(new MainWin());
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
    ComboBox densityBox = new ComboBox(), copiesBox = new ComboBox();
    Image preview = new Image();
    TextBlock sizeText = new TextBlock(), picName = new TextBlock();
    ProgressBar bar = new ProgressBar();
    BitmapSource picture;
    byte[] lastRaw; int lastH;
    bool busy;

    public MainWin()
    {
        Title = "휴프린트 — 유다오 미니 프린터";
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
        centerChk.Content = "가운데"; centerChk.Margin = new Thickness(0, 0, 16, 0); centerChk.Click += (s, e) => Render();
        qrChk = new CheckBox { Content = "날짜 · 시각 붙이기" }; qrChk.Click += (s, e) => Render();
        opts.Children.Add(boldChk); opts.Children.Add(centerChk); opts.Children.Add(qrChk);
        ts.Children.Add(opts);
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

        // 미리보기
        Border pv = new Border { Background = B(232, 236, 226), CornerRadius = new CornerRadius(10), Padding = new Thickness(16) };
        DockPanel pvd = new DockPanel();
        sizeText.Foreground = Gray; sizeText.Margin = new Thickness(0, 0, 0, 8); DockPanel.SetDock(sizeText, Dock.Top);
        pvd.Children.Add(new TextBlock { Text = "미리보기 (실제 종이 폭 48mm)", FontWeight = FontWeights.Bold, Foreground = Dark, Margin = new Thickness(0, 0, 0, 2) });
        DockPanel.SetDock(pvd.Children[0], Dock.Top);
        pvd.Children.Add(sizeText);
        Border paper = new Border { Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Padding = new Thickness(0, 14, 0, 14) };
        paper.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 1, Opacity = 0.25 };
        preview.Stretch = Stretch.None; RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.NearestNeighbor);
        paper.Child = preview;
        pvd.Children.Add(new ScrollViewer { Content = paper, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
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
        };
        Closing += (s, e) => { if (ble != null) ble.Dispose(); };
        Loaded += (s, e) =>
        {
            Render();
            Bg(() => { bool ok = Ble.HasAdapter(); Ui(() => { if (!ok) devState.Text = "이 PC 에서 블루투스를 찾지 못했습니다. 블루투스가 켜져 있는지, 없으면 USB 블루투스 동글을 꽂아 주세요."; }); });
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
                f = Ble.Scan(6, false);
                if (f.Count == 0) f = Ble.Scan(4, true).Where(x => x.Name.Length > 0).ToList();
            }
            catch (Exception ex) { err = ex.Message; }
            Ui(() =>
            {
                busy = false; scanBtn.IsEnabled = true;
                if (err != null) { devState.Text = "찾기 실패: " + err; return; }
                found = f; devBox.Items.Clear();
                foreach (Found x in found) devBox.Items.Add((x.Name.Length > 0 ? x.Name : "(이름 없음)") + "  " + x.Address.ToString("X12").Substring(6) + (x.HasService ? "  ✓프린터" : ""));
                if (found.Count > 0) { devBox.SelectedIndex = 0; devState.Text = found[0].HasService ? "프린터를 찾았습니다. [연결]을 누르세요." : "목록에서 프린터를 고르고 [연결]을 누르세요."; }
                else devState.Text = "프린터가 보이지 않습니다. 켜져 있는지, 휴대폰 앱이 붙잡고 있지 않은지 확인해 주세요.";
            });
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
            Ble b = new Ble(); string err = null; Proto.Status st = null;
            try { b.Connect(f.Address); st = b.ReadStatus(); } catch (Exception ex) { err = ex.Message; b.Dispose(); }
            Ui(() =>
            {
                busy = false; connBtn.IsEnabled = true;
                if (err != null) { devState.Text = "연결 실패: " + err; return; }
                if (ble != null) ble.Dispose();
                ble = b; connBtn.Content = "끊기";
                b.OnLost += () => Ui(() => { if (ble == b) { connBtn.Content = "연결"; devState.Text = "프린터 연결이 끊겼습니다. 인쇄하면 다시 연결합니다."; } });
                ShowStatus(st);
            });
        });
    }

    void ShowStatus(Proto.Status st)
    {
        string name = ble != null ? ble.Name : "";
        if (st == null) { devState.Text = "연결됨: " + name; return; }
        List<string> p = new List<string> { "연결됨: " + name };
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

    void Render()
    {
        if (!IsLoaded) return;
        byte[] gray; int h; bool dither;
        if (tabs.SelectedIndex == 1)
        {
            if (picture == null) { preview.Source = null; sizeText.Text = "그림을 열어 주세요."; lastRaw = null; return; }
            BitmapSource src = picture;
            if (rotateChk.IsChecked == true && src.PixelWidth > src.PixelHeight * 1.15) src = new TransformedBitmap(src, new RotateTransform(90));
            double k = Proto.Width / (double)src.PixelWidth;
            h = Math.Max(1, (int)Math.Round(src.PixelHeight * k));
            BitmapSource scaled = OnWhite(new TransformedBitmap(src, new ScaleTransform(k, k)), Proto.Width, h);
            int w2, h2; gray = Pixels(scaled, out w2, out h2); h = h2;
            int add = (int)bright.Value;
            if (add != 0) for (int i = 0; i < gray.Length; i++) gray[i] = (byte)Math.Max(0, Math.Min(255, gray[i] + add));
            dither = ditherChk.IsChecked == true;
        }
        else
        {
            string text = textBox.Text;
            if (qrChk.IsChecked == true) text += "\n" + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            if (text.Trim().Length == 0) { preview.Source = null; sizeText.Text = "글을 써 주세요."; lastRaw = null; return; }
            FormattedText ft = new FormattedText(text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Malgun Gothic"), FontStyles.Normal, boldChk.IsChecked == true ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
                fontSize.Value, Brushes.Black);
            ft.MaxTextWidth = Proto.Width - 8;
            ft.TextAlignment = centerChk.IsChecked == true ? TextAlignment.Center : TextAlignment.Left;
            h = (int)Math.Ceiling(ft.Height) + 8;
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen()) { dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, Proto.Width, h)); dc.DrawText(ft, new Point(4, 4)); }
            RenderTargetBitmap r = new RenderTargetBitmap(Proto.Width, h, 96, 96, PixelFormats.Pbgra32);
            TextOptions.SetTextRenderingMode(dv, TextRenderingMode.Grayscale);
            r.Render(dv);
            int w2, h2; gray = Pixels(r, out w2, out h2);
            dither = false;
        }
        lastRaw = Proto.Dither(gray, Proto.Width, h, dither, 150); lastH = h;
        preview.Source = RawToBitmap(lastRaw, Proto.Width, h);
        sizeText.Text = string.Format("{0} × {1} 점 · 종이 약 {2:0} mm (앞뒤 여백 18mm 포함)", Proto.Width, h, h / 8.0 + 18);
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
                    Ble b = new Ble(); b.Connect(target.Address); ble = b;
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
            Ui(() => { busy = false; printBtn.IsEnabled = true; bar.Value = bad ? 0 : 1; Say(result, bad); });
        });
    }
}
