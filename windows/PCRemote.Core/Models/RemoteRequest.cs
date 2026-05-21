using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PCRemote.Core.Models;

public class RemoteRequest
{
    public int Version { get; set; } = 2;
    public long Timestamp { get; set; }
    public string Nonce { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public string? Data { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string DevicePublicKey { get; set; } = string.Empty;
    public string Signature { get; set; } = string.Empty;
}
