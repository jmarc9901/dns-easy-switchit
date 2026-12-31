namespace DnsEasySwitchit.Models;

public sealed class AdapterBackup
{
    public string AdapterName { get; set; } = string.Empty;
    public DateTime SavedAtUtc { get; set; }
    public FamilyDnsState IPv4 { get; set; } = new();
    public FamilyDnsState IPv6 { get; set; } = new();
}
