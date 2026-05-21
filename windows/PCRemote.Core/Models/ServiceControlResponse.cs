namespace PCRemote.Core.Models;

public class ServiceControlResponse
{
    public bool Ok { get; set; }

    public string? Message { get; set; }

    public string? ErrorCode { get; set; }

    public string? Data { get; set; }
}
