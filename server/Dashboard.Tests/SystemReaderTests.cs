using Dashboard.App;

namespace Dashboard.Tests;

/// <summary>Reads the real PC. Values depend on the machine, so only what must hold everywhere is checked.</summary>
public sealed class SystemReaderTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private sealed class WindowsFactAttribute : FactAttribute
    {
        public WindowsFactAttribute()
        {
            if (!OperatingSystem.IsWindows()) Skip = "Windows only";
        }
    }

    [WindowsFact]
    public void ReadsThisPcWithoutAdministratorRights()
    {
        using var reader = new SystemReader();
        reader.Read();
        Thread.Sleep(1500);
        var state = reader.Read();
        output.WriteLine(state.ToString());

        Assert.InRange(state.CpuPercent!.Value, 0, 100);
        Assert.InRange(state.RamUsedGb!.Value, 0.1, state.RamTotalGb!.Value);
        // A build server may have no video card; a wrong value is still an error.
        if (state.GpuPercent is { } load) Assert.InRange(load, 0, 100);
        if (state.GpuTemp is { } temp) Assert.InRange(temp, 1, 150);
    }
}
