namespace PCRemote.Core.Models;

public class RegisterTrustedDeviceRequest
{
    public string DeviceId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string DevicePublicKey { get; set; } = string.Empty;
}
