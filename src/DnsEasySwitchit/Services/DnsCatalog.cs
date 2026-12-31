using DnsEasySwitchit.Models;

namespace DnsEasySwitchit.Services;

public static class DnsCatalog
{
    public static IReadOnlyList<DnsProvider> Providers { get; } = new List<DnsProvider>
    {
        new()
        {
            Name = "Cloudflare",
            Description = "Rápido y privado",
            IPv4Servers = new[] { "1.1.1.1", "1.0.0.1" },
            IPv6Servers = new[] { "2606:4700:4700::1111", "2606:4700:4700::1001" },
        },
        new()
        {
            Name = "Google",
            Description = "Estable y global",
            IPv4Servers = new[] { "8.8.8.8", "8.8.4.4" },
            IPv6Servers = new[] { "2001:4860:4860::8888", "2001:4860:4860::8844" },
        },
        new()
        {
            Name = "Quad9",
            Description = "Bloquea dominios maliciosos",
            IPv4Servers = new[] { "9.9.9.9", "149.112.112.112" },
            IPv6Servers = new[] { "2620:fe::fe", "2620:fe::9" },
        },
        new()
        {
            Name = "OpenDNS",
            Description = "Filtro de contenido",
            IPv4Servers = new[] { "208.67.222.222", "208.67.220.220" },
            IPv6Servers = new[] { "2620:119:35::35", "2620:119:53::53" },
        },
        new()
        {
            Name = "AdGuard",
            Description = "Bloquea publicidad",
            IPv4Servers = new[] { "94.140.14.14", "94.140.15.15" },
            IPv6Servers = new[] { "2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff" },
        },
        new()
        {
            Name = "DNS.SB",
            Description = "Sin registro de datos",
            IPv4Servers = new[] { "185.222.222.222", "45.11.45.11" },
            IPv6Servers = new[] { "2a09::", "2a11::" },
        },
    };

    public static DnsProvider? Find(string name) =>
        Providers.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
}
