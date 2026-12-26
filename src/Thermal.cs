namespace PulseBar;

internal enum Heat { Normal, Warm, Hot }

internal sealed class Thermal
{
    // Fixed defaults for CPU package and GPU core readings. Review for other hardware.
    // These are early visual alerts, independent of firmware protections.
    static readonly (int Yellow, int Red)[] Limits = [(85, 95), (83, 90)];
    const int Cooldown = 2;
    readonly Heat[] levels = new Heat[Limits.Length];

    public Heat this[int index] => index is 0 or 1 ? levels[index] : Heat.Normal;

    public void Update(Sample? sample)
    {
        for (int index = 0; index < levels.Length; ++index)
        {
            if (sample?.Values[index] is not float v || !float.IsFinite(v))
            {
                levels[index] = Heat.Normal;
                continue;
            }

            // Match the displayed integer, even for fractional sensor values.
            var temp = Sample.DisplayNumber(v);
            var (yellow, red) = Limits[index];
            var last = levels[index];
            if (temp >= red || (last == Heat.Hot && temp > red - Cooldown))
                levels[index] = Heat.Hot;
            else if (temp >= yellow || (last != Heat.Normal && temp > yellow - Cooldown))
                levels[index] = Heat.Warm;
            else
                levels[index] = Heat.Normal;
        }
    }

    public string Label(int index) => this[index] switch
    {
        Heat.Warm => "偏高",
        Heat.Hot => "高温",
        _ => ""
    };

    public static string Guide(int index)
    {
        if (index is not (0 or 1)) return "";
        var (yellow, red) = Limits[index];
        return $"黄色预警 ≥ {yellow}°C    红色高温 ≥ {red}°C\n降至对应阈值以下 {Cooldown}°C 时解除";
    }
}
