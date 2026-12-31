using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using DnsEasySwitchit.Models;

namespace DnsEasySwitchit.Services;

/// <summary>
/// Guarda una copia de la configuración DNS anterior por adaptador en %LOCALAPPDATA%\DnsEasySwitchit\backups.json.
/// </summary>
public sealed class BackupStore
{
    private const long MaxBackupFileBytes = 1024 * 1024;
    private const int MaxBackupEntries = 256;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        MaxDepth = 16,
    };

    private readonly string _filePath;
    private Dictionary<string, AdapterBackup> _backups = new(StringComparer.OrdinalIgnoreCase);

    public BackupStore(string? directory = null)
    {
        var folder = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DnsEasySwitchit");

        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "backups.json");
        Load();
    }

    public string FilePath => _filePath;

    public AdapterBackup? Get(string key) =>
        _backups.TryGetValue(key, out var backup) ? backup : null;

    public void Save(NetworkAdapterInfo adapter, AdapterDnsState state)
    {
        _backups[adapter.BackupKey] = new AdapterBackup
        {
            AdapterName = adapter.Name,
            SavedAtUtc = DateTime.UtcNow,
            IPv4 = state.IPv4.Clone(),
            IPv6 = state.IPv6.Clone(),
        };

        Persist();
    }

    public void Remove(string key)
    {
        if (_backups.Remove(key))
        {
            Persist();
        }
    }

    private void Load()
    {
        try
        {
            var file = new FileInfo(_filePath);
            if (!file.Exists || file.Length > MaxBackupFileBytes)
            {
                return;
            }

            var json = File.ReadAllText(_filePath);
            var stored = JsonSerializer.Deserialize<Dictionary<string, AdapterBackup>>(json, JsonOptions);
            if (stored is null || stored.Count > MaxBackupEntries)
            {
                return;
            }

            _backups = new Dictionary<string, AdapterBackup>(stored, StringComparer.OrdinalIgnoreCase);

            foreach (var key in _backups.Where(pair => pair.Value is null).Select(pair => pair.Key).ToList())
            {
                _backups.Remove(key);
            }

            foreach (var backup in _backups.Values)
            {
                backup.IPv4 ??= new FamilyDnsState();
                backup.IPv6 ??= new FamilyDnsState();
                backup.IPv4.Servers ??= new List<string>();
                backup.IPv6.Servers ??= new List<string>();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _backups = new Dictionary<string, AdapterBackup>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void Persist()
    {
        var json = JsonSerializer.Serialize(_backups, JsonOptions);
        var tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, _filePath, overwrite: true);
    }
}
