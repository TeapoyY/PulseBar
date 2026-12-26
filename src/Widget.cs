using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PulseBar;

public sealed class Widget : Window
{
    public Preferences Options { get; } = Preferences.Load();
    internal Thermal Alerts { get; } = new();
    internal History History { get; } = new();
    public Sample? Data { get; private set; }
    public bool Stopping { get; private set; }
    public int Current { get; private set; }
    readonly TextBlock number = new() { FontFamily = new("Segoe UI"), FontSize = 12.5, TextAlignment = TextAlignment.Center, Height = 17 };
    readonly TextBlock name = new() { FontFamily = new("Microsoft YaHei UI"), FontSize = 12, TextAlignment = TextAlignment.Center, Height = 17 };
    readonly Border body = new() { CornerRadius = new(7), Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) };
    readonly DispatcherTimer position = new() { Interval = TimeSpan.FromMilliseconds(700) };
    readonly DispatcherTimer carousel = new();
    readonly CancellationTokenSource stop = new();
    readonly nint hwnd;
    readonly Task reader;
    Taskbar.Spot? anchor;
    SettingsPanel? panel;
    bool light;
    long refreshed;
    long lastHidden;
    long nextTheme;
    readonly SolidColorBrush floating = new(Color.FromArgb(248, 10, 10, 10));
    readonly SolidColorBrush clear = new(Color.FromArgb(1, 0, 0, 0));

    [STAThread]
    static void Main(string[] args)
    {
        using var single = new Mutex(true, @"Local\PulseBar.Monitor.v1", out var first);
        using var open = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PulseBar.Open.v1");
        if (!first) { open.Set(); return; }
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var widget = new Widget();
        var watcher = ThreadPool.RegisterWaitForSingleObject(open, (_, _) => app.Dispatcher.InvokeAsync(widget.Settings), null, -1, false);
        if (args.Contains("--settings")) app.Dispatcher.InvokeAsync(widget.Settings);
        app.SessionEnding += (_, _) => widget.ShutdownReader();
        app.Run();
        watcher.Unregister(null);
        single.ReleaseMutex();
    }
    public Widget()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = false; ShowActivated = false; Topmost = true;
        Width = 78; Height = 40; Left = -1000; Top = -1000;
        Title = "微温"; Cursor = Cursors.Hand;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(number); stack.Children.Add(name);
        body.Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = stack };
        Content = body;
        hwnd = Taskbar.MakeTool(this, false);
        Current = Options.Paused ? Options.Pinned : Options.Next(-1);
        MouseLeftButtonUp += (_, _) =>
        {
            if (panel?.IsVisible == true) panel.Hide();
            else if (Environment.TickCount64 - lastHidden > 200) Settings();
        };
        MouseRightButtonUp += (_, _) => Settings();
        MouseWheel += (_, e) => Advance(e.Delta > 0 ? -1 : 1);
        ToolTip = "单击设置轮播项目  ·  滚轮切换";
        ToolTipService.SetInitialShowDelay(this, 700);
        Closing += (_, _) => { if (!Stopping) Stop(); };
        position.Tick += (_, _) => Locate();
        position.Start();
        carousel.Tick += (_, _) => Advance(1);
        ResetTimer(); Locate(); RenderSample();
        reader = Task.Run(() => Reader.Run(stop.Token, d => Dispatcher.InvokeAsync(() =>
        {
            if (Stopping) return;
            refreshed = Environment.TickCount64;
            SetSample(d);
        })));
    }
    void Locate()
    {
        var p = Taskbar.Locate();
        if (p == null) { if (IsVisible) Hide(); return; }
        if (Environment.TickCount64 >= nextTheme)
        {
            light = Taskbar.LightTheme();
            nextTheme = Environment.TickCount64 + 5000;
        }
        if (Data != null && Environment.TickCount64 - refreshed > 5000) { SetSample(null); }
        body.Background = p.Value.Floating ? floating : clear;
        SetColor(light && !p.Value.Floating);
        if (!IsVisible) Show();
        if (anchor != p && panel?.IsVisible == true) panel.Place(p.Value);
        anchor = p;
        Taskbar.Move(hwnd, p.Value);
    }
    void Settings()
    {
        if (Stopping) return;
        if (panel == null)
        {
            panel = new(this);
            panel.IsVisibleChanged += (_, _) => { if (!panel.IsVisible) lastHidden = Environment.TickCount64; };
        }
        panel.UpdateView();
        if (anchor is { } p) panel.Place(p);
        else panel.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        panel.Show();
        panel.Activate();
    }
    static readonly Brush Amber = new SolidColorBrush(Color.FromRgb(255, 209, 74));
    static readonly Brush Red = new SolidColorBrush(Color.FromRgb(255, 111, 111));
    static readonly Brush DarkAmber = new SolidColorBrush(Color.FromRgb(134, 83, 0));
    static readonly Brush DarkRed = new SolidColorBrush(Color.FromRgb(180, 15, 35));
    void SetColor(bool brightBackground)
    {
        Foreground = Alerts[Current] switch
        {
            Heat.Warm => brightBackground ? DarkAmber : Amber,
            Heat.Hot => brightBackground ? DarkRed : Red,
            _ => brightBackground ? Brushes.Black : Brushes.White
        };
    }
    void SetSample(Sample? sample)
    {
        Data = sample;
        Alerts.Update(sample);
        if (sample == null) History.Clear();
        else History.Add(sample);
        RenderSample();
    }
    void RenderSample()
    {
        number.Text = Data?.Text(Current) ?? "…";
        name.Text = Preferences.Names[Current];
        SetColor(light && anchor is { Floating: false });
        var alert = Alerts.Label(Current);
        string status = (name.Text + " " + number.Text + " " + alert).TrimEnd();
        AutomationProperties.SetName(this, status);
        var tip = "单击设置轮播项目  ·  滚轮切换";
        if (Current is 0 or 1)
            tip = (alert.Length > 0 ? name.Text + alert + "\n" : "") + Thermal.Guide(Current) + "\n" + tip;
        if (!Equals(ToolTip, tip)) ToolTip = tip;
        if (panel?.IsVisible == true) panel.UpdateView();
    }
    void ResetTimer()
    {
        carousel.Stop();
        carousel.Interval = TimeSpan.FromSeconds(Options.Seconds);
        if (!Options.Paused && Options.Count > 1) carousel.Start();
    }
    void Advance(int step)
    {
        Current = Options.Next(Current, step);
        if (Options.Paused) { Options.Pinned = Current; Options.Save(); }
        ResetTimer(); RenderSample();
    }
    public bool Apply()
    {
        if (!Options.Has(Current)) Current = Options.Next(Current);
        Options.Pinned = Current;
        ResetTimer(); RenderSample();
        return Options.Save();
    }
    void ShutdownReader()
    {
        Stopping = true; position.Stop(); carousel.Stop(); stop.Cancel();
        reader.Wait(1500);
    }
    public void Stop()
    {
        ShutdownReader();
        Application.Current.Shutdown();
    }
}
