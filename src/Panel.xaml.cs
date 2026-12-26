using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PulseBar;

public partial class SettingsPanel : Window
{
    static readonly Geometry Thermometer = Geometry.Parse("M5,9 V3 A2,2 0 0 1 9,3 V9 A3.7,3.7 0 1 1 5,9 Z M7,7 V12 M12,3 H14 M12,6 H13");
    static readonly Geometry Bolt = Geometry.Parse("M9,1 L2,9 H7 L6,15 14,6 H9 Z");
    static readonly Geometry[] Icons =
    [
        Thermometer, Thermometer,
        Geometry.Parse("M4,3 H12 Q13,3 13,4 V12 Q13,13 12,13 H4 Q3,13 3,12 V4 Q3,3 4,3 Z M6,6 H10 V10 H6 Z M6,1 V3 M10,1 V3 M6,13 V15 M10,13 V15 M1,6 H3 M1,10 H3 M13,6 H15 M13,10 H15"),
        Geometry.Parse("M1,3 H14 Q15,3 15,4 V11 H1 Z M1,2 V14 M4,13 H10 M11,7 A2,2 0 1 1 7,7 A2,2 0 1 1 11,7"),
        Geometry.Parse("M1,5 Q1,4 2,4 H14 Q15,4 15,5 V11 H1 Z M4,7 V8 M8,7 V8 M12,7 V8 M3,11 V13 M6,11 V13 M10,11 V13 M13,11 V13"),
        Geometry.Parse("M1,5 L8,1 15,5 8,9 Z M1,8 L8,12 15,8 M1,11 L8,15 15,11"),
        Bolt, Bolt
    ];
    readonly Widget widget;
    readonly CheckBox[] items = new CheckBox[8];
    readonly nint hwnd;
    bool saved = true;
    string? hint;
    DateTime hintUntil;
    public SettingsPanel(Widget widget)
    {
        this.widget = widget;
        InitializeComponent();
        hwnd = Taskbar.MakeTool(this, true);
        var prefs = widget.Options;
        for (int k = 0; k < 8; k++)
        {
            int i = k;
            string name = Preferences.Names[i].Replace("CPU", "CPU ").Replace("GPU", "GPU ");
            CheckBox item = new() { Content = name, IsChecked = prefs.Has(i) };
            AutomationProperties.SetName(item, name);
            void Changed(object sender, RoutedEventArgs e)
            {
                if (item.IsChecked == prefs.Has(i)) return;
                if (!item.IsChecked.GetValueOrDefault() && prefs.Count == 1)
                {
                    item.IsChecked = true;
                    hint = "至少保留一个轮播项目";
                    hintUntil = DateTime.UtcNow.AddSeconds(3);
                    UpdateView();
                    return;
                }
                if (item.IsChecked == true) prefs.Enabled |= 1 << i;
                else prefs.Enabled &= ~(1 << i);
                Save();
            }
            item.Checked += Changed;
            item.Unchecked += Changed;
            Tiles.Children.Add(items[i] = item);
        }
        foreach (int seconds in Preferences.Intervals)
        {
            RadioButton r = new() { Content = seconds + " 秒", GroupName = "Interval", IsChecked = seconds == prefs.Seconds };
            r.Checked += (_, _) => { prefs.Seconds = seconds; Save(); };
            Times.Children.Add(r);
        }
        Deactivated += (_, _) => { if (IsVisible) Hide(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Hide(); };
        Closing += (_, e) => { if (!widget.Stopping) { e.Cancel = true; Hide(); } };
    }
    internal void Place(Taskbar.Spot p)
    {
        double room = (p.Above ? p.Y : p.ScreenH - p.Y - p.Height) / p.Scale;
        Height = Math.Clamp(room - 14, 442, 554);
        Taskbar.Panel(hwnd, p, Width, Height);
    }
    void Save()
    {
        hint = null;
        saved = widget.Apply();
        UpdateView();
    }
    public void UpdateView()
    {
        var prefs = widget.Options;
        Counter.Text = prefs.Count + "/8";
        PauseLabel.Text = prefs.Paused ? "继续轮播" : "暂停轮播";
        AutomationProperties.SetName(Pause, PauseLabel.Text);
        PauseIcon.Data = Geometry.Parse(prefs.Paused ? "M0,0 L9,5 0,10 Z" : "M0,0 H3 V10 H0 Z M6,0 H9 V10 H6 Z");
        for (int i = 0; i < 8; i++)
        {
            var (trace, area) = widget.History.Plot(i);
            items[i].DataContext = new
            {
                Value = widget.Data?.Text(i) ?? "…",
                Current = widget.Current == i,
                Level = widget.Alerts[i].ToString(),
                Note = widget.Alerts.Label(i),
                Icon = Icons[i],
                Trace = trace,
                Area = area
            };
            string status = ((widget.Data?.Text(i) ?? "正在读取") + " " + widget.Alerts.Label(i)).TrimEnd();
            AutomationProperties.SetItemStatus(items[i], status);
            string tip = "正在读取";
            if (widget.Data is Sample d)
            {
                tip = d.Values[i] == null ? (i is 0 or 6 ? "暂未读到传感器，请检查 PawnIO 服务" : "该传感器暂无数据") :
                    i is 0 or 2 or 6 ? d.Cpu : i == 4 ? "物理内存" : d.Gpu;
            }
            if (i is 0 or 1) tip += "\n" + Thermal.Guide(i);
            if (!Equals(items[i].ToolTip, tip)) items[i].ToolTip = tip;
        }
        string level = widget.Alerts[widget.Current] switch { Heat.Hot => "Hot", Heat.Warm => "Amber", _ => "Active" };
        Signal.Fill = (Brush)FindResource(level);
        string state = prefs.Count == 1 ? "固定显示" : prefs.Paused ? "已暂停" : "正在显示";
        Status.Text = !saved ? "设置保存失败" : hint != null && DateTime.UtcNow < hintUntil ? hint :
            state + "  ·  " + items[widget.Current].Content;
    }
    void TogglePause(object sender, RoutedEventArgs e) { widget.Options.Paused = !widget.Options.Paused; Save(); }
    void Dismiss(object sender, RoutedEventArgs e) => Hide();
    void Quit(object sender, RoutedEventArgs e) => widget.Stop();
}
