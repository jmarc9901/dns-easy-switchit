using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using DnsEasySwitchit.Models;

namespace DnsEasySwitchit.Services;

/// <summary>
/// Construye la lista de servidores DNS que se van a probar (públicos, DNS actuales,
/// puertas de enlace y, si se pide, equipos de la red local) y mide su latencia.
/// </summary>
public sealed class DnsProbeService
{
    private const int PublicTimeoutMs = 1800;
    private const int LocalKnownTimeoutMs = 1500;
    private const int LocalScanTimeoutMs = 700;
    private const int MaxConcurrency = 64;
    private const int MaxLocalSubnets = 3;

    public (List<DnsProbeTarget> Targets, int AddressCount) BuildTargets(
        IEnumerable<NetworkAdapterInfo> adapters,
        bool scanLocalNetwork)
    {
        var adapterList = adapters.ToList();
        var targets = new List<DnsProbeTarget>();
        var knownAddresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var provider in DnsCatalog.Providers)
        {
            var allAddresses = provider.IPv4Servers.Concat(provider.IPv6Servers).ToList();
            var endpoints = allAddresses
                .Select(ip => new DnsProbeEndpoint { Address = ip, TimeoutMs = PublicTimeoutMs })
                .ToList();

            targets.Add(new DnsProbeTarget
            {
                Name = provider.Name,
                Kind = "Público",
                IPv4Servers = provider.IPv4Servers,
                IPv6Servers = provider.IPv6Servers,
                AddressesDisplay = string.Join("  ·  ", provider.IPv4Servers),
                AllAddressesDisplay = string.Join(", ", allAddresses),
                Endpoints = endpoints,
            });

            foreach (var address in allAddresses)
            {
                knownAddresses.Add(address);
            }
        }

        var localCandidates = new List<LocalCandidate>();

        void AddLocal(string? address, string label, int timeoutMs)
        {
            if (string.IsNullOrWhiteSpace(address) || !IPAddress.TryParse(address, out var parsed))
            {
                return;
            }

            // Una dirección link-local necesita un identificador de interfaz para usarse como DNS.
            if (parsed.IsIPv6LinkLocal)
            {
                return;
            }

            if (!knownAddresses.Add(address))
            {
                return;
            }

            localCandidates.Add(new LocalCandidate(address, label, timeoutMs));
        }

        foreach (var adapter in adapterList)
        {
            foreach (var address in adapter.IPv4Dns)
            {
                AddLocal(address, "DNS actual", LocalKnownTimeoutMs);
            }

            foreach (var address in adapter.IPv4Gateways)
            {
                AddLocal(address, "Puerta de enlace", LocalKnownTimeoutMs);
            }

            foreach (var address in adapter.IPv6Dns)
            {
                AddLocal(address, "DNS actual (IPv6)", LocalKnownTimeoutMs);
            }

            foreach (var address in adapter.IPv6Gateways)
            {
                AddLocal(address, "Puerta de enlace (IPv6)", LocalKnownTimeoutMs);
            }
        }

        if (scanLocalNetwork)
        {
            var ownAddresses = new HashSet<string>(
                adapterList.SelectMany(a => a.IPv4Addresses),
                StringComparer.OrdinalIgnoreCase);
            var subnets = new List<string>();

            foreach (var adapter in adapterList)
            {
                foreach (var addressText in adapter.IPv4Addresses)
                {
                    if (!IPAddress.TryParse(addressText, out var address) ||
                        address.AddressFamily != AddressFamily.InterNetwork ||
                        !IsPrivateIPv4(address))
                    {
                        continue;
                    }

                    var bytes = address.GetAddressBytes();
                    var prefix = $"{bytes[0]}.{bytes[1]}.{bytes[2]}";
                    if (subnets.Contains(prefix))
                    {
                        continue;
                    }

                    if (subnets.Count >= MaxLocalSubnets)
                    {
                        continue;
                    }

                    subnets.Add(prefix);
                }
            }

            foreach (var prefix in subnets)
            {
                for (var host = 1; host <= 254; host++)
                {
                    var candidate = $"{prefix}.{host}";
                    if (ownAddresses.Contains(candidate))
                    {
                        continue;
                    }

                    AddLocal(candidate, "Servidor local", LocalScanTimeoutMs);
                }
            }
        }

        foreach (var candidate in localCandidates)
        {
            var isIpv6 = candidate.Address.Contains(':', StringComparison.Ordinal);

            targets.Add(new DnsProbeTarget
            {
                Name = candidate.Label,
                Kind = "Red local",
                IPv4Servers = isIpv6 ? Array.Empty<string>() : new[] { candidate.Address },
                IPv6Servers = isIpv6 ? new[] { candidate.Address } : Array.Empty<string>(),
                AddressesDisplay = candidate.Address,
                AllAddressesDisplay = candidate.Address,
                Endpoints = new[]
                {
                    new DnsProbeEndpoint { Address = candidate.Address, TimeoutMs = candidate.TimeoutMs },
                },
            });
        }

        var addressCount = targets.Sum(target => target.Endpoints.Count);
        return (targets, addressCount);
    }

    public async Task<IReadOnlyList<DnsProbeResult>> ProbeAsync(
        IReadOnlyList<DnsProbeTarget> targets,
        CancellationToken cancellationToken = default)
    {
        var jobs = new List<(int TargetIndex, DnsProbeEndpoint Endpoint)>();
        for (var i = 0; i < targets.Count; i++)
        {
            foreach (var endpoint in targets[i].Endpoints)
            {
                jobs.Add((i, endpoint));
            }
        }

        using var gate = new SemaphoreSlim(MaxConcurrency);

        var tasks = jobs.Select(async job =>
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var latency = await ProbeOneAsync(job.Endpoint.Address, job.Endpoint.TimeoutMs, cancellationToken)
                    .ConfigureAwait(false);
                return new ProbeOutcome(job.TargetIndex, latency);
            }
            finally
            {
                gate.Release();
            }
        }).ToList();

        var outcomes = await Task.WhenAll(tasks).ConfigureAwait(false);
        var latenciesByTarget = outcomes
            .GroupBy(outcome => outcome.TargetIndex)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Where(outcome => outcome.LatencyMs.HasValue)
                    .Select(outcome => outcome.LatencyMs!.Value)
                    .ToList());

        var results = new List<DnsProbeResult>(targets.Count);

        for (var i = 0; i < targets.Count; i++)
        {
            var target = targets[i];
            var latencies = latenciesByTarget.TryGetValue(i, out var values) ? values : new List<int>();
            var latency = latencies.Count > 0 ? latencies.Min() : (int?)null;

            // En el escaneo /24 solo se muestran los equipos que contestaron como DNS.
            if (target.Kind == "Red local" && target.Name == "Servidor local" && latency is null)
            {
                continue;
            }

            results.Add(new DnsProbeResult
            {
                Name = target.Name,
                Kind = target.Kind,
                IPv4Servers = target.IPv4Servers,
                IPv6Servers = target.IPv6Servers,
                AddressesDisplay = target.AddressesDisplay,
                AllAddressesDisplay = target.AllAddressesDisplay,
                LatencyMs = latency,
            });
        }

        return results
            .OrderBy(result => result.IsAvailable ? 0 : 1)
            .ThenBy(result => result.LatencyMs ?? int.MaxValue)
            .ThenBy(result => result.Kind == "Público" ? 0 : 1)
            .ThenBy(result => result.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static async Task<int?> ProbeOneAsync(string addressText, int timeoutMs, CancellationToken cancellationToken)
    {
        if (!IPAddress.TryParse(addressText, out var address))
        {
            return null;
        }

        using var socket = new Socket(address.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeoutMs);

        var query = BuildQuery();
        var response = new byte[512];
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await socket.ConnectAsync(new IPEndPoint(address, 53), timeoutCts.Token).ConfigureAwait(false);
            await socket.SendAsync(query.AsMemory(), SocketFlags.None, timeoutCts.Token).ConfigureAwait(false);

            while (true)
            {
                var received = await socket.ReceiveAsync(response.AsMemory(), SocketFlags.None, timeoutCts.Token)
                    .ConfigureAwait(false);

                if (received >= 12 &&
                    response[0] == query[0] &&
                    response[1] == query[1] &&
                    (response[2] & 0x80) != 0)
                {
                    stopwatch.Stop();
                    return (int)Math.Round(stopwatch.Elapsed.TotalMilliseconds);
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception ex) when (ex is SocketException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    private static byte[] BuildQuery()
    {
        var id = (ushort)Random.Shared.Next(0, 65536);
        var query = new List<byte>(32)
        {
            (byte)(id >> 8),
            (byte)(id & 0xFF),
            0x01, 0x00, // Consulta estándar con recursión deseada.
            0x00, 0x01, // 1 pregunta.
            0x00, 0x00,
            0x00, 0x00,
            0x00, 0x00,
        };

        foreach (var label in new[] { "example", "com" })
        {
            query.Add((byte)label.Length);
            query.AddRange(Encoding.ASCII.GetBytes(label));
        }

        query.Add(0x00);
        query.Add(0x00);
        query.Add(0x01); // Tipo A.
        query.Add(0x00);
        query.Add(0x01); // Clase IN.
        return query.ToArray();
    }

    private static bool IsPrivateIPv4(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 ||
               (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
               (bytes[0] == 192 && bytes[1] == 168);
    }

    private sealed record LocalCandidate(string Address, string Label, int TimeoutMs);

    private sealed record ProbeOutcome(int TargetIndex, int? LatencyMs);
}
