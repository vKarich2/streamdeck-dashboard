using System.Runtime.InteropServices.WindowsRuntime;
using Dashboard.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

namespace Dashboard.App;

/// <summary>
/// The track on an iPhone paired with this PC over Bluetooth. Other phones do not offer this service,
/// and Windows does not pass their track to programs.
/// </summary>
internal sealed class Phone(string folder)
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan SearchInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(5);
    private static readonly Guid Beacon = new("6B0E6D4C-52C1-4E0B-9C39-0D6E3B6E7A11");

    private const int MaxLogBytes = 100_000;

    private readonly string _log = Path.Combine(folder, "phone.log");
    private string _logged = "";
    private volatile AppleMedia? _media;
    private volatile GattCharacteristic? _commands;

    /// <summary>Whether the panel shows the phone's track now, so its buttons must control the phone.</summary>
    public volatile bool Shown;

    public MediaState? Read() => _media?.Read(Now);

    public void Send(PhoneCommand command)
    {
        if (_commands is not { } commands) throw new InvalidOperationException("Телефон отключился");
        var sending = commands.WriteValueAsync(new[] { (byte)command }.AsBuffer(), GattWriteOption.WriteWithResponse).AsTask();
        if (!sending.Wait(CommandTimeout) || sending.Result != GattCommunicationStatus.Success)
            throw new InvalidOperationException("Телефон не принял команду");
    }

    public async Task RunAsync(CancellationToken stop)
    {
        TryDeleteLog();
        try
        {
            while (true)
            {
                try
                {
                    if (await FindAsync(stop) is { } id) await FollowAsync(id, stop);
                    else Log("no iPhone among paired Bluetooth LE devices");
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // Bluetooth is off, missing, or the phone left mid-call. Windows reports these in many ways.
                    Log($"error: {e.GetType().Name} 0x{e.HResult:X8} {e.Message}");
                }
                await Task.Delay(SearchInterval, stop);
            }
        }
        catch (OperationCanceledException) { }
    }

    private static async Task<string?> FindAsync(CancellationToken stop)
    {
        var selector = BluetoothLEDevice.GetDeviceSelectorFromPairingState(true);
        foreach (var found in await DeviceInformation.FindAllAsync(selector).AsTask(stop))
        {
            if (found.Name.Contains("iPhone", StringComparison.OrdinalIgnoreCase)) return found.Id;
            using var device = await BluetoothLEDevice.FromIdAsync(found.Id).AsTask(stop);
            if (device?.Appearance.Category == BluetoothLEAppearanceCategories.Phone) return found.Id;
        }
        return null;
    }

    /// <summary>
    /// Stays with one phone until it is unpaired. The device and the session are held all the time: releasing them
    /// after a failed try would drop a connection that is still being set up. The first request after the phone changes
    /// its random address often fails as Unreachable, so failures are repeated.
    /// </summary>
    private async Task FollowAsync(string id, CancellationToken stop)
    {
        using var device = await BluetoothLEDevice.FromIdAsync(id).AsTask(stop);
        if (device is null) return;
        using var session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId).AsTask(stop);
        if (session.CanMaintainConnection) session.MaintainConnection = true;

        while (device.DeviceInformation.Pairing.IsPaired)
        {
            // An iPhone rarely lets itself be called, but it connects to a paired device it hears.
            using (await CallAsync(stop))
            {
                while (!await TrySubscribeAsync(device, stop))
                {
                    if (!device.DeviceInformation.Pairing.IsPaired) return;
                    await Task.Delay(RetryInterval, stop);
                }
            }
            await ListenAsync(device, stop);
        }
    }

    private sealed class Call(GattServiceProvider? provider) : IDisposable
    {
        public void Dispose() => provider?.StopAdvertising();
    }

    /// <summary>Announces this PC with an empty service, so that the phone can find it.</summary>
    private async Task<Call> CallAsync(CancellationToken stop)
    {
        try
        {
            var created = await GattServiceProvider.CreateAsync(Beacon).AsTask(stop);
            if (created.Error != BluetoothError.Success)
            {
                Log($"announcing: {created.Error}");
                return new Call(null);
            }
            created.ServiceProvider.StartAdvertising(new() { IsConnectable = true, IsDiscoverable = false });
            return new Call(created.ServiceProvider);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Not every adapter can do it. Calling the phone still may work.
            Log($"announcing: 0x{e.HResult:X8} {e.Message}");
            return new Call(null);
        }
    }

    private GattDeviceService? _service;

    private async Task<bool> TrySubscribeAsync(BluetoothLEDevice device, CancellationToken stop)
    {
        Release();
        try
        {
            var before = device.ConnectionStatus;
            var services = await device.GetGattServicesForUuidAsync(AppleMedia.Service, BluetoothCacheMode.Uncached).AsTask(stop);
            if (services.Status != GattCommunicationStatus.Success || services.Services.Count == 0)
                return Failed($"service: {services.Status}, found {services.Services?.Count ?? 0}, was {before}, now {device.ConnectionStatus}");
            _service = services.Services[0];

            var all = await _service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached).AsTask(stop);
            GattCharacteristic? Find(Guid uuid) => all.Characteristics.FirstOrDefault(c => c.Uuid == uuid);
            if (all.Status != GattCommunicationStatus.Success || Find(AppleMedia.EntityUpdate) is not { } updates)
                return Failed($"characteristics: {all.Status}, found {all.Characteristics?.Count ?? 0}");
            var attribute = Find(AppleMedia.EntityAttribute);

            var media = new AppleMedia();
            updates.ValueChanged += async (_, change) =>
            {
                var update = change.CharacteristicValue.ToArray();
                media.Apply(update, Now);
                if (attribute is null || !AppleMedia.IsTruncated(update)) return;
                try { await ReadWholeAsync(media, attribute, update); }
                catch (Exception) { /* The short value is already shown. */ }
            };

            // Encryption makes Windows use the pairing keys; without them the phone refuses.
            updates.ProtectionLevel = GattProtectionLevel.EncryptionRequired;
            var subscribed = await updates.WriteClientCharacteristicConfigurationDescriptorAsync(
                GattClientCharacteristicConfigurationDescriptorValue.Notify).AsTask(stop);
            if (subscribed != GattCommunicationStatus.Success) return Failed($"subscription: {subscribed}");
            foreach (var request in AppleMedia.Subscriptions)
            {
                var asked = await updates.WriteValueWithResultAsync(request.AsBuffer(), GattWriteOption.WriteWithResponse).AsTask(stop);
                if (asked.Status != GattCommunicationStatus.Success)
                    return Failed($"request {request[0]}: {asked.Status}, protocol error {asked.ProtocolError}");
            }
            _commands = Find(AppleMedia.RemoteCommand);
            _media = media;
            Log("connected");
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Failed($"error: {e.GetType().Name} 0x{e.HResult:X8} {e.Message}");
        }
    }

    private bool Failed(string reason)
    {
        Log(reason);
        return false;
    }

    /// <summary>Returns when the phone disconnects.</summary>
    private async Task ListenAsync(BluetoothLEDevice device, CancellationToken stop)
    {
        var gone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Changed(BluetoothLEDevice sender, object _)
        {
            if (sender.ConnectionStatus == BluetoothConnectionStatus.Disconnected) gone.TrySetResult();
        }
        device.ConnectionStatusChanged += Changed;
        try
        {
            if (device.ConnectionStatus == BluetoothConnectionStatus.Connected) await gone.Task.WaitAsync(stop);
            Log("disconnected");
        }
        finally
        {
            device.ConnectionStatusChanged -= Changed;
            Release();
        }
    }

    private void Release()
    {
        _media = null;
        _commands = null;
        _service?.Dispose();
        _service = null;
    }

    /// <summary>Only changes are written, so the file stays small. Track names never get here.</summary>
    private void Log(string line)
    {
        if (line == _logged) return;
        _logged = line;
        try
        {
            if (new FileInfo(_log) is { Exists: true, Length: > MaxLogBytes }) return;
            File.AppendAllText(_log, $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private void TryDeleteLog()
    {
        try { File.Delete(_log); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static async Task ReadWholeAsync(AppleMedia media, GattCharacteristic attribute, byte[] update)
    {
        var asked = await attribute.WriteValueAsync(update[..2].AsBuffer(), GattWriteOption.WriteWithResponse);
        if (asked != GattCommunicationStatus.Success) return;
        var whole = await attribute.ReadValueAsync(BluetoothCacheMode.Uncached);
        if (whole.Status == GattCommunicationStatus.Success)
            media.Set(update[0], update[1], whole.Value.ToArray(), Now);
    }

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}
