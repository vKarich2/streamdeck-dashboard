namespace Dashboard.Core;

/// <summary>The "history" topic: one point per 10 seconds, oldest first, null where there was no data.</summary>
public sealed record HistoryState(IReadOnlyList<double?> CpuPercent, IReadOnlyList<double?> GpuTemp);

/// <summary>Collects the last 10 minutes for the charts, so a reloaded panel gets them at once.</summary>
public sealed class SystemHistory
{
    private const int SecondsPerPoint = 10;
    private const int MaxPoints = 61;

    private readonly List<double?> _cpu = [];
    private readonly List<double?> _gpuTemp = [];
    private readonly List<SystemState> _current = [];
    private long _slot;

    /// <summary>Takes one reading and returns the finished points.</summary>
    public HistoryState Add(SystemState state, DateTimeOffset now)
    {
        var slot = now.ToUnixTimeSeconds() / SecondsPerPoint;
        if (_current.Count > 0 && slot != _slot) FinishPoint(slot - _slot - 1);
        _slot = slot;
        _current.Add(state);
        return new([.. _cpu], [.. _gpuTemp]);
    }

    private void FinishPoint(long missed)
    {
        if (missed is < 0 or >= MaxPoints)
        {
            _cpu.Clear();
            _gpuTemp.Clear();
        }
        else
        {
            Append(_cpu, _current.Average(s => s.CpuPercent), (int)missed);
            Append(_gpuTemp, _current.Average(s => s.GpuTemp), (int)missed);
        }
        _current.Clear();
    }

    private static void Append(List<double?> points, double? average, int missed)
    {
        points.Add(average is { } value ? Math.Round(value, MidpointRounding.AwayFromZero) : null);
        points.AddRange(Enumerable.Repeat<double?>(null, missed));
        points.RemoveRange(0, Math.Max(0, points.Count - MaxPoints));
    }
}
