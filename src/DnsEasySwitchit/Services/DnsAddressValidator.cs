using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace DnsEasySwitchit.Services;

/// <summary>
/// Parsing estricto de direcciones IP para las entradas del usuario y las
/// restauraciones de copia. A diferencia de <see cref="IPAddress.TryParse(string?, out IPAddress?)"/>,
/// no acepta formas IPv4 abreviadas o ambiguas como «1.2.3» ni ceros a la
/// izquierda que netsh/inet_addr podrían interpretar en octal.
/// </summary>
public static class DnsAddressValidator
{
    public static bool TryParseStrict(
        string? text,
        AddressFamily family,
        [NotNullWhen(true)] out IPAddress? address)
    {
        address = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var candidate = text.Trim();

        if (family == AddressFamily.InterNetwork)
        {
            return TryParseIPv4(candidate, out address);
        }

        if (!IPAddress.TryParse(candidate, out var parsed) || parsed.AddressFamily != family)
        {
            return false;
        }

        address = parsed;
        return true;
    }

    private static bool TryParseIPv4(string text, out IPAddress? address)
    {
        address = null;

        var parts = text.Split('.');
        if (parts.Length != 4)
        {
            return false;
        }

        var bytes = new byte[4];

        for (var i = 0; i < 4; i++)
        {
            var part = parts[i];

            if (part.Length is 0 or > 3 || !part.All(char.IsAsciiDigit))
            {
                return false;
            }

            // Un cero a la izquierda (p. ej. 0177) puede interpretarse como octal
            // en las utilidades de red de Windows; se rechaza para evitar ambigüedades.
            if (part.Length > 1 && part[0] == '0')
            {
                return false;
            }

            if (!byte.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            {
                return false;
            }

            bytes[i] = value;
        }

        address = new IPAddress(bytes);
        return true;
    }
}
