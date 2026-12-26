namespace Dashboard.Core;

/// <summary>Processor time since start, as Windows counts it: Kernel includes Idle.</summary>
public readonly record struct CpuTimes(ulong Idle, ulong Kernel, ulong User);

/// <summary>Turns raw Windows counters into percentages.</summary>
public static class SystemLoad
{
    public static double? CpuPercent(CpuTimes before, CpuTimes after)
    {
        var total = after.Kernel - before.Kernel + (after.User - before.User);
        if (total == 0) return null;
        return Percent(100.0 * (total - (after.Idle - before.Idle)) / total);
    }

    /// <summary>
    /// The busiest engine of any video card, as in Task Manager. Windows reports each program separately
    /// under names like "pid_10_luid_0x0_0xAAAA_phys_0_eng_0_engtype_3D".
    /// </summary>
    public static double? GpuPercent(IEnumerable<(string Name, double Percent)> usage)
    {
        var engines = usage
            .GroupBy(u => u.Name[Math.Max(0, u.Name.IndexOf("luid_", StringComparison.Ordinal))..], u => u.Percent)
            .Select(engine => engine.Sum())
            .ToList();
        return engines.Count == 0 ? null : Percent(engines.Max());
    }

    private static double Percent(double value) =>
        Math.Round(Math.Clamp(value, 0, 100), MidpointRounding.AwayFromZero);
}
