namespace PCRemote.Core.Models;

public class RemoteRequestEnvelope
{
    public int Version { get; set; }

    public string DeviceId { get; set; } = string.Empty;

    public string PayloadBase64 { get; set; } = string.Empty;
}
