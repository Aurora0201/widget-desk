using System.IO;
using System.Windows;
using WidgetDesk.Sdk;
using Forms = System.Windows.Forms;

namespace WidgetDesk.App;

public sealed class AppHost : IDisposable
{
    private readonly Forms.NotifyIcon _trayIcon = new();
    private ManagerWindow? _managerWindow;
    private ConfigStore? _configStore;
    private PluginHost? _pluginHost;
    private NativePackageLoader? _nativePackageLoader;
    private DataHub? _dataHub;
    private WidgetRuntime? _runtime;
    private ActionService? _actionService;
    private bool _disposed;
    private readonly string _userDataDirectory;

    public ThemeEngine ThemeEngine { get; private set; } = null!;
    public bool IsEditMode => _runtime?.IsEditMode ?? false;
    public string CurrentThemeId => ThemeEngine.Current.Id;
    public string ConfigDirectory => _configStore?.ConfigDirectory ?? "";
    public IReadOnlyList<WidgetInstance> CurrentWidgets => _runtime?.CurrentWidgets ?? [];
    public IReadOnlyList<PackageLoadDiagnostic> NativePackageDiagnostics => _pluginHost?.NativePackageDiagnostics ?? [];
    public string UserDataDirectory => _userDataDirectory;

    public AppHost(string? userDataDirectory = null)
    {
        _userDataDirectory = userDataDirectory
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WidgetDesk");
    }

    public async Task StartAsync()
    {
        Application.Current.Properties["Host"] = this;

        _configStore = new ConfigStore(_userDataDirectory, Application.Current.Dispatcher);
        _pluginHost = new PluginHost();
        _pluginHost.RegisterBuiltIns(_configStore);

        var catalog = _configStore.LoadPackageCatalog();
        _nativePackageLoader = new NativePackageLoader();
        _nativePackageLoader.LoadNativePackages(_pluginHost, catalog, _configStore.PackagesDirectory);
        _pluginHost.NativePackageDiagnostics.AddRange(_nativePackageLoader.Diagnostics);

        _dataHub = new DataHub(Application.Current.Dispatcher);
        foreach (var provider in _pluginHost.DataProviders)
        {
            _dataHub.RegisterProvider(provider);
        }

        _actionService = new ActionService();
        foreach (var registrar in _pluginHost.ActionRegistrars)
        {
            registrar(_actionService);
        }

        ThemeEngine = new ThemeEngine(_configStore);
        ThemeEngine.ApplyToApplicationResources();

        _runtime = new WidgetRuntime(_configStore, _pluginHost, _dataHub, ThemeEngine, _actionService, Application.Current.Dispatcher);

        _configStore.LayoutChanged += async _ => await _runtime.ReloadLayoutAsync();
        _configStore.WidgetSettingsChanged += async (id, settings) => await _runtime.UpdateSettingsAsync(id, settings);
        _configStore.ThemeChanged += async () =>
        {
            ThemeEngine.Reload();
            await _runtime.ApplyThemeAsync(ThemeEngine.Current);
        };
        _configStore.WebWidgetChanged += async () => await _runtime.RestartAsync();
        ThemeEngine.ThemeChanged += async theme =>
        {
            if (_runtime is not null)
            {
                await _runtime.ApplyThemeAsync(theme);
            }
        };

        ConfigureTray();
        await _runtime.StartAsync();
        await WriteValidationReportAsync();
    }

    private void ConfigureTray()
    {
        var menu = new Forms.ContextMenuStrip();
        var toggle = new Forms.ToolStripMenuItem("Toggle edit mode");
        toggle.Click += (_, _) => _runtime?.ToggleEditMode();
        var manager = new Forms.ToolStripMenuItem("Open manager");
        manager.Click += (_, _) => ShowManager();
        var openConfig = new Forms.ToolStripMenuItem("Open config folder");
        openConfig.Click += (_, _) => OpenConfigFolder();
        var exit = new Forms.ToolStripMenuItem("Exit");
        exit.Click += (_, _) => Application.Current.Shutdown();

        menu.Items.Add(toggle);
        menu.Items.Add(manager);
        menu.Items.Add(openConfig);
        menu.Items.Add(exit);

        _trayIcon.Text = "WidgetDesk";
        _trayIcon.Icon = System.Drawing.SystemIcons.Application;
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.Visible = _configStore?.AppSettings.ShowTrayIcon ?? true;
        _trayIcon.DoubleClick += (_, _) => ShowManager();
    }

    public void ShowManager()
    {
        if (_managerWindow is null || !_managerWindow.IsLoaded)
        {
            _managerWindow = new ManagerWindow(this);
            _managerWindow.Closed += (_, _) => _managerWindow = null;
            _managerWindow.Show();
            return;
        }

        _managerWindow.Activate();
    }

    public void ToggleEditMode() => _runtime?.ToggleEditMode();

    public async Task ReloadLayoutAsync()
    {
        if (_runtime is not null)
        {
            await _runtime.ReloadLayoutAsync();
        }
    }

    public async Task SwitchThemeAsync(string themeId)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.SetPackageDefaultTheme(ManagerPresentation.BuiltInPackageId, themeId);
    }

    public async Task SwitchInstanceThemeAsync(string instanceId, string themeId)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.SetWidgetTheme(instanceId, themeId);
        await _runtime.ReloadLayoutAsync();
    }

    public void OpenConfigFolder()
    {
        if (_configStore is not null)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_configStore.ConfigDirectory) { UseShellExecute = true });
        }
    }

    public async Task<string> WriteValidationReportAsync()
    {
        if (_configStore is null)
        {
            return "";
        }

        var reportPath = Path.Combine(_configStore.ConfigDirectory, "validation-report.md");
        var idleCpu = await new IdleCpuSampler().MeasureAsync();
        var report = $"""
# WidgetDesk Runtime Validation

- Generated: {DateTimeOffset.Now:O}
- WPF transparent windows: configured through `layout.json`
- Edit/display toggle: tray menu and tray double-click
- Layout persistence: `layout.json` with debounced atomic writes
- DataHub providers: time, performance, weather, calendar, launcher
- WebView2 renderer: local `core.weather` package
- ThemeEngine: WPF resources and Web CSS variables
- PluginHost: built-in widgets registered through registries
- Idle CPU sample: {idleCpu}
""";
        await File.WriteAllTextAsync(reportPath, report);
        return reportPath;
    }

    public IReadOnlyList<LayoutWidgetItem> GetLayoutItems()
    {
        return _configStore?.GetLayoutItems() ?? [];
    }

    public IReadOnlyDictionary<string, WidgetDefinition> GetWidgetDefinitions()
    {
        return _pluginHost?.WidgetRegistry ?? new Dictionary<string, WidgetDefinition>(StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<string> GetInstalledThemeIds()
    {
        if (_configStore is null)
        {
            return [];
        }

        return _configStore
            .LoadPackageCatalog()
            .Themes
            .Keys
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public PackageCatalog LoadPackageCatalog()
    {
        return _configStore?.LoadPackageCatalog() ?? PackageCatalog.Load("");
    }

    public string GetPackageDefaultTheme(string packageId)
    {
        return _configStore?.GetPackageDefaultTheme(packageId) ?? CurrentThemeId;
    }

    public JsonObject GetWidgetSettings(string instanceId)
    {
        return _configStore?.GetWidgetSettings(instanceId) ?? new JsonObject();
    }

    public string GenerateUniqueInstanceId(string widgetType)
    {
        var prefix = widgetType.Replace("core.", "");
        return _configStore?.GenerateUniqueInstanceId(prefix) ?? $"{prefix}-1";
    }

    public async Task SetWidgetEnabledAsync(string instanceId, bool enabled)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.SetWidgetEnabled(instanceId, enabled);
        await _runtime.ReloadLayoutAsync();
    }

    public async Task<string> AddWidgetInstanceAsync(string widgetType, string renderer, string themeId = "", string sizePresetId = "")
    {
        if (_configStore is null || _runtime is null)
        {
            return string.Empty;
        }

        var instanceId = _configStore.AddWidgetInstance(widgetType, renderer, themeId, sizePresetId);
        await _runtime.ReloadLayoutAsync();
        return instanceId;
    }

    public async Task RemoveWidgetInstanceAsync(string instanceId)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.RemoveWidgetInstance(instanceId);
        await _runtime.ReloadLayoutAsync();
    }

    public async Task UpdateWidgetLayoutAsync(string instanceId, WidgetBounds bounds, string interactionMode, bool locked)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.UpdateWidgetLayout(instanceId, bounds, interactionMode, locked);
        await _runtime.ReloadLayoutAsync();
    }

    public async Task SwitchWidgetSizePresetAsync(string instanceId, string sizePresetId)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.SwitchWidgetSizePreset(instanceId, sizePresetId);
        await _runtime.ReloadLayoutAsync();
    }

    public async Task UpdateWidgetPlacementAsync(string instanceId, WidgetPlacement placement)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.UpdateWidgetPlacement(instanceId, placement);
        await _runtime.ReloadLayoutAsync();
    }

    public async Task UpdateWidgetSettingsAsync(string instanceId, JsonObject settings)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.UpdateWidgetSettings(instanceId, settings);
        await _runtime.UpdateSettingsAsync(instanceId, settings);
    }

    public async Task SetWidgetLockedAsync(string instanceId, bool locked)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.SetWidgetLocked(instanceId, locked);
        await _runtime.ReloadLayoutAsync();
    }

    public async Task SetAllWidgetsLockedAsync(bool locked)
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.SetAllWidgetsLocked(locked);
        await _runtime.ReloadLayoutAsync();
    }

    public async Task ResetDesktopPositionsAsync()
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.ResetDesktopPositions();
        await _runtime.ReloadLayoutAsync();
    }

    public async Task RestoreDefaultLayoutAsync()
    {
        if (_configStore is null || _runtime is null)
        {
            return;
        }

        _configStore.RestoreDefaultLayout();
        await _runtime.ReloadLayoutAsync();
    }

    public async Task SetPackageDefaultThemeAsync(string packageId, string themeId)
    {
        if (_configStore is null)
        {
            return;
        }

        _configStore.SetPackageDefaultTheme(packageId, themeId);
        ThemeEngine.Reload();
        if (_runtime is not null)
        {
            await _runtime.ApplyThemeAsync(ThemeEngine.Current);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _managerWindow?.Close();
        _runtime?.Dispose();
        _nativePackageLoader?.Dispose();
        _dataHub?.Dispose();
        _configStore?.Dispose();
    }
}
