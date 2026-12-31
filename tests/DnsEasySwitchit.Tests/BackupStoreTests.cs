using System.IO;
using DnsEasySwitchit.Models;
using DnsEasySwitchit.Services;
using Xunit;

namespace DnsEasySwitchit.Tests;

public class BackupStoreTests : IDisposable
{
    private readonly string _directory;

    public BackupStoreTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "DnsEasySwitchitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Los archivos temporales se limpian en la siguiente ejecución del sistema.
        }
    }

    private static NetworkAdapterInfo CreateAdapter(string guid = "guid-1", string name = "Ethernet") =>
        new()
        {
            Name = name,
            InterfaceGuid = guid,
            InterfaceIndex = 16,
        };

    private static AdapterDnsState CreateState() =>
        new()
        {
            IPv4 = FamilyDnsState.FromServers(new[] { "1.1.1.1", "1.0.0.1" }),
            IPv6 = FamilyDnsState.Automatic,
        };

    [Fact]
    public void SaveYGet_GuardanYRecuperanLaCopiaPorAdaptador()
    {
        var store = new BackupStore(_directory);
        var adapter = CreateAdapter();

        store.Save(adapter, CreateState());
        var backup = store.Get(adapter.BackupKey);

        Assert.NotNull(backup);
        Assert.Equal("Ethernet", backup!.AdapterName);
        Assert.False(backup.IPv4.IsAutomatic);
        Assert.Equal(new[] { "1.1.1.1", "1.0.0.1" }, backup.IPv4.Servers);
        Assert.True(backup.IPv6.IsAutomatic);
        Assert.True(backup.SavedAtUtc <= DateTime.UtcNow);
    }

    [Fact]
    public void Save_PersisteEnDiscoYSeRecargaEnOtraInstancia()
    {
        var adapter = CreateAdapter(guid: "guid-persist");
        new BackupStore(_directory).Save(adapter, CreateState());

        var reloaded = new BackupStore(_directory);
        var backup = reloaded.Get(adapter.BackupKey);

        Assert.NotNull(backup);
        Assert.Equal(new[] { "1.1.1.1", "1.0.0.1" }, backup!.IPv4.Servers);
    }

    [Fact]
    public void Remove_EliminaLaCopia()
    {
        var store = new BackupStore(_directory);
        var adapter = CreateAdapter();
        store.Save(adapter, CreateState());

        store.Remove(adapter.BackupKey);

        Assert.Null(store.Get(adapter.BackupKey));

        // Y la eliminación también se persiste.
        var reloaded = new BackupStore(_directory);
        Assert.Null(reloaded.Get(adapter.BackupKey));
    }

    [Fact]
    public void Get_ConClaveInexistente_DevuelveNull()
    {
        var store = new BackupStore(_directory);
        Assert.Null(store.Get("otra-clave"));
    }

    [Fact]
    public void Load_ConJsonCorrupto_NoLanzaYEmpiezaVacio()
    {
        File.WriteAllText(Path.Combine(_directory, "backups.json"), "{ esto no es json");

        var store = new BackupStore(_directory);

        Assert.Null(store.Get("cualquiera"));
    }

    [Fact]
    public void Load_ConArchivoDemasiadoGrande_LoIgnora()
    {
        var path = Path.Combine(_directory, "backups.json");
        File.WriteAllBytes(path, new byte[1024 * 1024 + 16]);

        var store = new BackupStore(_directory);

        Assert.Null(store.Get("cualquiera"));
    }

    [Fact]
    public void Load_ConEntradasNulas_LasDescarta()
    {
        File.WriteAllText(
            Path.Combine(_directory, "backups.json"),
            """{ "clave-mala": null, "clave-buena": { "AdapterName": "Eth", "SavedAtUtc": "2026-01-01T00:00:00Z", "IPv4": { "IsAutomatic": true, "Servers": [] }, "IPv6": { "IsAutomatic": true, "Servers": [] } } }""");

        var store = new BackupStore(_directory);

        Assert.Null(store.Get("clave-mala"));
        Assert.NotNull(store.Get("clave-buena"));
    }

    [Fact]
    public void Load_ConFamiliasONulos_LasInicializaSinRomper()
    {
        File.WriteAllText(
            Path.Combine(_directory, "backups.json"),
            """{ "a": { "AdapterName": "Eth", "SavedAtUtc": "2026-01-01T00:00:00Z" } }""");

        var store = new BackupStore(_directory);
        var backup = store.Get("a");

        Assert.NotNull(backup);
        Assert.NotNull(backup!.IPv4);
        Assert.NotNull(backup.IPv6);
        Assert.Empty(backup.IPv4.Servers);
    }
}
