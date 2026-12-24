using Dashboard.Core;

namespace Dashboard.Tests;

public sealed class SystemHistoryTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
    private readonly SystemHistory _history = new();

    private HistoryState Add(double second, double? cpu, double? gpuTemp = null) =>
        _history.Add(new SystemState(cpu, null, null, gpuTemp, null, null), Start.AddSeconds(second));

    [Fact]
    public void AveragesEveryTenSecondsIntoOnePoint()
    {
        Assert.Empty(Add(0, 10, 50).CpuPercent);
        Assert.Empty(Add(8, 21, 51).CpuPercent);
        var history = Add(10, 90, 90);
        Assert.Equal([16], history.CpuPercent);
        Assert.Equal([51], history.GpuTemp);
    }

    [Fact]
    public void KeepsUnknownValuesAsGaps()
    {
        Add(0, 10);
        Assert.Equal([null], Add(10, 20).GpuTemp);
    }

    [Fact]
    public void LeavesAGapForTheTimeThePcSlept()
    {
        Add(0, 10);
        Assert.Equal([10, null, null], Add(30, 40).CpuPercent);
    }

    [Fact]
    public void KeepsTheLastTenMinutes()
    {
        HistoryState history = null!;
        for (var i = 0; i <= 70; i++) history = Add(i * 10, i);
        Assert.Equal(61, history.CpuPercent.Count);
        Assert.Equal(9, history.CpuPercent[0]);
        Assert.Equal(69, history.CpuPercent[^1]);
    }

    [Fact]
    public void StartsOverAfterALongSleepOrAClockSetBack()
    {
        Add(0, 10);
        Assert.Empty(Add(100_000, 20).CpuPercent);
        Assert.Empty(Add(50, 30).CpuPercent);
    }
}
