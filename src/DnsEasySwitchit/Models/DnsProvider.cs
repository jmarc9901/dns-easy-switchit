namespace DnsEasySwitchit.Models;

public sealed class DnsProvider
{
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string> IPv4Servers { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> IPv6Servers { get; init; } = Array.Empty<string>();

    public string IPv4Text => string.Join(", ", IPv4Servers);
    public string IPv6Text => string.Join(", ", IPv6Servers);
}
