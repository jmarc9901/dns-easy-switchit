using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using DnsEasySwitchit.Models;

namespace DnsEasySwitchit.Services;

public sealed class DnsConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private const int MaxServersPerFamily = 16;

    private readonly string _netshExecutable;

    public DnsConfigService(string? netshExecutable = null)
    {
        _netshExecutable = string.IsNullOrWhiteSpace(netshExecutable)
            ? Path.Combine(Environment.SystemDirectory, "netsh.exe")
            : netshExecutable;

        if (!Path.IsPathFullyQualified(_netshExecutable))
        {
            throw new ArgumentException("El ejecutable de netsh debe usar una ruta absoluta.", nameof(netshExecutable));
        }
    }

    private const string ScriptHeader = """
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
function Get-DnsMode([string]$guid, [int]$family) {
    $path = if ($family -eq 4) {
        'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\' + $guid
    } else {
        'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces\' + $guid
    }
    $value = (Get-ItemProperty -Path $path -Name NameServer -ErrorAction SilentlyContinue).NameServer
    if ([string]::IsNullOrWhiteSpace($value)) { return $true }
    return $false
}
""";

    public async Task<IReadOnlyList<NetworkAdapterInfo>> GetAdaptersAsync(CancellationToken cancellationToken = default)
    {
        var script = ScriptHeader + "\n" + """
$items = @(
    Get-NetAdapter -ErrorAction Stop |
        Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback' } |
        Sort-Object -Property ifIndex |
        ForEach-Object {
            $idx = [int]$_.ifIndex
            $guid = [string]$_.InterfaceGuid
            $v4 = @((Get-DnsClientServerAddress -InterfaceIndex $idx -AddressFamily IPv4 -ErrorAction SilentlyContinue).ServerAddresses | Where-Object { $_ })
            $v6 = @((Get-DnsClientServerAddress -InterfaceIndex $idx -AddressFamily IPv6 -ErrorAction SilentlyContinue).ServerAddresses | Where-Object { $_ })
            $cfg = Get-NetIPConfiguration -InterfaceIndex $idx -ErrorAction SilentlyContinue
            $v4addr = @($cfg.IPv4Address | Where-Object { $_ } | ForEach-Object { $_.IPAddress })
            $v4gw = @($cfg.IPv4DefaultGateway | Where-Object { $_ } | ForEach-Object { $_.NextHop })
            $v6gw = @($cfg.IPv6DefaultGateway | Where-Object { $_ } | ForEach-Object { $_.NextHop })
            [pscustomobject]@{
                Name = [string]$_.Name
                Description = [string]$_.InterfaceDescription
                InterfaceIndex = $idx
                InterfaceGuid = $guid
                Status = [string]$_.Status
                IPv4Dns = ($v4 -join ';')
                IPv6Dns = ($v6 -join ';')
                IPv4Addresses = ($v4addr -join ';')
                IPv4Gateways = ($v4gw -join ';')
                IPv6Gateways = ($v6gw -join ';')
                IPv4Automatic = [bool](Get-DnsMode $guid 4)
                IPv6Automatic = [bool](Get-DnsMode $guid 6)
            }
        }
)
ConvertTo-Json -InputObject $items -Depth 4 -Compress
""";

        var json = await PowerShellRunner.RunAsync(script, cancellationToken).ConfigureAwait(false);
        var dtos = DeserializeList<AdapterDto>(json);

        return dtos.Select(dto =>
        {
            var v4 = SplitServers(dto.IPv4Dns);
            var v6 = SplitServers(dto.IPv6Dns);

            return new NetworkAdapterInfo
            {
                Name = dto.Name ?? string.Empty,
                Description = dto.Description ?? string.Empty,
                InterfaceIndex = dto.InterfaceIndex,
                InterfaceGuid = dto.InterfaceGuid ?? string.Empty,
                Status = dto.Status ?? "Up",
                IPv4Dns = v4,
                IPv6Dns = v6,
                IPv4Addresses = SplitServers(dto.IPv4Addresses),
                IPv4Gateways = SplitServers(dto.IPv4Gateways),
                IPv6Gateways = SplitServers(dto.IPv6Gateways),
                IPv4Automatic = (dto.IPv4Automatic ?? true) || v4.Count == 0,
                IPv6Automatic = (dto.IPv6Automatic ?? true) || v6.Count == 0,
            };
        }).ToList();
    }

    public async Task<AdapterDnsState> GetStateAsync(NetworkAdapterInfo adapter, CancellationToken cancellationToken = default)
    {
        var script = ScriptHeader + "\n" + $$"""
$idx = {{adapter.InterfaceIndex.ToString(CultureInfo.InvariantCulture)}}
$adapter = Get-NetAdapter -InterfaceIndex $idx -ErrorAction Stop
$guid = [string]$adapter.InterfaceGuid
$v4 = @((Get-DnsClientServerAddress -InterfaceIndex $idx -AddressFamily IPv4 -ErrorAction Stop).ServerAddresses | Where-Object { $_ })
$v6 = @((Get-DnsClientServerAddress -InterfaceIndex $idx -AddressFamily IPv6 -ErrorAction Stop).ServerAddresses | Where-Object { $_ })
[pscustomobject]@{
    IPv4Automatic = [bool](Get-DnsMode $guid 4)
    IPv6Automatic = [bool](Get-DnsMode $guid 6)
    IPv4Dns = ($v4 -join ';')
    IPv6Dns = ($v6 -join ';')
} | ConvertTo-Json -Compress
""";

        var json = (await PowerShellRunner.RunAsync(script, cancellationToken).ConfigureAwait(false))
            .Trim()
            .TrimStart('\uFEFF');

        var dto = JsonSerializer.Deserialize<StateDto>(json, JsonOptions)
            ?? throw new InvalidOperationException("No se pudo leer la configuración DNS actual.");

        var v4 = SplitServers(dto.IPv4Dns);
        var v6 = SplitServers(dto.IPv6Dns);

        return new AdapterDnsState
        {
            IPv4 = new FamilyDnsState
            {
                IsAutomatic = (dto.IPv4Automatic ?? true) || v4.Count == 0,
                Servers = v4,
            },
            IPv6 = new FamilyDnsState
            {
                IsAutomatic = (dto.IPv6Automatic ?? true) || v6.Count == 0,
                Servers = v6,
            },
        };
    }

    /// <summary>
    /// Aplica la configuración DNS. Un valor null en una familia deja esa familia sin cambios.
    /// </summary>
    public async Task ApplyAsync(
        NetworkAdapterInfo adapter,
        FamilyDnsState? ipv4,
        FamilyDnsState? ipv6,
        CancellationToken cancellationToken = default)
    {
        if (ipv4 is null && ipv6 is null)
        {
            throw new ArgumentException("Debe indicar al menos una familia DNS.", nameof(ipv4));
        }

        // Valida las direcciones antes de llegar a PowerShell. Esto protege también las
        // restauraciones de copias dañadas o manipuladas.
        ipv4 = NormalizeFamily(ipv4, AddressFamily.InterNetwork, "IPv4");
        ipv6 = NormalizeFamily(ipv6, AddressFamily.InterNetworkV6, "IPv6");

        if (!File.Exists(_netshExecutable))
        {
            throw new InvalidOperationException("No se encontró netsh.exe en la carpeta del sistema.");
        }

        var setFamilyFunction = """
function Set-DnsFamily([string]$family, [bool]$automatic, [string[]]$servers) {
    if ($automatic) {
        $out = & $netsh interface $family set dnsservers "name=$name" source=dhcp 2>&1
        if ($LASTEXITCODE -ne 0) { throw "No se pudo configurar $family en modo automático: $($out -join ' ')" }
        return
    }
    if ($servers.Count -eq 0) { throw "La lista de servidores DNS de $family está vacía." }
    $out = & $netsh interface $family set dnsservers "name=$name" source=static "address=$($servers[0])" register=primary validate=no 2>&1
    if ($LASTEXITCODE -ne 0) { throw "No se pudo configurar $family : $($out -join ' ')" }
    for ($i = 1; $i -lt $servers.Count; $i++) {
        $out = & $netsh interface $family add dnsservers "name=$name" "address=$($servers[$i])" "index=$($i + 1)" validate=no 2>&1
        if ($LASTEXITCODE -ne 0) { throw "No se pudo añadir el servidor DNS de $family : $($out -join ' ')" }
    }
}
""";

        var lines = new List<string>
        {
            $"$netsh = {SingleQuote(_netshExecutable)}",
            $"$idx = {adapter.InterfaceIndex.ToString(CultureInfo.InvariantCulture)}",
            "$adapter = Get-NetAdapter -InterfaceIndex $idx -ErrorAction Stop",
            "$name = [string]$adapter.Name",
            setFamilyFunction,
        };

        if (ipv4 is not null)
        {
            lines.Add(BuildFamilyCall("ipv4", ipv4));
        }

        if (ipv6 is not null)
        {
            lines.Add(BuildFamilyCall("ipv6", ipv6));
        }

        var script = ScriptHeader + "\n" + string.Join('\n', lines) + "\n";
        await PowerShellRunner.RunAsync(script, cancellationToken).ConfigureAwait(false);
    }

    private static FamilyDnsState? NormalizeFamily(FamilyDnsState? state, AddressFamily family, string label)
    {
        if (state is null)
        {
            return null;
        }

        if (state.IsAutomatic)
        {
            return FamilyDnsState.Automatic;
        }

        var servers = state.Servers ?? new List<string>();
        if (servers.Count == 0)
        {
            throw new ArgumentException($"La lista de servidores DNS {label} está vacía.");
        }

        if (servers.Count > MaxServersPerFamily)
        {
            throw new ArgumentException($"La lista de servidores DNS {label} supera el máximo de {MaxServersPerFamily} direcciones.");
        }

        var normalized = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var server in servers)
        {
            if (!DnsAddressValidator.TryParseStrict(server, family, out var address) ||
                !IsAcceptableServerAddress(address))
            {
                throw new ArgumentException($"La lista de servidores DNS {label} contiene una dirección no válida.");
            }

            var addressText = address.ToString();
            if (!seen.Add(addressText))
            {
                throw new ArgumentException($"La lista de servidores DNS {label} contiene una dirección repetida.");
            }

            normalized.Add(addressText);
        }

        return FamilyDnsState.FromServers(normalized);
    }

    private static bool IsAcceptableServerAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address) ||
            address.Equals(IPAddress.Any) ||
            address.Equals(IPAddress.IPv6Any) ||
            address.Equals(IPAddress.Broadcast) ||
            address.IsIPv4MappedToIPv6)
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var firstByte = address.GetAddressBytes()[0];
            return firstByte != 0 && firstByte < 224;
        }

        return !address.IsIPv6Multicast;
    }

    private static string BuildFamilyCall(string family, FamilyDnsState state)
    {
        var servers = string.Join(",", state.Servers.Select(SingleQuote));
        var automatic = state.IsAutomatic ? "$true" : "$false";
        return $"Set-DnsFamily '{family}' {automatic} @({servers})";
    }

    private static string SingleQuote(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    private static List<T> DeserializeList<T>(string json)
    {
        json = json.Trim().TrimStart('\uFEFF');
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<T>();
        }

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (root.ValueKind == JsonValueKind.Array)
        {
            return root.Deserialize<List<T>>(JsonOptions) ?? new List<T>();
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            var one = root.Deserialize<T>(JsonOptions);
            return one is null ? new List<T>() : new List<T> { one };
        }

        return new List<T>();
    }

    private static List<string> SplitServers(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new List<string>();
        }

        return value
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private sealed class AdapterDto
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public int InterfaceIndex { get; set; }
        public string? InterfaceGuid { get; set; }
        public string? Status { get; set; }
        public string? IPv4Dns { get; set; }
        public string? IPv6Dns { get; set; }
        public string? IPv4Addresses { get; set; }
        public string? IPv4Gateways { get; set; }
        public string? IPv6Gateways { get; set; }
        public bool? IPv4Automatic { get; set; }
        public bool? IPv6Automatic { get; set; }
    }

    private sealed class StateDto
    {
        public bool? IPv4Automatic { get; set; }
        public bool? IPv6Automatic { get; set; }
        public string? IPv4Dns { get; set; }
        public string? IPv6Dns { get; set; }
    }
}
