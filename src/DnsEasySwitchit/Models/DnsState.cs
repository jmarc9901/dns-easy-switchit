namespace DnsEasySwitchit.Models;

public sealed class FamilyDnsState
{
    public bool IsAutomatic { get; set; } = true;
    public List<string> Servers { get; set; } = new();

    public static FamilyDnsState Automatic => new() { IsAutomatic = true };

    public static FamilyDnsState FromServers(IEnumerable<string> servers) => new()
    {
        IsAutomatic = false,
        Servers = servers.ToList(),
    };

    public FamilyDnsState Clone() => new()
    {
        IsAutomatic = IsAutomatic,
        Servers = new List<string>(Servers),
    };
}

public sealed class AdapterDnsState
{
    public FamilyDnsState IPv4 { get; set; } = new();
    public FamilyDnsState IPv6 { get; set; } = new();
}
