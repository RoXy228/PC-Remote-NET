namespace PCRemote.Core.Models;

public class RegisterTrustedDeviceResponse
{
    public string TransportKeyBase64 { get; set; } = string.Empty;
    public string TlsFingerprint { get; set; } = string.Empty;
}
