using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using PCRemote.Core.Localization;

namespace PCRemote.Core.Networking;

public class NetworkInfo
{
    public string IP { get; set; } = "0.0.0.0";
    public string MAC { get; set; } = "00:00:00:00:00:00";
    public string Type { get; set; } = LocalizationManager.GetString(StringKeys.NetworkTypeNotFound);
    public IReadOnlyList<string> LocalIps { get; init; } = Array.Empty<string>();
}

public static class NetworkUtils
{
    public static NetworkInfo GetNetworkInfo()
    {
        var interfaces = GetCandidateInterfaces(includeVirtualAdapters: false);

        if (interfaces.Count == 0)
            interfaces = GetCandidateInterfaces(includeVirtualAdapters: true);

        if (interfaces.Count == 0)
            return new NetworkInfo();

        var orderedInterfaces = OrderInterfaces(interfaces);
        var selected = orderedInterfaces[0];
        var localIps = orderedInterfaces
            .SelectMany(GetIpv4Addresses)
            .Select(a => a.Address.ToString())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new NetworkInfo
        {
            IP = localIps.FirstOrDefault() ?? "0.0.0.0",
            MAC = FormatMac(selected.GetPhysicalAddress()),
            Type = GetTypeName(selected.NetworkInterfaceType),
            LocalIps = localIps
        };
    }

    private static List<NetworkInterface> GetCandidateInterfaces(bool includeVirtualAdapters)
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(n =>
                n.OperationalStatus == OperationalStatus.Up &&
                n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                n.NetworkInterfaceType != NetworkInterfaceType.Tunnel &&
                !IsAlwaysIgnored(n) &&
                (includeVirtualAdapters || !IsVirtual(n)) &&
                GetIpv4Addresses(n).Any())
            .ToList();
    }

    private static List<NetworkInterface> OrderInterfaces(IEnumerable<NetworkInterface> interfaces)
    {
        return interfaces
            .OrderByDescending(HasIpv4Gateway)
            .ThenByDescending(i => i.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
            .ThenByDescending(i => i.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<UnicastIPAddressInformation> GetIpv4Addresses(NetworkInterface networkInterface)
    {
        return networkInterface.GetIPProperties().UnicastAddresses
            .Where(a =>
                a.Address.AddressFamily == AddressFamily.InterNetwork &&
                !IPAddress.IsLoopback(a.Address) &&
                !IsLinkLocalIpv4(a.Address));
    }

    private static bool HasIpv4Gateway(NetworkInterface networkInterface)
    {
        return networkInterface.GetIPProperties().GatewayAddresses.Any(g =>
            g.Address.AddressFamily == AddressFamily.InterNetwork &&
            !g.Address.Equals(IPAddress.Any));
    }

    private static string GetTypeName(NetworkInterfaceType type)
    {
        return type switch
        {
            NetworkInterfaceType.Ethernet => LocalizationManager.GetString(StringKeys.NetworkTypeLan),
            NetworkInterfaceType.Wireless80211 => LocalizationManager.GetString(StringKeys.NetworkTypeWifi),
            _ => type.ToString()
        };
    }

    private static bool IsAlwaysIgnored(NetworkInterface ni)
    {
        var name = ni.Name.ToLowerInvariant();
        var desc = ni.Description.ToLowerInvariant();

        return desc.Contains("loopback") ||
               desc.Contains("vpn") ||
               desc.Contains("tap") ||
               desc.Contains("tunnel") ||
               desc.Contains("bluetooth") ||
               name.Contains("vpn") ||
               name.Contains("meta") ||
               name.Contains("mihomo") ||
               name.Contains("tap");
    }

    private static bool IsVirtual(NetworkInterface ni)
    {
        var name = ni.Name.ToLowerInvariant();
        var desc = ni.Description.ToLowerInvariant();

        return desc.Contains("virtual") ||
               desc.Contains("vmware") ||
               desc.Contains("hyper-v") ||
               name.Contains("virtual") ||
               name.Contains("vmware") ||
               name.Contains("hyper-v");
    }

    private static bool IsLinkLocalIpv4(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 && bytes[0] == 169 && bytes[1] == 254;
    }

    private static string FormatMac(PhysicalAddress addr)
    {
        var bytes = addr.GetAddressBytes();
        return bytes.Length == 0
            ? "00:00:00:00:00:00"
            : string.Join(":", bytes.Select(b => b.ToString("X2")));
    }
}
