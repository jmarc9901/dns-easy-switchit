using DnsEasySwitchit.Models;
using DnsEasySwitchit.Services;
using Xunit;

namespace DnsEasySwitchit.Tests;

public class DnsProbeServiceTests
{
    private static NetworkAdapterInfo Adapter(
        string[]? dnsV4 = null,
        string[]? gatewaysV4 = null,
        string[]? addressesV4 = null,
        string[]? gatewaysV6 = null) =>
        new()
        {
            Name = "Ethernet",
            InterfaceIndex = 16,
            IPv4Dns = (dnsV4 ?? Array.Empty<string>()).ToList(),
            IPv4Gateways = (gatewaysV4 ?? Array.Empty<string>()).ToList(),
            IPv4Addresses = (addressesV4 ?? Array.Empty<string>()).ToList(),
            IPv6Gateways = (gatewaysV6 ?? Array.Empty<string>()).ToList(),
        };

    [Fact]
    public void BuildTargets_SinAdaptadores_SoloIncluyeLosPerfilesPublicos()
    {
        var service = new DnsProbeService();

        var (targets, addressCount) = service.BuildTargets(Array.Empty<NetworkAdapterInfo>(), scanLocalNetwork: false);

        Assert.Equal(DnsCatalog.Providers.Count, targets.Count);
        Assert.All(targets, t => Assert.Equal("Público", t.Kind));

        // Cada perfil tiene 2 IPv4 + 2 IPv6 = 4 endpoints.
        Assert.Equal(DnsCatalog.Providers.Count * 4, addressCount);
    }

    [Fact]
    public void BuildTargets_DeduplicaDireccionesYaConocidasYOmiteLinkLocal()
    {
        var service = new DnsProbeService();
        var adapter = Adapter(
            dnsV4: new[] { "1.1.1.1" },              // Ya está en Cloudflare: no debe duplicarse.
            gatewaysV4: new[] { "192.168.1.1" },     // Es nueva: un objetivo local.
            gatewaysV6: new[] { "fe80::1" });        // Link-local: se omite.

        var (targets, _) = service.BuildTargets(new[] { adapter }, scanLocalNetwork: false);

        var localTargets = targets.Where(t => t.Kind == "Red local").ToList();

        Assert.Single(localTargets);
        Assert.Equal("192.168.1.1", localTargets[0].AddressesDisplay);
        Assert.DoesNotContain(targets, t => t.AddressesDisplay == "1.1.1.1" && t.Kind == "Red local");
        Assert.DoesNotContain(targets, t => t.AddressesDisplay.Contains("fe80::", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void BuildTargets_ConEscaneoLocal_Genera253CandidatosPorSubredExcluyendoElPropio()
    {
        var service = new DnsProbeService();
        var adapter = Adapter(addressesV4: new[] { "10.0.0.5" });

        var (targets, addressCount) = service.BuildTargets(new[] { adapter }, scanLocalNetwork: true);

        var scanTargets = targets.Where(t => t.Name == "Servidor local").ToList();

        // /24: 254 hosts posibles menos la propia IP del adaptador.
        Assert.Equal(253, scanTargets.Count);
        Assert.Equal(DnsCatalog.Providers.Count * 4 + 253, addressCount);
        Assert.DoesNotContain(scanTargets, t => t.AddressesDisplay == "10.0.0.5");
    }

    [Fact]
    public void BuildTargets_LimitaElEscaneoATresSubredes()
    {
        var service = new DnsProbeService();
        var adapters = new[]
        {
            Adapter(addressesV4: new[] { "10.0.0.1" }),
            Adapter(addressesV4: new[] { "10.0.1.1" }),
            Adapter(addressesV4: new[] { "10.0.2.1" }),
            Adapter(addressesV4: new[] { "10.0.3.1" }),
        };

        var (targets, _) = service.BuildTargets(adapters, scanLocalNetwork: true);

        var scanTargets = targets.Where(t => t.Name == "Servidor local").ToList();

        // Solo las 3 primeras /24: 3 * (254 - 1 IP propia).
        Assert.Equal(3 * 253, scanTargets.Count);
        Assert.DoesNotContain(scanTargets, t => t.AddressesDisplay.StartsWith("10.0.3.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProbeAsync_ConDireccionInalcanzable_DevuelveResultadoSinLatenciaYNoLanza()
    {
        var service = new DnsProbeService();
        var targets = new List<DnsProbeTarget>
        {
            new()
            {
                Name = "Red de prueba",
                Kind = "Público",
                Endpoints = new[] { new DnsProbeEndpoint { Address = "192.0.2.1", TimeoutMs = 300 } },
            },
        };

        var results = await service.ProbeAsync(targets);

        var result = Assert.Single(results);
        Assert.False(result.IsAvailable);
        Assert.Null(result.LatencyMs);
        Assert.Equal("Sin respuesta", result.LatencyDisplay);
    }

    [Fact]
    public async Task ProbeAsync_RespetaLaCancelacion()
    {
        var service = new DnsProbeService();
        var targets = new List<DnsProbeTarget>
        {
            new()
            {
                Name = "Red de prueba",
                Kind = "Público",
                Endpoints = new[] { new DnsProbeEndpoint { Address = "192.0.2.1", TimeoutMs = 5000 } },
            },
        };

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ProbeAsync(targets, cts.Token));
    }
}
