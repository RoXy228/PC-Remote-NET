namespace PCRemote.Core.Models;

public class PairingSessionInfo
{
    public string PairingKeyBase64 { get; set; } = string.Empty;

    public string TlsFingerprint { get; set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; set; }
}
