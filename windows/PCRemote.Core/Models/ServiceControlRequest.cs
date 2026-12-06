namespace PCRemote.Core.Models;

public class ServiceControlRequest
{
    public string Command { get; set; } = string.Empty;

    public string? DeviceId { get; set; }

    public int DurationSeconds { get; set; }

    public string? Data { get; set; }
}
