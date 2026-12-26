using System.Runtime.InteropServices;
using Dashboard.Core;

namespace Dashboard.App;

/// <summary>
/// Reads the load of this PC with what Windows gives any program, no administrator rights.
/// Processor temperature is not among it: that takes a kernel driver, so it stays null.
/// </summary>
internal sealed class SystemReader : IDisposable
{
    private const double BytesPerGb = 1024 * 1024 * 1024;

    private readonly nint _query;
    private readonly nint _gpuEngines;
    private CpuTimes? _lastCpu;

    public SystemReader()
    {
        // The English name works on Windows in any language. Without a video card the counter is missing.
        if (PdhOpenQuery(null, 0, out _query) != 0) return;
        if (PdhAddEnglishCounter(_query, @"\GPU Engine(*)\Utilization Percentage", 0, out _gpuEngines) != 0)
            _gpuEngines = 0;
    }

    /// <summary>Load is measured since the previous call, so the first call has none.</summary>
    public SystemState Read()
    {
        var (used, total) = ReadMemory();
        return new(ReadCpuPercent(), null, ReadGpuPercent(), ReadGpuTemp(), used, total);
    }

    public void Dispose()
    {
        if (_query != 0) _ = PdhCloseQuery(_query);
    }

    private double? ReadCpuPercent()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return null;
        var now = new CpuTimes(idle, kernel, user);
        var before = _lastCpu;
        _lastCpu = now;
        return before is { } last ? SystemLoad.CpuPercent(last, now) : null;
    }

    private static (double? Used, double? Total) ReadMemory()
    {
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref memory)) return (null, null);
        return (Math.Round((memory.TotalPhysical - memory.AvailablePhysical) / BytesPerGb, 1),
            Math.Round(memory.TotalPhysical / BytesPerGb, 1));
    }

    private double? ReadGpuPercent()
    {
        if (_gpuEngines == 0 || PdhCollectQueryData(_query) != 0) return null;
        var size = 0u;
        if (PdhGetFormattedCounterArray(_gpuEngines, FormatDouble, ref size, out _, 0) != MoreData) return null;
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(_gpuEngines, FormatDouble, ref size, out var count, buffer) != 0) return null;
            var usage = new List<(string, double)>();
            for (var i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(buffer + i * Marshal.SizeOf<CounterItem>());
                // 0 and 1 mean valid data; a program that has just started or closed has none.
                if (item.Status <= 1) usage.Add((Marshal.PtrToStringUni(item.Name) ?? "", item.Value));
            }
            return SystemLoad.GpuPercent(usage);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>The hottest video card, from the same source as Task Manager. Built-in graphics usually report 0.</summary>
    private static double? ReadGpuTemp()
    {
        var list = new AdapterList();
        if (D3DKMTEnumAdapters2(ref list) != 0 || list.Count == 0) return null;
        var adapters = new Adapter[list.Count];
        var pin = GCHandle.Alloc(adapters, GCHandleType.Pinned);
        try
        {
            list.Adapters = pin.AddrOfPinnedObject();
            if (D3DKMTEnumAdapters2(ref list) != 0) return null;
        }
        finally
        {
            pin.Free();
        }

        double? hottest = null;
        foreach (var adapter in adapters.Take((int)list.Count))
        {
            var tenths = ReadTemperature(adapter.Handle);
            if (tenths is > 0 and < 1500 && !(tenths / 10.0 <= hottest)) hottest = tenths / 10.0;
            var handle = adapter.Handle;
            _ = D3DKMTCloseAdapter(ref handle);
        }
        return hottest is { } value ? Math.Round(value, MidpointRounding.AwayFromZero) : null;
    }

    private static uint ReadTemperature(uint adapter)
    {
        var size = Marshal.SizeOf<AdapterPerformance>();
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(new AdapterPerformance(), buffer, false);
            var query = new AdapterQuery { Adapter = adapter, Type = AdapterPerformanceData, Data = buffer, Size = (uint)size };
            return D3DKMTQueryAdapterInfo(ref query) == 0
                ? Marshal.PtrToStructure<AdapterPerformance>(buffer).TemperatureTenths
                : 0;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private const uint FormatDouble = 0x200;
    private const uint MoreData = 0x800007D2;
    private const int AdapterPerformanceData = 62; // KMTQAITYPE_ADAPTERPERFDATA

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile;
        public ulong TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem
    {
        public nint Name;
        public uint Status;
        public double Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterList
    {
        public uint Count;
        public nint Adapters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Adapter
    {
        public uint Handle, LuidLow;
        public int LuidHigh;
        public uint Sources;
        public int PrecisePresentRegions;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterQuery
    {
        public uint Adapter;
        public int Type;
        public nint Data;
        public uint Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterPerformance
    {
        public uint PhysicalAdapter;
        public ulong MemoryFrequency, MaxMemoryFrequency, MaxMemoryFrequencyOverclocked, MemoryBandwidth, PcieBandwidth;
        public uint FanRpm, Power, TemperatureTenths;
        public byte PowerStateOverride;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);

    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? source, nint userData, out nint query);

    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(nint query, string path, nint userData, out nint counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(nint query);

    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static extern uint PdhGetFormattedCounterArray(nint counter, uint format, ref uint size, out uint count, nint items);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(nint query);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTEnumAdapters2(ref AdapterList adapters);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTQueryAdapterInfo(ref AdapterQuery query);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTCloseAdapter(ref uint adapter);
}
