using DnsEasySwitchit.Services;
using Xunit;
using Xunit.Abstractions;

namespace DnsEasySwitchit.Tests;

/// <summary>
/// Pruebas de integración de solo lectura: ejecutan los cmdlets reales de
/// PowerShell y leen la configuración del equipo. Nunca modifican el DNS.
/// </summary>
[Trait("Category", "Integration")]
public class NetworkIntegrationTests
{
    private readonly ITestOutputHelper _output;

    public NetworkIntegrationTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public async Task GetAdaptersAsync_DevuelveAdaptadoresValidosOSinAdaptadores()
    {
        var service = new DnsConfigService();

        var adapters = await service.GetAdaptersAsync();

        Assert.NotNull(adapters);
        foreach (var adapter in adapters)
        {
            Assert.False(string.IsNullOrWhiteSpace(adapter.Name));
            Assert.True(adapter.InterfaceIndex > 0);
            Assert.False(string.IsNullOrWhiteSpace(adapter.BackupKey));
            _output.WriteLine($"Adaptador: {adapter.Name} ({adapter.InterfaceIndex}) DNS v4: {string.Join(", ", adapter.IPv4Dns)}");
        }
    }

    [Fact]
    public async Task GetStateAsync_DeUnAdaptadorReal_DevuelveFamilias()
    {
        var service = new DnsConfigService();
        var adapters = await service.GetAdaptersAsync();

        if (adapters.Count == 0)
        {
            _output.WriteLine("No hay adaptadores activos; se omite la comprobación de estado.");
            return;
        }

        var state = await service.GetStateAsync(adapters[0]);

        Assert.NotNull(state);
        Assert.NotNull(state.IPv4);
        Assert.NotNull(state.IPv6);
    }

    [Fact]
    public async Task ProbeAsync_ContraElDnsDelSistema_RespondeODevuelveNullSinLanzar()
    {
        var config = new DnsConfigService();
        var adapters = await config.GetAdaptersAsync();
        var dns = adapters.SelectMany(a => a.IPv4Dns).FirstOrDefault(ip => ip == "1.1.1.1" || ip == "8.8.8.8");

        // Si el equipo no usa esos DNS públicos, se prueba directamente Cloudflare,
        // que es uno de los perfiles que la aplicación muestra en la UI.
        var target = new DnsEasySwitchit.Models.DnsProbeTarget
        {
            Name = "Cloudflare",
            Kind = "Público",
            Endpoints = new[]
            {
                new DnsEasySwitchit.Models.DnsProbeEndpoint { Address = dns ?? "1.1.1.1", TimeoutMs = 2000 },
            },
        };

        var results = await new DnsProbeService().ProbeAsync(new[] { target });

        var result = Assert.Single(results);
        _output.WriteLine($"Latencia medida: {result.LatencyDisplay}");
        Assert.True(result.LatencyMs is null or >= 0);
    }
}
