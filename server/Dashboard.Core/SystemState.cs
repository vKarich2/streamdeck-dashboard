namespace Dashboard.Core;

/// <summary>The "system" topic. A null field means this PC does not report the value.</summary>
public sealed record SystemState(
    double? CpuPercent, double? CpuTemp, double? GpuPercent, double? GpuTemp, double? RamUsedGb, double? RamTotalGb);
