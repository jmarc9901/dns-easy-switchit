using System.Net;
using DnsEasySwitchit.Services;
using Xunit;

namespace DnsEasySwitchit.Tests;

public class DnsCatalogTests
{
    [Fact]
    public void Providers_IncluyenLosSeisServidoresPublicosEsperados()
    {
        var names = DnsCatalog.Providers.Select(p => p.Name).ToList();

        Assert.Equal(
            new[] { "Cloudflare", "Google", "Quad9", "OpenDNS", "AdGuard", "DNS.SB" },
            names);
    }

    [Fact]
    public void TodosLosPerfiles_TienenDireccionesIPv4eIPv6Validas()
    {
        foreach (var provider in DnsCatalog.Providers)
        {
            Assert.NotEmpty(provider.IPv4Servers);
            Assert.NotEmpty(provider.IPv6Servers);

            foreach (var address in provider.IPv4Servers)
            {
                Assert.True(IPAddress.TryParse(address, out var ip), $"IPv4 inválida en {provider.Name}: {address}");
                Assert.Equal(System.Net.Sockets.AddressFamily.InterNetwork, ip!.AddressFamily);
            }

            foreach (var address in provider.IPv6Servers)
            {
                Assert.True(IPAddress.TryParse(address, out var ip), $"IPv6 inválida en {provider.Name}: {address}");
                Assert.Equal(System.Net.Sockets.AddressFamily.InterNetworkV6, ip!.AddressFamily);
            }
        }
    }

    [Theory]
    [InlineData("cloudflare", "Cloudflare")]
    [InlineData("GOOGLE", "Google")]
    [InlineData("Dns.Sb", "DNS.SB")]
    public void Find_IgnoraMayusculasYMinusculas(string query, string expectedName)
    {
        var provider = DnsCatalog.Find(query);

        Assert.NotNull(provider);
        Assert.Equal(expectedName, provider!.Name);
    }

    [Fact]
    public void Find_DevuelveNullParaUnPerfilDesconocido()
    {
        Assert.Null(DnsCatalog.Find("NoExiste"));
    }
}
