using System.Net.Sockets;
using DnsEasySwitchit.Services;
using Xunit;

namespace DnsEasySwitchit.Tests;

public class DnsAddressValidatorTests
{
    [Theory]
    [InlineData("1.1.1.1")]
    [InlineData("192.168.1.1")]
    [InlineData("10.0.0.254")]
    [InlineData("  8.8.8.8  ")]
    public void IPv4_AceptaDireccionesDecimalPuntoEstrictas(string input)
    {
        Assert.True(DnsAddressValidator.TryParseStrict(input, AddressFamily.InterNetwork, out var address));
        Assert.NotNull(address);
        Assert.Equal(AddressFamily.InterNetwork, address!.AddressFamily);
    }

    [Theory]
    [InlineData("1.2.3")]
    [InlineData("1.2.3.4.5")]
    [InlineData("256.1.1.1")]
    [InlineData("1.2.3.999")]
    [InlineData("01.2.3.4")]
    [InlineData("1.02.3.4")]
    [InlineData("a.b.c.d")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void IPv4_RechazaFormasAbreviadasOAmbiguas(string? input)
    {
        Assert.False(DnsAddressValidator.TryParseStrict(input, AddressFamily.InterNetwork, out _));
    }

    [Theory]
    [InlineData("2606:4700:4700::1111")]
    [InlineData("2001:4860:4860::8888")]
    [InlineData("fe80::1")]
    public void IPv6_AceptaDireccionesValidas(string input)
    {
        Assert.True(DnsAddressValidator.TryParseStrict(input, AddressFamily.InterNetworkV6, out var address));
        Assert.Equal(AddressFamily.InterNetworkV6, address!.AddressFamily);
    }

    [Fact]
    public void IPv6_RechazaUnaIPv4()
    {
        Assert.False(DnsAddressValidator.TryParseStrict("1.1.1.1", AddressFamily.InterNetworkV6, out _));
    }

    [Fact]
    public void IPv4_RechazaUnaIPv6()
    {
        Assert.False(DnsAddressValidator.TryParseStrict("2606:4700:4700::1111", AddressFamily.InterNetwork, out _));
    }
}
