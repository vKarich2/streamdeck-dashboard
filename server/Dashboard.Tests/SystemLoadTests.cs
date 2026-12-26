using Dashboard.Core;

namespace Dashboard.Tests;

public sealed class SystemLoadTests
{
    [Fact]
    public void CpuPercentIsTheBusyShareBetweenTwoReadings()
    {
        // Windows counts idle time inside kernel time.
        var before = new CpuTimes(Idle: 1000, Kernel: 1500, User: 500);
        var after = new CpuTimes(Idle: 1060, Kernel: 1580, User: 520);
        Assert.Equal(40, SystemLoad.CpuPercent(before, after));
    }

    [Fact]
    public void CpuPercentIsUnknownWhenNoTimePassed()
    {
        var same = new CpuTimes(1, 2, 3);
        Assert.Null(SystemLoad.CpuPercent(same, same));
    }

    [Fact]
    public void GpuPercentIsTheBusiestEngineAcrossAllPrograms() =>
        Assert.Equal(55, SystemLoad.GpuPercent([
            ("pid_10_luid_0x00000000_0x0000AAAA_phys_0_eng_0_engtype_3D", 30.4),
            ("pid_22_luid_0x00000000_0x0000AAAA_phys_0_eng_0_engtype_3D", 24.2),
            ("pid_10_luid_0x00000000_0x0000AAAA_phys_0_eng_1_engtype_Copy", 40),
            ("pid_10_luid_0x00000000_0x0000BBBB_phys_0_eng_0_engtype_3D", 50),
        ]));

    [Fact]
    public void GpuPercentStaysWithinAHundred() =>
        Assert.Equal(100, SystemLoad.GpuPercent([("pid_1_luid_a_eng_0", 70), ("pid_2_luid_a_eng_0", 60)]));

    [Fact]
    public void GpuPercentIsUnknownWithoutEngines() => Assert.Null(SystemLoad.GpuPercent([]));
}
