using System.Text.Json;
using PCRemote.Core.Models;

namespace PCRemote.Core.Security;

public class TrustedDeviceStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, TrustedDevice> _devices;

    public TrustedDeviceStore()
    {
        var (devices, needsSave) = LoadDevices();
        _devices = devices;

        if (needsSave)
            SaveDevices();
    }

    public bool HasTrustedDevices
    {
        get
        {
            lock (_gate)
                return _devices.Count > 0;
        }
    }

    public bool TryGet(string deviceId, out TrustedDevice device)
    {
        lock (_gate)
            return _devices.TryGetValue(deviceId, out device!);
    }

    public IReadOnlyList<TrustedDevice> GetAll()
    {
        lock (_gate)
        {
            return _devices.Values
                .OrderBy(d => d.DeviceName, StringComparer.OrdinalIgnoreCase)
                .Select(Clone)
                .ToList();
        }
    }

    public IReadOnlyList<TrustedDeviceInfo> GetAllInfos()
    {
        lock (_gate)
        {
            return _devices.Values
                .OrderBy(d => d.DeviceName, StringComparer.OrdinalIgnoreCase)
                .Select(d => new TrustedDeviceInfo
                {
                    DeviceId = d.DeviceId,
                    DeviceName = d.DeviceName,
                    CreatedAtUtc = d.CreatedAtUtc,
                    LastSeenAtUtc = d.LastSeenAtUtc
                })
                .ToList();
        }
    }

    public TrustedDevice RegisterOrUpdate(
        string deviceId,
        string deviceName,
        string publicKeyBase64,
        string? transportKeyBase64 = null)
    {
        lock (_gate)
        {
            var now = DateTime.UtcNow;

            if (!_devices.TryGetValue(deviceId, out var device))
            {
                device = new TrustedDevice
                {
                    DeviceId = deviceId,
                    CreatedAtUtc = now
                };

                _devices[deviceId] = device;
            }

            device.DeviceName = deviceName;
            device.PublicKeyBase64 = publicKeyBase64;
            if (!string.IsNullOrWhiteSpace(transportKeyBase64))
                device.TransportKeyBase64 = transportKeyBase64;
            device.LastSeenAtUtc = now;

            SaveDevices();

            return Clone(device);
        }
    }

    public TrustedDevice MarkSeen(string deviceId, string deviceName)
    {
        lock (_gate)
        {
            var device = _devices[deviceId];
            device.DeviceName = deviceName;
            device.LastSeenAtUtc = DateTime.UtcNow;

            SaveDevices();

            return Clone(device);
        }
    }

    public TrustedDevice UpdateTransportKey(string deviceId, string transportKeyBase64)
    {
        lock (_gate)
        {
            var device = _devices[deviceId];
            device.TransportKeyBase64 = transportKeyBase64;
            SaveDevices();

            return Clone(device);
        }
    }

    public bool Remove(string deviceId)
    {
        lock (_gate)
        {
            var removed = _devices.Remove(deviceId);
            if (removed)
                SaveDevices();

            return removed;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _devices.Clear();
            SaveDevices();
        }
    }

    private static (Dictionary<string, TrustedDevice> Devices, bool NeedsSave) LoadDevices()
    {
        try
        {
            if (!File.Exists(ProgramDataPaths.TrustedDevicesPath))
                return (new Dictionary<string, TrustedDevice>(StringComparer.Ordinal), false);

            var json = File.ReadAllText(ProgramDataPaths.TrustedDevicesPath);
            var devices = JsonSerializer.Deserialize<List<TrustedDevice>>(json) ?? [];
            var validDevices = devices
                .Where(IsValidTrustedDevice)
                .ToDictionary(d => d.DeviceId, Clone, StringComparer.Ordinal);

            return (validDevices, validDevices.Count != devices.Count);
        }
        catch
        {
            return (new Dictionary<string, TrustedDevice>(StringComparer.Ordinal), false);
        }
    }

    private void SaveDevices()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProgramDataPaths.TrustedDevicesPath)!);

        var devices = _devices.Values
            .OrderBy(d => d.DeviceName, StringComparer.OrdinalIgnoreCase)
            .Select(Clone)
            .ToList();

        var json = JsonSerializer.Serialize(
            devices,
            new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(ProgramDataPaths.TrustedDevicesPath, json);
        SensitiveFileAcl.ProtectIfPossible(ProgramDataPaths.TrustedDevicesPath);
    }

    private static TrustedDevice Clone(TrustedDevice device)
    {
        return new TrustedDevice
        {
            DeviceId = device.DeviceId,
            DeviceName = device.DeviceName,
            PublicKeyBase64 = device.PublicKeyBase64,
            TransportKeyBase64 = device.TransportKeyBase64,
            CreatedAtUtc = device.CreatedAtUtc,
            LastSeenAtUtc = device.LastSeenAtUtc
        };
    }

    private static bool IsValidTrustedDevice(TrustedDevice device)
    {
        return !string.IsNullOrWhiteSpace(device.DeviceId) &&
               !string.IsNullOrWhiteSpace(device.PublicKeyBase64) &&
               !string.IsNullOrWhiteSpace(device.TransportKeyBase64);
    }
}
