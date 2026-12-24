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
internal sealed class Phone
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(5);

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
        try
        {
            while (true)
            {
                try
                {
                    var selector = BluetoothLEDevice.GetDeviceSelectorFromPairingState(true);
                    foreach (var found in await DeviceInformation.FindAllAsync(selector).AsTask(stop))
                        await FollowAsync(found.Id, stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // Bluetooth is off, missing, or the phone left mid-call. Windows reports these in many ways.
                }
                await Task.Delay(RetryInterval, stop);
            }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Returns at once if the device is not a reachable iPhone, otherwise when it disconnects.</summary>
    private async Task FollowAsync(string id, CancellationToken stop)
    {
        using var device = await BluetoothLEDevice.FromIdAsync(id).AsTask(stop);
        if (device is null) return;
        var services = await device.GetGattServicesForUuidAsync(AppleMedia.Service, BluetoothCacheMode.Uncached).AsTask(stop);
        if (services.Status != GattCommunicationStatus.Success || services.Services.Count == 0) return;

        using var service = services.Services[0];
        using var session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId).AsTask(stop);
        if (session.CanMaintainConnection) session.MaintainConnection = true;

        var gone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        device.ConnectionStatusChanged += (sender, _) =>
        {
            if (sender.ConnectionStatus == BluetoothConnectionStatus.Disconnected) gone.TrySetResult();
        };

        var all = await service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached).AsTask(stop);
        GattCharacteristic? Find(Guid uuid) => all.Characteristics.FirstOrDefault(c => c.Uuid == uuid);
        if (Find(AppleMedia.EntityUpdate) is not { } updates) return;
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

        try
        {
            // Encryption makes Windows use the pairing keys; without them the phone refuses.
            updates.ProtectionLevel = GattProtectionLevel.EncryptionRequired;
            var subscribed = await updates.WriteClientCharacteristicConfigurationDescriptorAsync(
                GattClientCharacteristicConfigurationDescriptorValue.Notify).AsTask(stop);
            if (subscribed != GattCommunicationStatus.Success) return;
            foreach (var request in AppleMedia.Subscriptions)
            {
                var status = await updates.WriteValueAsync(request.AsBuffer(), GattWriteOption.WriteWithResponse).AsTask(stop);
                if (status != GattCommunicationStatus.Success) return;
            }
            _commands = Find(AppleMedia.RemoteCommand);
            _media = media;
            if (device.ConnectionStatus == BluetoothConnectionStatus.Connected) await gone.Task.WaitAsync(stop);
        }
        finally
        {
            _media = null;
            _commands = null;
        }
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
