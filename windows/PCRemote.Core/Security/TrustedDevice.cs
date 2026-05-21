namespace PCRemote.Core.Security;

public class TrustedDevice
{
    public string DeviceId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string PublicKeyBase64 { get; set; } = string.Empty;
    public string TransportKeyBase64 { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastSeenAtUtc { get; set; }
}
