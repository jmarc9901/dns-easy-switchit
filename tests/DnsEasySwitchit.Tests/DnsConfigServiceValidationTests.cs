using System.IO;
using DnsEasySwitchit.Models;
using DnsEasySwitchit.Services;
using Xunit;

namespace DnsEasySwitchit.Tests;

public class DnsConfigServiceValidationTests
{
    private static NetworkAdapterInfo Adapter() =>
        new() { Name = "Ethernet", InterfaceIndex = 16, InterfaceGuid = "guid-1" };

    private static FamilyDnsState V4(params string[] servers) => FamilyDnsState.FromServers(servers);

    // Ruta absoluta que no existe: la validación ocurre antes de comprobar netsh,
    // y si una validación falla, la prueba falla sin llegar a ejecutar PowerShell.
    private static DnsConfigService ServiceWithoutNetsh() =>
        new(Path.Combine(
            Path.GetTempPath(),
            "dns-easy-switchit-tests",
            Guid.NewGuid().ToString("N"),
            "netsh.exe"));

    [Fact]
    public void Constructor_ConRutaRelativa_LanzaArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new DnsConfigService("netsh.exe"));
    }

    [Fact]
    public void Constructor_SinRuta_UsaNetshDelSistema()
    {
        var service = new DnsConfigService();
        Assert.NotNull(service);
    }

    [Fact]
    public async Task ApplyAsync_SinFamilias_LanzaArgumentException()
    {
        var service = ServiceWithoutNetsh();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.ApplyAsync(Adapter(), ipv4: null, ipv6: null));
    }

    [Theory]
    [InlineData("999.1.1.1")]
    [InlineData("1.2.3")]
    [InlineData("1.2.3.4.5")]
    [InlineData("01.2.3.4")]
    [InlineData("1.2.3.256")]
    [InlineData("esto-no-es-una-ip")]
    [InlineData("")]
    [InlineData("127.0.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("224.0.0.1")]
    public async Task ApplyAsync_ConIPv4Invalida_LanzaArgumentException(string badAddress)
    {
        var service = ServiceWithoutNetsh();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.ApplyAsync(Adapter(), V4(badAddress), ipv6: null));
    }

    [Fact]
    public async Task ApplyAsync_ConIPv6EnLaFamiliaIPv4_LanzaArgumentException()
    {
        var service = ServiceWithoutNetsh();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.ApplyAsync(Adapter(), V4("2606:4700:4700::1111"), ipv6: null));
    }

    [Fact]
    public async Task ApplyAsync_ConDireccionesRepetidas_LanzaArgumentException()
    {
        var service = ServiceWithoutNetsh();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.ApplyAsync(Adapter(), V4("1.1.1.1", "1.1.1.1"), ipv6: null));
    }

    [Fact]
    public async Task ApplyAsync_ConMasDe16Servidores_LanzaArgumentException()
    {
        var service = ServiceWithoutNetsh();
        var many = Enumerable.Range(1, 17).Select(i => $"10.0.0.{i}").ToArray();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.ApplyAsync(Adapter(), V4(many), ipv6: null));
    }

    [Fact]
    public async Task ApplyAsync_ConListaVaciaNoAutomatica_LanzaArgumentException()
    {
        var service = ServiceWithoutNetsh();
        var empty = new FamilyDnsState { IsAutomatic = false, Servers = new List<string>() };

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.ApplyAsync(Adapter(), empty, ipv6: null));
    }

    [Fact]
    public async Task ApplyAsync_ConDireccionesValidasPeroSinNetsh_LanzaInvalidOperation()
    {
        var service = ServiceWithoutNetsh();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ApplyAsync(Adapter(), V4("1.1.1.1", "1.0.0.1"), ipv6: null));

        Assert.Contains("netsh", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ApplyAsync_AutomaticoSinNetsh_LanzaInvalidOperation()
    {
        var service = ServiceWithoutNetsh();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ApplyAsync(Adapter(), FamilyDnsState.Automatic, FamilyDnsState.Automatic));
    }
}
