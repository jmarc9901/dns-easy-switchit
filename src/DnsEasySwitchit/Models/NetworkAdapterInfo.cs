namespace DnsEasySwitchit.Models;

public sealed class NetworkAdapterInfo
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int InterfaceIndex { get; set; }
    public string InterfaceGuid { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    public List<string> IPv4Dns { get; set; } = new();
    public List<string> IPv6Dns { get; set; } = new();
    public List<string> IPv4Addresses { get; set; } = new();
    public List<string> IPv4Gateways { get; set; } = new();
    public List<string> IPv6Gateways { get; set; } = new();

    public bool IPv4Automatic { get; set; } = true;
    public bool IPv6Automatic { get; set; } = true;

    public string BackupKey => string.IsNullOrWhiteSpace(InterfaceGuid) ? Name : InterfaceGuid;

    public string StatusDisplay => string.Equals(Status, "Up", StringComparison.OrdinalIgnoreCase)
        ? "Activo"
        : Status;

    public string DnsSummary
    {
        get
        {
            if (IPv4Dns.Count == 0)
            {
                return IPv4Automatic
                    ? "IPv4: automático (DHCP)"
                    : "IPv4: sin servidores configurados";
            }

            var servers = string.Join(", ", IPv4Dns);
            if (servers.Length > 36)
            {
                servers = servers[..35] + "…";
            }

            return $"IPv4: {servers}";
        }
    }
}
