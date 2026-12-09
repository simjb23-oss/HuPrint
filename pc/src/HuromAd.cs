// 창 아래 휴롬 광고 띠(누르면 휴롬 공식 홈페이지). 문구는 8초마다 바뀐다.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public static class HuromAd
{
    static readonly string[] Ads = {
        "착즙의 기준, 휴롬 원액기 — 통째로 천천히 눌러 짜서 영양은 그대로",
        "매일 아침 한 잔의 건강, 휴롬 슬로우 주서",
        "세척은 쉽게, 맛은 진하게 — 휴롬 이지 원액기",
        "과일 · 채소 그대로, 휴롬과 함께하는 건강한 하루",
    };
    const string Url = "https://www.hurom.co.kr";

    static SolidColorBrush B(byte r, byte g, byte b) { return new SolidColorBrush(Color.FromRgb(r, g, b)); }

    public static Border Make(bool dark)
    {
        Border bar = new Border();
        bar.Cursor = Cursors.Hand; bar.ToolTip = "휴롬 공식 홈페이지 열기";
        bar.Padding = new Thickness(14, 7, 14, 7);
        bar.Background = dark ? (Brush)new LinearGradientBrush(Color.FromRgb(28, 38, 20), Color.FromRgb(34, 50, 24), 0)
                              : new LinearGradientBrush(Color.FromRgb(240, 248, 230), Color.FromRgb(226, 243, 201), 0);
        bar.BorderBrush = dark ? B(44, 58, 32) : B(214, 237, 181); bar.BorderThickness = new Thickness(0, 1, 0, 0);

        DockPanel dp = new DockPanel();
        Border logo = new Border(); logo.CornerRadius = new CornerRadius(5); logo.Padding = new Thickness(8, 2, 8, 2); logo.VerticalAlignment = VerticalAlignment.Center;
        logo.Background = new LinearGradientBrush(Color.FromRgb(166, 224, 74), Color.FromRgb(95, 168, 0), 45);
        logo.Child = new TextBlock { Text = "HUROM", Foreground = Brushes.White, FontWeight = FontWeights.ExtraBold, FontSize = 11 };
        DockPanel.SetDock(logo, Dock.Left); dp.Children.Add(logo);

        TextBlock go = new TextBlock { Text = "휴롬 공식몰 바로가기 →", FontWeight = FontWeights.Bold, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        go.Foreground = dark ? B(166, 224, 74) : B(78, 143, 0);
        DockPanel.SetDock(go, Dock.Right); dp.Children.Add(go);

        TextBlock t = new TextBlock { Text = Ads[0], FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        t.Foreground = dark ? B(201, 232, 159) : B(47, 90, 0);
        dp.Children.Add(t);
        bar.Child = dp;

        int i = 0;
        DispatcherTimer tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        tm.Tick += delegate { i = (i + 1) % Ads.Length; t.Text = Ads[i]; };
        tm.Start();
        bar.MouseLeftButtonUp += delegate { try { System.Diagnostics.Process.Start(Url); } catch { } };
        return bar;
    }
}
