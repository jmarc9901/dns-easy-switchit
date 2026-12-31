using System.Collections.ObjectModel;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using DnsEasySwitchit.Models;
using DnsEasySwitchit.Services;

namespace DnsEasySwitchit;

public partial class MainWindow : Window
{
    private readonly DnsConfigService _configService = new();
    private readonly DnsProbeService _probeService = new();
    private readonly BackupStore _backupStore;
    private readonly ObservableCollection<NetworkAdapterInfo> _adapters = new();
    private readonly ObservableCollection<DnsProbeResult> _searchResults = new();
    private readonly RadioButton[] _presetButtons;

    private NetworkAdapterInfo? _selectedAdapter;
    private DnsProvider? _selectedPreset;
    private bool _syncingSelection;
    private bool _updatingFields;
    private bool _isBusy;
    private bool _isAdmin;

    public MainWindow()
    {
        InitializeComponent();

        _backupStore = new BackupStore();
        _presetButtons = new[]
        {
            PresetCloudflare, PresetGoogle, PresetQuad9, PresetOpenDns, PresetAdGuard, PresetDnsSb,
        };

        AdaptersList.ItemsSource = _adapters;
        SearchTargetCombo.ItemsSource = _adapters;
        SearchGrid.ItemsSource = _searchResults;

        UpdateView();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _isAdmin = IsAdministrator();
        UpdateAdminBadge();
        UpdateView();

        if (!_isAdmin)
        {
            ShowInfo(
                "Esta aplicación necesita permisos de administrador para cambiar el DNS. Ciérrala y ábrela como administrador.",
                InfoKind.Error);
        }

        await ReloadAdaptersAsync(preferredKey: null);
    }

    // ---------------------------------------------------------------------
    // Navegación y avisos
    // ---------------------------------------------------------------------

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (ConfigView is null || SearchView is null)
        {
            return;
        }

        UpdateView();
    }

    private void UpdateView()
    {
        if (ConfigView is null || SearchView is null)
        {
            return;
        }

        var showConfig = NavConfig.IsChecked == true;
        ConfigView.Visibility = showConfig ? Visibility.Visible : Visibility.Collapsed;
        SearchView.Visibility = showConfig ? Visibility.Collapsed : Visibility.Visible;
    }

    private enum InfoKind
    {
        Success,
        Info,
        Error,
    }

    private void ShowInfo(string message, InfoKind kind)
    {
        var (backgroundKey, foregroundKey, glyph) = kind switch
        {
            InfoKind.Success => ("SuccessSoftBrush", "SuccessBrush", "\uE73E"),
            InfoKind.Error => ("DangerSoftBrush", "DangerBrush", "\uE783"),
            _ => ("AccentSoftBrush", "AccentBrush", "\uE946"),
        };

        InfoText.Text = message;
        InfoIcon.Text = glyph;
        InfoBar.SetResourceReference(Border.BackgroundProperty, backgroundKey);
        InfoIcon.SetResourceReference(TextBlock.ForegroundProperty, foregroundKey);
        InfoText.SetResourceReference(TextBlock.ForegroundProperty, foregroundKey);
        InfoCloseButton.SetResourceReference(Control.ForegroundProperty, foregroundKey);
        InfoBar.Visibility = Visibility.Visible;
    }

    private void InfoCloseButton_Click(object sender, RoutedEventArgs e)
    {
        InfoBar.Visibility = Visibility.Collapsed;
    }

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private void UpdateAdminBadge()
    {
        if (_isAdmin)
        {
            AdminBadgeText.Text = "Administrador";
            AdminBadge.SetResourceReference(Border.BackgroundProperty, "SuccessSoftBrush");
            AdminBadgeText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
        }
        else
        {
            AdminBadgeText.Text = "Sin permisos de administrador";
            AdminBadge.SetResourceReference(Border.BackgroundProperty, "WarningSoftBrush");
            AdminBadgeText.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
        }
    }

    // ---------------------------------------------------------------------
    // Adaptadores y estado actual
    // ---------------------------------------------------------------------

    private async Task<bool> ReloadAdaptersAsync(string? preferredKey)
    {
        var key = preferredKey ?? _selectedAdapter?.BackupKey;

        try
        {
            var adapters = await _configService.GetAdaptersAsync();

            _syncingSelection = true;
            _adapters.Clear();
            foreach (var adapter in adapters)
            {
                _adapters.Add(adapter);
            }

            _syncingSelection = false;

            var selected = _adapters.FirstOrDefault(a =>
                              string.Equals(a.BackupKey, key, StringComparison.OrdinalIgnoreCase))
                          ?? _adapters.FirstOrDefault();

            SetSelectedAdapter(selected);

            AdaptersEmptyText.Text = "No se encontraron adaptadores de red activos.";
            AdaptersEmptyText.Visibility = _adapters.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            AdaptersList.Visibility = _adapters.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            return true;
        }
        catch (Exception ex)
        {
            _syncingSelection = false;
            AppLog.Error("No se pudieron leer los adaptadores de red.", ex);
            AdaptersEmptyText.Text = "No se pudieron leer los adaptadores de red.";
            AdaptersEmptyText.Visibility = Visibility.Visible;
            AdaptersList.Visibility = Visibility.Collapsed;
            SetSelectedAdapter(null);
            ShowInfo("No se pudieron leer los adaptadores de red: " + ex.Message, InfoKind.Error);
            return false;
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        SetBusy(true);
        try
        {
            await ReloadAdaptersAsync(_selectedAdapter?.BackupKey);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void AdaptersList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection)
        {
            return;
        }

        SetSelectedAdapter(AdaptersList.SelectedItem as NetworkAdapterInfo);
    }

    private void SearchTargetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection)
        {
            return;
        }

        SetSelectedAdapter(SearchTargetCombo.SelectedItem as NetworkAdapterInfo);
    }

    private void SetSelectedAdapter(NetworkAdapterInfo? adapter)
    {
        _selectedAdapter = adapter;
        _syncingSelection = true;
        AdaptersList.SelectedItem = adapter;
        SearchTargetCombo.SelectedItem = adapter;
        _syncingSelection = false;
        UpdateCurrentConfigUi();
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        UpdateCurrentConfigUi();
    }

    private void UpdateCurrentConfigUi()
    {
        if (CurrentAdapterText is null)
        {
            return;
        }

        var adapter = _selectedAdapter;
        var hasAdapter = adapter is not null;

        if (adapter is null)
        {
            CurrentAdapterText.Text = "Selecciona un adaptador de red";
            CurrentAdapterText.ToolTip = null;
            IPv4DnsList.ItemsSource = null;
            IPv6DnsList.ItemsSource = null;
            IPv4EmptyText.Text = "Sin adaptador seleccionado";
            IPv6EmptyText.Text = "Sin adaptador seleccionado";
            IPv4EmptyText.Visibility = Visibility.Visible;
            IPv6EmptyText.Visibility = Visibility.Visible;
            SetModeBadge(IPv4ModeBadge, IPv4ModeText, automatic: true, hasContext: false);
            SetModeBadge(IPv6ModeBadge, IPv6ModeText, automatic: true, hasContext: false);
        }
        else
        {
            CurrentAdapterText.Text = $"{adapter.Name}  ·  {adapter.Description}";
            CurrentAdapterText.ToolTip = $"{adapter.Name} · {adapter.Description} · Interfaz {adapter.InterfaceIndex}";
            UpdateFamilyUi(adapter.IPv4Dns, adapter.IPv4Automatic, IPv4DnsList, IPv4EmptyText, IPv4ModeBadge, IPv4ModeText);
            UpdateFamilyUi(adapter.IPv6Dns, adapter.IPv6Automatic, IPv6DnsList, IPv6EmptyText, IPv6ModeBadge, IPv6ModeText);
        }

        var backup = adapter is null ? null : _backupStore.Get(adapter.BackupKey);

        RestoreBackupButton.IsEnabled = !_isBusy && _isAdmin && backup is not null;
        BackupHintText.Text = backup is not null
            ? DescribeBackup(backup)
            : hasAdapter
                ? "No hay una copia guardada para este adaptador."
                : "Selecciona un adaptador.";

        AutomaticButton.IsEnabled = !_isBusy && _isAdmin && hasAdapter;
        PresetsPanel.IsEnabled = !_isBusy && hasAdapter;
        RefreshButton.IsEnabled = !_isBusy;
        AdaptersList.IsEnabled = !_isBusy;
        SearchTargetCombo.IsEnabled = !_isBusy && hasAdapter;
        SearchGrid.IsEnabled = !_isBusy;
        SearchButton.IsEnabled = !_isBusy && _adapters.Count > 0;
        SearchScanCheck.IsEnabled = !_isBusy;

        ValidateCustomDns();
    }

    private static void UpdateFamilyUi(
        List<string> servers,
        bool automatic,
        ItemsControl list,
        TextBlock emptyText,
        Border badge,
        TextBlock modeText)
    {
        list.ItemsSource = null;
        list.ItemsSource = servers;

        var hasServers = servers.Count > 0;
        emptyText.Visibility = hasServers ? Visibility.Collapsed : Visibility.Visible;
        emptyText.Text = automatic ? "Asignado automáticamente por la red" : "Sin servidores configurados";

        SetModeBadge(badge, modeText, automatic, hasContext: true);
    }

    private static void SetModeBadge(Border badge, TextBlock text, bool automatic, bool hasContext)
    {
        if (!hasContext)
        {
            badge.SetResourceReference(Border.BackgroundProperty, "SubtleBrush");
            text.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            text.Text = "—";
            return;
        }

        if (automatic)
        {
            badge.SetResourceReference(Border.BackgroundProperty, "SuccessSoftBrush");
            text.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
            text.Text = "Automático (DHCP)";
        }
        else
        {
            badge.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
            text.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            text.Text = "Manual";
        }
    }

    private static string DescribeBackup(AdapterBackup backup)
    {
        var local = backup.SavedAtUtc.ToLocalTime();
        var v4 = backup.IPv4.IsAutomatic ? "IPv4 automático" : "IPv4 manual";
        var v6 = backup.IPv6.IsAutomatic ? "IPv6 automático" : "IPv6 manual";
        return $"Guardada el {local:dd/MM/yyyy} a las {local:HH:mm} · {v4}, {v6}.";
    }

    // ---------------------------------------------------------------------
    // Perfiles y DNS personalizado
    // ---------------------------------------------------------------------

    private void Preset_Checked(object sender, RoutedEventArgs e)
    {
        if (Ipv4Box is null || Ipv6Box is null)
        {
            return;
        }

        if (sender is not FrameworkElement element || element.Tag is not string name)
        {
            return;
        }

        var preset = DnsCatalog.Find(name);
        if (preset is null)
        {
            return;
        }

        _selectedPreset = preset;
        _updatingFields = true;
        Ipv4Box.Text = preset.IPv4Text;
        Ipv6Box.Text = preset.IPv6Text;
        _updatingFields = false;
        ValidateCustomDns();
    }

    private void CustomDns_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updatingFields || _presetButtons is null)
        {
            return;
        }

        if (_selectedPreset is not null)
        {
            _selectedPreset = null;
            foreach (var button in _presetButtons)
            {
                button.IsChecked = false;
            }
        }

        ValidateCustomDns();
    }

    private void ValidateCustomDns()
    {
        if (ValidationText is null || ApplyDnsButton is null || Ipv4Box is null || Ipv6Box is null)
        {
            return;
        }

        var valid = TryParseCustomDns(out _, out _, out var error);

        // En el estado inicial los campos están vacíos: no se muestra un error de
        // «obligatorio» hasta que la persona empieza a escribir o elige un perfil.
        var pristine = string.IsNullOrWhiteSpace(Ipv4Box.Text) &&
                       string.IsNullOrWhiteSpace(Ipv6Box.Text);

        if (valid || pristine)
        {
            ValidationText.Text = string.Empty;
            ValidationText.Visibility = Visibility.Collapsed;
        }
        else
        {
            ValidationText.Text = error;
            ValidationText.Visibility = _selectedAdapter is null ? Visibility.Collapsed : Visibility.Visible;
        }

        ApplyDnsButton.IsEnabled = valid && _selectedAdapter is not null && !_isBusy && _isAdmin;
    }

    private bool TryParseCustomDns(out List<string> ipv4, out List<string> ipv6, out string error)
    {
        ipv4 = new List<string>();
        ipv6 = new List<string>();
        error = string.Empty;

        var ipv4Tokens = SplitAddressTokens(Ipv4Box.Text);
        var ipv6Tokens = SplitAddressTokens(Ipv6Box.Text);

        if (ipv4Tokens.Count == 0)
        {
            error = "Escribe al menos un servidor DNS IPv4.";
            return false;
        }

        if (ipv4Tokens.Count > 2)
        {
            error = "Escribe como máximo 2 servidores DNS IPv4.";
            return false;
        }

        if (ipv6Tokens.Count > 2)
        {
            error = "Escribe como máximo 2 servidores DNS IPv6.";
            return false;
        }

        if (!TryParseFamily(ipv4Tokens, AddressFamily.InterNetwork, "IPv4", ipv4, out error))
        {
            return false;
        }

        if (ipv6Tokens.Count > 0 && !TryParseFamily(ipv6Tokens, AddressFamily.InterNetworkV6, "IPv6", ipv6, out error))
        {
            return false;
        }

        return true;
    }

    private static bool TryParseFamily(
        List<string> tokens,
        AddressFamily family,
        string familyLabel,
        List<string> servers,
        out string error)
    {
        error = string.Empty;

        foreach (var token in tokens)
        {
            if (!DnsAddressValidator.TryParseStrict(token, family, out var address) ||
                !IsUsableDnsAddress(address))
            {
                error = $"La dirección {familyLabel} «{token}» no es válida.";
                return false;
            }

            if (servers.Any(existing => IPAddress.Parse(existing).Equals(address)))
            {
                error = $"La dirección {familyLabel} «{token}» está repetida.";
                return false;
            }

            servers.Add(address.ToString());
        }

        return true;
    }

    private static List<string> SplitAddressTokens(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new List<string>();
        }

        return Regex.Split(text.Trim(), @"[\s,;]+")
            .Where(token => token.Length > 0)
            .ToList();
    }

    private static bool IsUsableDnsAddress(IPAddress address)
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
            var bytes = address.GetAddressBytes();
            return bytes[0] != 0 && bytes[0] < 224;
        }

        return !address.IsIPv6Multicast && !address.IsIPv6LinkLocal && !address.IsIPv6SiteLocal;
    }

    private async void ApplyDnsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _selectedAdapter is null || !_isAdmin)
        {
            return;
        }

        if (!TryParseCustomDns(out var ipv4, out var ipv6, out _))
        {
            ValidateCustomDns();
            return;
        }

        var adapter = _selectedAdapter;
        var v4 = FamilyDnsState.FromServers(ipv4);
        var v6 = ipv6.Count > 0 ? FamilyDnsState.FromServers(ipv6) : null;
        var preset = _selectedPreset;

        var message = preset is not null
            ? $"DNS de {preset.Name} aplicado a {adapter.Name} ({FamiliesLabel(v4, v6)})."
            : $"DNS personalizado aplicado a {adapter.Name} ({FamiliesLabel(v4, v6)}).";

        await ApplyConfigurationAsync(adapter, v4, v6, message);
    }

    private async void AutomaticButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _selectedAdapter is null || !_isAdmin)
        {
            return;
        }

        var adapter = _selectedAdapter;
        await ApplyConfigurationAsync(
            adapter,
            FamilyDnsState.Automatic,
            FamilyDnsState.Automatic,
            $"DNS automático (DHCP) aplicado a {adapter.Name}.");
    }

    private async void RestoreBackupButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _selectedAdapter is null || !_isAdmin)
        {
            return;
        }

        var adapter = _selectedAdapter;
        var backup = _backupStore.Get(adapter.BackupKey);

        if (backup is null)
        {
            ShowInfo("No hay una copia guardada para este adaptador.", InfoKind.Info);
            UpdateCurrentConfigUi();
            return;
        }

        await ApplyConfigurationAsync(
            adapter,
            backup.IPv4.Clone(),
            backup.IPv6.Clone(),
            $"Configuración anterior restaurada en {adapter.Name}.",
            consumeBackup: true);
    }

    // ---------------------------------------------------------------------
    // Aplicar cambios y restaurar
    // ---------------------------------------------------------------------

    /// <summary>
    /// Guarda la configuración actual como copia, aplica el cambio y revierte si algo falla.
    /// Si consumeBackup es true, elimina la copia al terminar (se usó para restaurar).
    /// </summary>
    private async Task<bool> ApplyConfigurationAsync(
        NetworkAdapterInfo adapter,
        FamilyDnsState? ipv4,
        FamilyDnsState? ipv6,
        string successMessage,
        bool consumeBackup = false)
    {
        if (_isBusy)
        {
            return false;
        }

        SetBusy(true);
        AdapterDnsState? previous = null;
        var applyStarted = false;

        try
        {
            previous = await _configService.GetStateAsync(adapter);
            applyStarted = true;

            await _configService.ApplyAsync(adapter, ipv4, ipv6);

            if (consumeBackup)
            {
                _backupStore.Remove(adapter.BackupKey);
            }
            else
            {
                _backupStore.Save(adapter, previous);
            }

            var refreshed = await ReloadAdaptersAsync(adapter.BackupKey);
            if (refreshed)
            {
                ShowInfo(successMessage, InfoKind.Success);
            }

            AppLog.Info($"Cambio de DNS completado en {adapter.Name} (índice {adapter.InterfaceIndex}); restauración de copia: {consumeBackup}.");
            return true;
        }
        catch (Exception ex)
        {
            var message = ex.Message;
            AppLog.Error($"Fallo al aplicar la configuración DNS en {adapter.Name} (índice {adapter.InterfaceIndex}).", ex);

            if (applyStarted && previous is not null)
            {
                try
                {
                    await _configService.ApplyAsync(adapter, previous.IPv4.Clone(), previous.IPv6.Clone());
                    message += " Se restauró la configuración que había antes del intento.";
                }
                catch (Exception rollbackException)
                {
                    message += " No se pudo restaurar automáticamente la configuración anterior: " +
                               rollbackException.Message;
                }
            }

            await ReloadAdaptersAsync(adapter.BackupKey);
            ShowInfo("No se pudo completar el cambio: " + message, InfoKind.Error);
            return false;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private static string FamiliesLabel(FamilyDnsState? ipv4, FamilyDnsState? ipv6) => (ipv4, ipv6) switch
    {
        (not null, not null) => "IPv4 e IPv6",
        (not null, null) => "IPv4",
        _ => "IPv6",
    };

    // ---------------------------------------------------------------------
    // Búsqueda de servidores DNS
    // ---------------------------------------------------------------------

    private async void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        SetBusy(true);
        SearchButtonText.Text = "Probando…";
        SearchProgressPanel.Visibility = Visibility.Visible;
        SearchProgressBar.IsIndeterminate = true;
        SearchProgressText.Text = "Preparando la lista de servidores…";
        SearchGrid.Visibility = Visibility.Collapsed;
        SearchEmptyState.Visibility = Visibility.Collapsed;
        ResultCountBadge.Visibility = Visibility.Collapsed;
        _searchResults.Clear();

        try
        {
            var scanLocal = SearchScanCheck.IsChecked == true;
            var (targets, addressCount) = _probeService.BuildTargets(_adapters, scanLocal);

            SearchProgressText.Text = $"Probando {targets.Count} servidores ({addressCount} direcciones)…";

            var results = await _probeService.ProbeAsync(targets);

            _searchResults.Clear();
            foreach (var result in results)
            {
                _searchResults.Add(result);
            }

            var available = results.Count(result => result.IsAvailable);
            ResultCountText.Text = available == results.Count
                ? $"{results.Count} servidores"
                : $"{available} de {results.Count} disponibles";
            ResultCountBadge.Visibility = results.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            SearchGrid.Visibility = results.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            SearchEmptyState.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            if (results.Count == 0)
            {
                SearchEmptyTitle.Text = "No se encontró ningún servidor DNS";
                SearchEmptySubtitle.Text = "Revisa la conexión de red e inténtalo de nuevo.";
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Fallo durante la búsqueda de servidores DNS.", ex);
            _searchResults.Clear();
            SearchEmptyState.Visibility = Visibility.Visible;
            SearchEmptyTitle.Text = "No se pudo completar la búsqueda";
            SearchEmptySubtitle.Text = "Revisa la conexión de red e inténtalo de nuevo.";
            ShowInfo("No se pudo completar la búsqueda de DNS: " + ex.Message, InfoKind.Error);
        }
        finally
        {
            SearchProgressPanel.Visibility = Visibility.Collapsed;
            SearchButtonText.Text = "Probar servidores";
            SetBusy(false);
        }
    }

    private async void UseResultButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        if (sender is not FrameworkElement element || element.DataContext is not DnsProbeResult result)
        {
            return;
        }

        if (_selectedAdapter is null)
        {
            ShowInfo("Selecciona un adaptador de red en la pestaña Configuración.", InfoKind.Info);
            return;
        }

        if (!_isAdmin)
        {
            ShowInfo("Esta acción necesita permisos de administrador.", InfoKind.Error);
            return;
        }

        if (!result.IsAvailable)
        {
            return;
        }

        var adapter = _selectedAdapter;
        var v4 = result.IPv4Servers.Count > 0 ? FamilyDnsState.FromServers(result.IPv4Servers) : null;
        var v6 = result.IPv6Servers.Count > 0 ? FamilyDnsState.FromServers(result.IPv6Servers) : null;

        if (v4 is null && v6 is null)
        {
            return;
        }

        var message = $"DNS «{result.Name}» aplicado a {adapter.Name} ({FamiliesLabel(v4, v6)}).";
        await ApplyConfigurationAsync(adapter, v4, v6, message);
    }
}
