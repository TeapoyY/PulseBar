using PulseBar;

// No sensor access, settings writes or administrator privileges required.
static void Check(bool pass, string name)
{
    if (!pass) throw new InvalidOperationException(name);
}

static Sample Reading(float? cpu, float? gpu) =>
    new([cpu, gpu, 100, 100, 70, 80, 95, 130], "CPU", "GPU");

var prefs = new Preferences { Enabled = 0b10001001 };
Check(prefs.Count == 3, "selected metric count");
Check(prefs.Next(0) == 3 && prefs.Next(7) == 0, "forward order");
Check(prefs.Next(0, -1) == 7, "backward wrap");
prefs.Enabled = 2;
Check(prefs.Next(1) == 1, "pin one reading");

foreach (var (index, yellow, red) in new[] { (0, 85, 95), (1, 83, 90) })
{
    var alerts = new Thermal();
    void Expect(float? value, Heat expected)
    {
        alerts.Update(index == 0 ? Reading(value, 50) : Reading(50, value));
        Check(alerts[index] == expected, $"metric {index}, input {value}, expected {expected}");
        Check(alerts[1 - index] == Heat.Normal, "independent temperature states");
        Check(Enumerable.Range(2, 6).All(i => alerts[i] == Heat.Normal), "non-thermal readings");
    }
    Expect(yellow - 1, Heat.Normal);
    Expect(yellow, Heat.Warm);
    Expect(yellow - 1, Heat.Warm);
    Expect(yellow - 2, Heat.Normal);
    Expect(yellow - 0.5f, Heat.Warm);
    Expect(red - 1, Heat.Warm);
    Expect(red, Heat.Hot);
    Expect(red - 1, Heat.Hot);
    Expect(red - 2, Heat.Warm);
    Expect(100, Heat.Hot);
    Expect(40, Heat.Normal);
    Expect(100, Heat.Hot);
    Expect(null, Heat.Normal);
    Expect(float.NaN, Heat.Normal);
    Expect(float.PositiveInfinity, Heat.Normal);
    alerts.Update(null);
    Check(alerts[index] == Heat.Normal, "stale reading");
}

var history = new History();
for (int i = 0; i < 28; i++) history.Add(Reading(42, 50));
Check(history.Plot(1).Trace.Bounds.Height == 0, "flat readings");
history.Add(Reading(42, 51));
Check(history.Plot(1).Trace.Bounds.Height > 0, "one-degree movement");
for (int i = 0; i < 27; i++) history.Add(Reading(42, 51));
Check(history.Plot(1).Trace.Bounds.Height == 0, "old readings discarded");
history.Add(Reading(42, null));
history.Add(Reading(42, 46));
Check(history.Plot(1).Trace.Bounds.IsEmpty, "no line across missing data");
Console.WriteLine("PulseBar checks passed.");
