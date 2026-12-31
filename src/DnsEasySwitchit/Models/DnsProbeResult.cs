namespace DnsEasySwitchit.Models;

public sealed class DnsProbeResult
{
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = "Público";
    public IReadOnlyList<string> IPv4Servers { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> IPv6Servers { get; init; } = Array.Empty<string>();
    public string AddressesDisplay { get; init; } = string.Empty;
    public string AllAddressesDisplay { get; init; } = string.Empty;
    public int? LatencyMs { get; init; }

    public bool IsAvailable => LatencyMs.HasValue;

    public string LatencyDisplay => LatencyMs.HasValue ? $"{LatencyMs.Value} ms" : "Sin respuesta";
}

public sealed class DnsProbeEndpoint
{
    public string Address { get; init; } = string.Empty;
    public int TimeoutMs { get; init; } = 1800;
}

public sealed class DnsProbeTarget
{
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = "Público";
    public IReadOnlyList<string> IPv4Servers { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> IPv6Servers { get; init; } = Array.Empty<string>();
    public string AddressesDisplay { get; init; } = string.Empty;
    public string AllAddressesDisplay { get; init; } = string.Empty;
    public IReadOnlyList<DnsProbeEndpoint> Endpoints { get; init; } = Array.Empty<DnsProbeEndpoint>();
}
