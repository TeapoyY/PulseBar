using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;

namespace PulseBar;

public sealed class Preferences
{
    public static readonly string[] Names = ["CPU温度", "GPU温度", "CPU使用率", "GPU使用率", "内存使用率", "显存使用率", "CPU功耗", "GPU功耗"];
    public static readonly int[] Intervals = [1, 2, 3, 5, 10];
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseBar");
    static readonly string FileName = Path.Combine(Dir, "settings.json");
    public int Enabled { get; set; } = 15;
    public int Seconds { get; set; } = 3;
    public bool Paused { get; set; }
    public int Pinned { get; set; }
    public bool Has(int i) => (Enabled & (1 << i)) != 0;
    [System.Text.Json.Serialization.JsonIgnore]
    public int Count => System.Numerics.BitOperations.PopCount((uint)Enabled);
    public int Next(int current, int step = 1)
    {
        for (int i = 0; i < 8; i++)
        {
            current = (current + step + 8) % 8;
            if (Has(current)) return current;
        }
        return 0;
    }
    public static Preferences Load()
    {
        try
        {
            var p = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FileName));
            if (p != null && p.Enabled is > 0 and < 256 && Intervals.Contains(p.Seconds))
            {
                if (p.Pinned is < 0 or > 7 || !p.Has(p.Pinned)) p.Pinned = p.Next(-1);
                return p;
            }
        }
        catch (Exception) { }
        return new();
    }
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FileName + ".tmp", JsonSerializer.Serialize(this));
            File.Move(FileName + ".tmp", FileName, true);
            return true;
        }
        catch (Exception) { return false; }
    }
}

public sealed record Sample(float?[] Values, string Cpu, string Gpu)
{
    public static double DisplayNumber(float value) => Math.Round(value, MidpointRounding.AwayFromZero);

    public string Text(int i)
    {
        if (Values[i] is not float value || !float.IsFinite(value)) return "—";
        return DisplayNumber(value).ToString("0") + (i < 2 ? "°C" : i < 6 ? "%" : " W");
    }
}

internal class Reader
{
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length, Load;
        public ulong Total, Available, TotalPage, FreePage, TotalVirtual, FreeVirtual, Extended;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
    static float? Read(IHardware? hardware, SensorType type, params string[] names)
    {
        if (hardware == null) return null;
        var sensors = hardware.Sensors;
        foreach (var name in names)
            foreach (var s in sensors)
                if (s.SensorType == type && s.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && s.Value is float v && float.IsFinite(v)) return v;
        return null;
    }
    static bool Refresh(IHardware? h)
    {
        try { if (h != null) { h.Update(); return true; } } catch (Exception) { }
        return false;
    }
    public static void Run(CancellationToken token, Action<Sample> publish)
    {
        // Keep hardware calls and initialization off the UI thread.
        while (!token.IsCancellationRequested)
        {
            var c = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
            try
            {
                c.Open();
                var cpu = c.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
                var gpu = c.Hardware.Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                     .OrderByDescending(h => h.HardwareType == HardwareType.GpuNvidia ? 2 : h.HardwareType == HardwareType.GpuAmd ? 1 : 0).FirstOrDefault();
                int failures = 0;
                while (!token.IsCancellationRequested)
                {
                    var v = new float?[8];
                    bool cpuOK = Refresh(cpu), gpuOK = Refresh(gpu);
                    if (cpuOK)
                    {
                        v[0] = Read(cpu, SensorType.Temperature, "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "CPU (Tctl/Tdie)", "Core Max", "Core Average", "CPU Cores");
                        v[2] = Read(cpu, SensorType.Load, "CPU Total");
                        v[6] = Read(cpu, SensorType.Power, "CPU Package", "Package", "CPU PPT");
                    }
                    if (gpuOK)
                    {
                        v[1] = Read(gpu, SensorType.Temperature, "GPU Core", "GPU Temperature", "GPU Edge");
                        v[3] = Read(gpu, SensorType.Load, "GPU Core", "D3D 3D", "GPU 3D");
                        v[5] = Read(gpu, SensorType.Load, "GPU Memory", "GPU Memory Usage");
                        if (v[5] == null && Read(gpu, SensorType.SmallData, "GPU Memory Total") is float total && total > 0)
                            v[5] = Read(gpu, SensorType.SmallData, "GPU Memory Used") * 100 / total;
                        v[7] = Read(gpu, SensorType.Power, "GPU Package", "GPU Board Power", "GPU Total", "GPU Core");
                    }
                    var m = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
                    if (GlobalMemoryStatusEx(ref m) && m.Total > 0) v[4] = 100f * (m.Total - m.Available) / m.Total;
                    publish(new(v, cpu?.Name ?? "未识别 CPU", gpu?.Name ?? "未识别 GPU"));
                    if (!cpuOK || (gpu != null && !gpuOK)) failures++; else failures = 0;
                    if (token.WaitHandle.WaitOne(1000) || failures >= 10) break;
                }
            }
            catch (Exception)
            {
                publish(new(new float?[8], "读取失败", "读取失败"));
            }
            finally { try { c.Close(); } catch (Exception) { } }
            if (token.WaitHandle.WaitOne(5000)) break;
        }
    }
}
