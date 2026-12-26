using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace PulseBar;

internal static class Taskbar
{
    [StructLayout(LayoutKind.Sequential)]
    struct Box { public int Left, Top, Right, Bottom; public int Height => Bottom - Top; public int Width => Right - Left; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindow(string cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowEx(nint parent, nint after, string cls, string? name);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint w, out Box r);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint w);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint w);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint w, nint order, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint w, int index);
    [DllImport("user32.dll")] static extern int SetWindowLongW(nint w, int index, int value);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(nint w, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object? o);

    public static nint MakeTool(Window window, bool activate)
    {
        var hwnd = new WindowInteropHelper(window).EnsureHandle();
        SetWindowLongW(hwnd, -20, GetWindowLongW(hwnd, -20) | 0x80 | (activate ? 0 : 0x08000000));
        return hwnd;
    }
    static nint Child(nint w, string name) => w == 0 ? 0 : FindWindowEx(w, 0, name, null);
    static bool HitButton(nint list, int x, int y)
    {
        Guid id = new("618736e0-3c3d-11cf-810c-00aa00389b71");
        object? toolbar = null;
        try
        {
            if (AccessibleObjectFromWindow(list, 0xfffffffc, ref id, out toolbar) == 0 && toolbar != null)
            {
                object? hit = ((dynamic)toolbar).accHitTest(x, y);
                return hit != null && hit is not 0;
            }
        }
        catch (Exception) { }
        finally { if (toolbar != null && Marshal.IsComObject(toolbar)) Marshal.ReleaseComObject(toolbar); }
        return false;
    }
    static bool Fullscreen(int width, int height)
    {
        var w = GetForegroundWindow();
        if (w == 0 || !GetWindowRect(w, out var b) || b.Left > 0 || b.Top > 0 || b.Right < width || b.Bottom < height) return false;
        return w != FindWindow("Progman", null) && Child(w, "SHELLDLL_DefView") == 0;
    }
    public static bool LightTheme()
    {
        try { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1; }
        catch { return false; }
    }
    public record struct Spot(int X, int Y, int Width, int Height, bool Floating, bool Above, double Scale, int ScreenW, int ScreenH);
    public static Spot? Locate()
    {
        int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
        var shell = FindWindow("Shell_TrayWnd", null);
        if (shell == 0 || !IsWindowVisible(shell) || !GetWindowRect(shell, out var b) || Fullscreen(sw, sh)) return null;
        double scale = Math.Max(1, GetDpiForWindow(shell) / 96d);
        int w = (int)Math.Round(78 * scale), h = (int)Math.Round(40 * scale);
        bool horizontal = b.Width > b.Height;
        if (horizontal && (b.Top > sh - 5 || b.Bottom < 5)) return null;
        bool above = b.Top > sh / 2;
        if (!horizontal)
        {
            return new(b.Left < sw / 2 ? b.Right + 6 : b.Left - w - 6, sh - h - 8, w, h, true, true, scale, sw, sh);
        }
        var tray = Child(shell, "TrayNotifyWnd");
        int end = GetWindowRect(tray, out var tr) && tr.Left > w ? tr.Left : sw - (int)(300 * scale);
        var list = Child(Child(Child(shell, "ReBarWindow32"), "MSTaskSwWClass"), "MSTaskListWClass");
        if (list == 0) list = Child(Child(shell, "MSTaskSwWClass"), "MSTaskListWClass");
        if (list != 0 && GetWindowRect(list, out var rect) && rect.Right > w) end = Math.Min(end, rect.Right);
        int x = Math.Clamp(end - w, 0, sw - w);
        int y = b.Top + b.Height / 2;
        if (b.Height < 30 * scale || (list != 0 && HitButton(list, x + 2, y)))
        {
            return new(x, above ? b.Top - h - 6 : b.Bottom + 6, w, h, true, above, scale, sw, sh);
        }
        h = Math.Min(h, b.Height);
        return new(x, y - h / 2, w, h, false, above, scale, sw, sh);
    }
    public static void Move(nint w, Spot p)
    {
        SetWindowPos(w, -1, p.X, p.Y, p.Width, p.Height, 0x10 | 0x200);
    }
    public static void Panel(nint w, Spot pos, double panelW, double panelH)
    {
        int width = (int)Math.Round(panelW * pos.Scale), height = (int)Math.Round(panelH * pos.Scale);
        int gap = (int)(6 * pos.Scale);
        int x = Math.Clamp(pos.X + pos.Width / 2 - width / 2, 0, Math.Max(0, pos.ScreenW - width));
        int y = Math.Clamp(pos.Above ? pos.Y - height - gap : pos.Y + pos.Height + gap, 0, Math.Max(0, pos.ScreenH - height));
        SetWindowPos(w, -1, x, y, width, height, 0x10);
    }
}
