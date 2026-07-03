using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;

namespace WidgetDesk.App;

public sealed class ConfigStore : IDisposable
{
    private readonly string _baseDirectory;
    private readonly Dispatcher _dispatcher;
    private readonly FileSystemWatcher _configWatcher;
    private readonly FileSystemWatcher _themeWatcher;
    private readonly FileSystemWatcher _webWidgetWatcher;
    private readonly DispatcherTimer _saveTimer;
    private readonly Dictionary<string, DispatcherTimer> _reloadTimers = new(StringComparer.OrdinalIgnoreCase);
    private bool _suppressWatcher;
    private LayoutDocument _layout = new();

    public ConfigStore(string baseDirectory, Dispatcher dispatcher, string? bundledDefaultsDirectory = null)
    {
        _baseDirectory = baseDirectory;
        _dispatcher = dispatcher;

        var paths = new RuntimePaths(baseDirectory, bundledDefaultsDirectory ?? Path.Combine(AppContext.BaseDirectory, "defaults"));
        RuntimePaths.SeedFromBundledOrDefaults(paths);

        AppSettings = LoadAppSettings();
        _layout = LoadLayoutDocument();
        NormalizeLayoutDocument(_layout);

        _saveTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(AppSettings.SaveDebounceMs)
        };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveLayoutNow();
        };

        _configWatcher = CreateWatcher(ConfigDirectory, OnConfigChanged);
        _themeWatcher = CreateWatcher(ThemesDirectory, (_, _) => Debounce("theme", () => ThemeChanged?.Invoke(), 200));
        _webWidgetWatcher = CreateWatcher(WebWidgetsDirectory, (_, _) => Debounce("web-widget", () => WebWidgetChanged?.Invoke(), 400));
    }

    public event Action<IReadOnlyList<WidgetInstance>>? LayoutChanged;
    public event Action<string, JsonObject>? WidgetSettingsChanged;
    public event Action? ThemeChanged;
    public event Action? WebWidgetChanged;

    public string ConfigDirectory => Path.Combine(_baseDirectory, "config");
    public string WidgetsDirectory => Path.Combine(ConfigDirectory, "widgets");
    public string ThemesDirectory => Path.Combine(_baseDirectory, "themes");
    public string WebWidgetsDirectory => Path.Combine(_baseDirectory, "widgets");
    public string LayoutPath => Path.Combine(ConfigDirectory, "layout.json");
    public string AppTomlPath => Path.Combine(ConfigDirectory, "app.toml");
    public string PluginsPath => Path.Combine(ConfigDirectory, "plugins.json");
    public AppSettings AppSettings { get; private set; }
    public string PackagesDirectory => Path.Combine(_baseDirectory, "packages");

    public PackageCatalog LoadPackageCatalog()
    {
        return PackageCatalog.Load(PackagesDirectory);
    }

    public IReadOnlyList<WidgetInstance> LoadWidgetInstances(IReadOnlyDictionary<string, WidgetDefinition> definitions)
    {
        var instances = new List<WidgetInstance>();

        foreach (var item in _layout.Widgets.Where(widget => widget.Enabled))
        {
            definitions.TryGetValue(item.WidgetType, out var definition);
            var renderer = string.IsNullOrWhiteSpace(item.Renderer)
                ? definition?.DefaultRenderer ?? "wpf"
                : item.Renderer;
            var rect = item.Bounds.Width <= 0 || item.Bounds.Height <= 0
                ? new Rect(80, 80, definition?.DefaultSize.Width ?? 280, definition?.DefaultSize.Height ?? 140)
                : item.Bounds.ToRect();

            var mode = Enum.TryParse<WidgetInteractionMode>(item.InteractionMode, true, out var parsedMode)
                ? parsedMode
                : definition?.DefaultInteractionMode ?? WidgetInteractionMode.Passive;

            instances.Add(new WidgetInstance
            {
                InstanceId = item.InstanceId,
                WidgetType = item.WidgetType,
                Renderer = renderer,
                Enabled = item.Enabled,
                Bounds = rect,
                ThemeId = ResolveWidgetTheme(item, definition),
                Locked = item.Locked,
                InteractionMode = mode,
                SettingsRef = item.SettingsRef,
                Settings = LoadWidgetSettings(item)
            });
        }

        return instances;
    }

    public bool ReloadLayoutFromDisk()
    {
        if (!TryReadLayoutDocument(out var next))
        {
            return false;
        }

        if (next.Widgets.Count == 0)
        {
            return false;
        }

        _layout = next;
        return true;
    }

    public void UpdateBounds(string instanceId, Rect bounds)
    {
        var item = _layout.Widgets.FirstOrDefault(widget => widget.InstanceId == instanceId);
        if (item is null)
        {
            return;
        }

        item.Bounds = WidgetBounds.FromRect(bounds);
        item.Placement = PlacementFromBounds(item.Bounds);
        ScheduleLayoutSave();
    }

    public void UpdateInteraction(string instanceId, WidgetInteractionMode mode)
    {
        var item = _layout.Widgets.FirstOrDefault(widget => widget.InstanceId == instanceId);
        if (item is null)
        {
            return;
        }

        item.InteractionMode = mode.ToString();
        ScheduleLayoutSave();
    }

    public string ResolveWebWidgetEntry(string widgetType)
    {
        var catalog = LoadPackageCatalog();
        if (catalog.WidgetDefinitions.TryGetValue(widgetType, out var definition) &&
            definition.Renderer.Equals("webview2", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(definition.ImplementationRef))
        {
            var packageEntry = Path.Combine(
                PackagesDirectory,
                definition.PackageId,
                definition.ImplementationRef.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(packageEntry))
            {
                return packageEntry;
            }
        }

        var manifestPath = Directory
            .EnumerateFiles(WebWidgetsDirectory, "widget.json", SearchOption.AllDirectories)
            .FirstOrDefault(path =>
            {
                var manifest = LoadWebWidgetManifest(path);
                return manifest?.Id.Equals(widgetType, StringComparison.OrdinalIgnoreCase) == true;
            });

        if (manifestPath is null)
        {
            return "";
        }

        var manifest = LoadWebWidgetManifest(manifestPath);
        return manifest is null ? "" : Path.Combine(Path.GetDirectoryName(manifestPath)!, manifest.Entry);
    }

    public IReadOnlyList<WebWidgetManifest> LoadWebWidgetManifests()
    {
        return Directory
            .EnumerateFiles(WebWidgetsDirectory, "widget.json", SearchOption.AllDirectories)
            .Select(LoadWebWidgetManifest)
            .Where(manifest => manifest is not null)
            .Cast<WebWidgetManifest>()
            .ToList();
    }

    public ResolvedTheme LoadTheme(string themeId)
    {
        var path = Path.Combine(ThemesDirectory, $"{themeId}.json");
        if (!File.Exists(path))
        {
            path = Path.Combine(ThemesDirectory, "macos-glass.json");
        }

        try
        {
            if (File.Exists(path))
            {
                var tokens = JsonSerializer.Deserialize(File.ReadAllText(path), WidgetDeskJsonContext.Default.DictionaryStringString)
                    ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                return new ResolvedTheme { Id = Path.GetFileNameWithoutExtension(path), Tokens = tokens };
            }

            var catalog = LoadPackageCatalog();
            if (catalog.Themes.TryGetValue(themeId, out var manifest))
            {
                return new ResolvedTheme { Id = manifest.Id, Tokens = new Dictionary<string, string>(manifest.Tokens, StringComparer.OrdinalIgnoreCase) };
            }

            if (catalog.Themes.TryGetValue("macos-glass", out var fallbackManifest))
            {
                return new ResolvedTheme { Id = fallbackManifest.Id, Tokens = new Dictionary<string, string>(fallbackManifest.Tokens, StringComparer.OrdinalIgnoreCase) };
            }

            return ThemeEngine.DefaultTheme();
        }
        catch
        {
            return ThemeEngine.DefaultTheme();
        }
    }

    public void SwitchTheme(string themeId)
    {
        AppSettings.Theme = themeId;
        var lines = File.Exists(AppTomlPath) ? File.ReadAllLines(AppTomlPath).ToList() : [];
        var replaced = false;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].TrimStart().StartsWith("current", StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = $"current = \"{themeId}\"";
                replaced = true;
                break;
            }
        }

        if (!replaced)
        {
            lines.Add("");
            lines.Add("[theme]");
            lines.Add($"current = \"{themeId}\"");
        }

        AtomicWrite(AppTomlPath, string.Join(Environment.NewLine, lines));
    }

    public string GetPackageDefaultTheme(string packageId)
    {
        var catalog = LoadPackageCatalog();
        if (AppSettings.PackageDefaultThemes.TryGetValue(packageId, out var configured) &&
            IsThemeInPackage(catalog, packageId, configured))
        {
            return configured;
        }

        if (catalog.Packages.TryGetValue(packageId, out var package))
        {
            if (!string.IsNullOrWhiteSpace(package.DefaultThemeId) &&
                IsThemeInPackage(catalog, packageId, package.DefaultThemeId))
            {
                return package.DefaultThemeId;
            }

            return package.ThemeIds.FirstOrDefault(id => IsThemeInPackage(catalog, packageId, id)) ?? AppSettings.Theme;
        }

        return AppSettings.Theme;
    }

    public void SetPackageDefaultTheme(string packageId, string themeId)
    {
        var catalog = LoadPackageCatalog();
        if (catalog.Packages.Count > 0 && !catalog.Packages.ContainsKey(packageId))
        {
            throw new NotSupportedException($"Unknown package '{packageId}'.");
        }

        if (catalog.Themes.Count > 0 && !IsThemeInPackage(catalog, packageId, themeId))
        {
            throw new NotSupportedException($"Theme '{themeId}' not found in package '{packageId}'.");
        }

        AppSettings.PackageDefaultThemes[packageId] = themeId;
        SaveAppSettings();
        ThemeChanged?.Invoke();
    }

    public void SetWidgetLocked(string instanceId, bool locked)
    {
        var item = _layout.Widgets.FirstOrDefault(w => w.InstanceId == instanceId);
        if (item is null) return;
        item.Locked = locked;
        SaveLayoutImmediately();
        LayoutChanged?.Invoke([]);
    }

    public void SetAllWidgetsLocked(bool locked)
    {
        foreach (var item in _layout.Widgets)
        {
            item.Locked = locked;
        }
        SaveLayoutImmediately();
        LayoutChanged?.Invoke([]);
    }

    public void ResetDesktopPositions()
    {
        var defaultLayout = CreateDefaultLayout();
        foreach (var item in _layout.Widgets)
        {
            var defaultItem = defaultLayout.Widgets.FirstOrDefault(d =>
                d.WidgetType.Equals(item.WidgetType, StringComparison.OrdinalIgnoreCase));
            if (defaultItem is not null)
            {
                item.Bounds = new WidgetBounds
                {
                    X = defaultItem.Bounds.X,
                    Y = defaultItem.Bounds.Y,
                    Width = item.Bounds.Width,
                    Height = item.Bounds.Height
                };
                item.Placement = defaultItem.Placement ?? PlacementFromBounds(defaultItem.Bounds);
            }
        }

        SaveLayoutImmediately();
        LayoutChanged?.Invoke([]);
    }

    public void RestoreDefaultLayout()
    {
        _layout = CreateDefaultLayout();
        SaveLayoutImmediately();
        LayoutChanged?.Invoke([]);
    }

    public void SetWidgetTheme(string instanceId, string themeId)
    {
        var item = _layout.Widgets.FirstOrDefault(widget => widget.InstanceId == instanceId);
        if (item is null)
        {
            return;
        }

        item.ThemeId = themeId;
        SaveLayoutImmediately();
    }

    private JsonObject LoadWidgetSettings(LayoutWidgetItem item)
    {
        if (string.IsNullOrWhiteSpace(item.SettingsRef))
        {
            return new JsonObject();
        }

        var path = Path.Combine(ConfigDirectory, item.SettingsRef.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            return new JsonObject();
        }

        try
        {
            var document = JsonSerializer.Deserialize(File.ReadAllText(path), WidgetDeskJsonContext.Default.WidgetSettingsDocument);
            return document?.Settings ?? new JsonObject();
        }
        catch
        {
            return new JsonObject();
        }
    }

    private void OnConfigChanged(object sender, FileSystemEventArgs e)
    {
        if (_suppressWatcher || !AppSettings.EnableHotReload)
        {
            return;
        }

        _ = _dispatcher.BeginInvoke(() =>
        {
            if (Path.GetFileName(e.FullPath).Equals("layout.json", StringComparison.OrdinalIgnoreCase))
            {
                Debounce("layout", () =>
                {
                    var next = LoadLayoutDocument();
                    if (next.Widgets.Count > 0)
                    {
                        _layout = next;
                        LayoutChanged?.Invoke([]);
                    }
                }, 200);

                return;
            }

            if (e.FullPath.Contains($"{Path.DirectorySeparatorChar}widgets{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                Debounce($"settings:{e.FullPath}", () =>
                {
                    try
                    {
                        var document = JsonSerializer.Deserialize(File.ReadAllText(e.FullPath), WidgetDeskJsonContext.Default.WidgetSettingsDocument);
                        if (document is not null)
                        {
                            WidgetSettingsChanged?.Invoke(document.InstanceId, document.Settings);
                        }
                    }
                    catch
                    {
                        // Keep last valid running state.
                    }
                }, 200);
            }
        });
    }

    private void Debounce(string key, Action action, int delayMs)
    {
        if (!_reloadTimers.TryGetValue(key, out var timer))
        {
            timer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher);
            _reloadTimers[key] = timer;
        }

        timer.Stop();
        timer.Interval = TimeSpan.FromMilliseconds(delayMs);
        timer.Tick -= OnTick;
        timer.Tick += OnTick;
        timer.Start();

        void OnTick(object? sender, EventArgs args)
        {
            timer.Stop();
            timer.Tick -= OnTick;
            action();
        }
    }

    private void ScheduleLayoutSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveLayoutImmediately()
    {
        _saveTimer.Stop();
        SaveLayoutNow();
    }

    private void SaveLayoutNow()
    {
        _suppressWatcher = true;
        try
        {
            var json = JsonSerializer.Serialize(_layout, WidgetDeskJsonContext.Default.LayoutDocument);
            AtomicWrite(LayoutPath, json);
        }
        finally
        {
            _ = Task.Delay(250).ContinueWith(_ => _dispatcher.BeginInvoke(() => _suppressWatcher = false));
        }
    }

    private LayoutDocument LoadLayoutDocument()
    {
        if (TryReadLayoutDocument(out var document))
        {
            NormalizeLayoutDocument(document);
            return document;
        }

        return _layout.Widgets.Count > 0 ? _layout : CreateDefaultLayout();
    }

    private bool TryReadLayoutDocument(out LayoutDocument document)
    {
        try
        {
            document = JsonSerializer.Deserialize(File.ReadAllText(LayoutPath), WidgetDeskJsonContext.Default.LayoutDocument) ?? CreateDefaultLayout();
            ValidateLayoutDocument(document);
            NormalizeLayoutDocument(document);
            return true;
        }
        catch
        {
            document = _layout.Widgets.Count > 0 ? _layout : CreateDefaultLayout();
            return false;
        }
    }

    private static void ValidateLayoutDocument(LayoutDocument document)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in document.Widgets)
        {
            if (string.IsNullOrWhiteSpace(item.InstanceId))
            {
                throw new InvalidDataException("Layout contains a widget with an empty instanceId.");
            }

            if (!seen.Add(item.InstanceId))
            {
                throw new InvalidDataException($"Layout contains duplicate widget instanceId '{item.InstanceId}'.");
            }
        }
    }

    private AppSettings LoadAppSettings()
    {
        var settings = new AppSettings();
        if (!File.Exists(AppTomlPath))
        {
            return settings;
        }

        var section = "";
        foreach (var line in File.ReadLines(AppTomlPath))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            {
                section = trimmed.Trim('[', ']').Trim();
                continue;
            }

            var parts = trimmed.Split('=', 2);
            if (parts.Length != 2)
            {
                continue;
            }

            var key = parts[0].Trim();
            var value = parts[1].Trim().Trim('"');
            if (section.Equals("package_defaults", StringComparison.OrdinalIgnoreCase))
            {
                settings.PackageDefaultThemes[key.Trim('"')] = value;
            }
            else if (key.Equals("current", StringComparison.OrdinalIgnoreCase))
            {
                settings.Theme = value;
            }
            else if (key.Equals("enable_hot_reload", StringComparison.OrdinalIgnoreCase))
            {
                settings.EnableHotReload = value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            else if (key.Equals("show_tray_icon", StringComparison.OrdinalIgnoreCase))
            {
                settings.ShowTrayIcon = value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            else if (key.Equals("save_debounce_ms", StringComparison.OrdinalIgnoreCase) && int.TryParse(value, out var debounce))
            {
                settings.SaveDebounceMs = debounce;
            }
            else if (key.Equals("max_web_widgets", StringComparison.OrdinalIgnoreCase) && int.TryParse(value, out var maxWebWidgets))
            {
                settings.MaxWebWidgets = maxWebWidgets;
            }
        }

        return settings;
    }

    private void SaveAppSettings()
    {
        var lines = new List<string>
        {
            "[theme]",
            $"current = \"{AppSettings.Theme}\"",
            "",
            "[runtime]",
            $"enable_hot_reload = {AppSettings.EnableHotReload.ToString().ToLowerInvariant()}",
            $"show_tray_icon = {AppSettings.ShowTrayIcon.ToString().ToLowerInvariant()}",
            $"save_debounce_ms = {AppSettings.SaveDebounceMs}",
            $"max_web_widgets = {AppSettings.MaxWebWidgets}"
        };

        if (AppSettings.PackageDefaultThemes.Count > 0)
        {
            lines.Add("");
            lines.Add("[package_defaults]");
            foreach (var entry in AppSettings.PackageDefaultThemes.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase))
            {
                lines.Add($"\"{entry.Key}\" = \"{entry.Value}\"");
            }
        }

        AtomicWrite(AppTomlPath, string.Join(Environment.NewLine, lines));
    }

    private static bool IsThemeInPackage(PackageCatalog catalog, string packageId, string themeId)
    {
        return !string.IsNullOrWhiteSpace(themeId) &&
            catalog.Themes.TryGetValue(themeId, out var theme) &&
            theme.PackageId.Equals(packageId, StringComparison.OrdinalIgnoreCase);
    }

    private static WebWidgetManifest? LoadWebWidgetManifest(string path)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), WidgetDeskJsonContext.Default.WebWidgetManifest);
        }
        catch
        {
            return null;
        }
    }

    private static FileSystemWatcher CreateWatcher(string path, FileSystemEventHandler handler)
    {
        var watcher = new FileSystemWatcher(path)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = true
        };
        watcher.Changed += handler;
        watcher.Created += handler;
        watcher.Deleted += handler;
        watcher.Renamed += (_, e) => handler(_, e);
        return watcher;
    }

    private void EnsureWeatherPackage()
    {
        var weatherDir = Path.Combine(WebWidgetsDirectory, "weather-card");
        Directory.CreateDirectory(weatherDir);
        Directory.CreateDirectory(Path.Combine(weatherDir, "dist"));

        WriteIfMissing(Path.Combine(weatherDir, "widget.json"), """
{
  "id": "core.weather",
  "name": "Weather",
  "version": "0.1.0",
  "renderer": "webview2",
  "entry": "dist/index.html",
  "defaultSize": { "x": 0, "y": 0, "width": 360, "height": 220 },
  "permissions": [ "data.weather.read" ],
  "data": [ "weather.current" ]
}
""");

        WriteIfMissing(Path.Combine(weatherDir, "dist", "index.html"), """
<!doctype html>
<html>
<head>
  <meta charset="utf-8" />
  <meta http-equiv="Content-Security-Policy" content="default-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'">
  <style>
    :root { --wd-color-background-card: rgba(32,36,44,.82); --wd-color-text-primary: #f7f8fa; --wd-color-text-secondary: #b8c0cc; --wd-radius-card: 24px; }
    html, body { margin:0; width:100%; height:100%; background:transparent; color:var(--wd-color-text-primary); font-family:'Segoe UI', sans-serif; overflow:hidden; }
    .card { box-sizing:border-box; width:100vw; height:100vh; padding:24px; border-radius:var(--wd-radius-card); background:var(--wd-color-background-card); display:flex; flex-direction:column; justify-content:space-between; }
    .temp { font-size:52px; font-weight:700; line-height:1; }
    .muted { color:var(--wd-color-text-secondary); font-size:14px; }
    .condition { font-size:18px; margin-top:8px; }
  </style>
</head>
<body>
  <div class="card">
    <div>
      <div class="muted" id="location">Weather</div>
      <div class="temp" id="temperature">--</div>
      <div class="condition" id="condition">Waiting for DataHub</div>
    </div>
    <div class="muted" id="updated">WebBridge readying...</div>
  </div>
  <script>
    const pending = new Map();
    function send(method, params) {
      const id = 'req-' + Math.random().toString(16).slice(2);
      chrome.webview.postMessage({ id, type: 'invoke', method, params });
      return new Promise((resolve, reject) => pending.set(id, { resolve, reject }));
    }
    chrome.webview.addEventListener('message', event => {
      const message = event.data;
      if (message.type === 'response' && pending.has(message.id)) {
        const request = pending.get(message.id);
        pending.delete(message.id);
        message.ok ? request.resolve(message.result) : request.reject(message.error);
      }
      if (message.type === 'event' && message.event === 'theme.changed') {
        for (const [key, value] of Object.entries(message.payload.cssVariables || {})) {
          document.documentElement.style.setProperty(key, value);
        }
      }
      if (message.type === 'event' && message.event === 'data.changed') {
        const value = message.payload.snapshot.value;
        document.getElementById('location').textContent = value.location || 'Weather';
        document.getElementById('temperature').textContent = value.temperature + '°';
        document.getElementById('condition').textContent = value.condition || '';
        document.getElementById('updated').textContent = 'Updated ' + new Date(message.payload.snapshot.timestamp).toLocaleTimeString();
      }
    });
    chrome.webview.postMessage({ type: 'ready' });
    send('data.subscribe', { key: 'weather.current', parameters: { location: 'Shanghai' } }).catch(() => {});
  </script>
</body>
</html>
""");
    }

    private static LayoutDocument CreateDefaultLayout() => new()
    {
        Widgets =
        [
            DefaultLayoutItem("clock-main", "core.clock", "wpf", "macos-glass", 80, 80, 320, 150, "Passive", "widgets/clock-main.json"),
            DefaultLayoutItem("performance-main", "core.performance", "wpf", "macos-glass", 430, 80, 280, 180, "Passive", "widgets/performance-main.json"),
            DefaultLayoutItem("launcher-main", "core.launcher", "wpf", "macos-glass", 80, 260, 320, 120, "Interactive", "widgets/launcher-main.json"),
            DefaultLayoutItem("weather-main", "core.weather", "webview2", "macos-glass", 430, 290, 360, 220, "Passive", "widgets/weather-main.json"),
            DefaultLayoutItem("calendar-main", "core.calendar", "wpf", "macos-glass", 820, 80, 360, 340, "Interactive", "widgets/calendar-main.json")
        ]
    };

    private static LayoutWidgetItem DefaultLayoutItem(
        string instanceId,
        string widgetType,
        string renderer,
        string themeId,
        double x,
        double y,
        double width,
        double height,
        string interactionMode,
        string settingsRef)
    {
        var bounds = new WidgetBounds { X = x, Y = y, Width = width, Height = height };
        return new LayoutWidgetItem
        {
            InstanceId = instanceId,
            WidgetType = widgetType,
            Renderer = renderer,
            ThemeId = themeId,
            Bounds = bounds,
            SelectedSizePresetId = "medium",
            Placement = PlacementFromBounds(bounds),
            InteractionMode = interactionMode,
            SettingsRef = settingsRef
        };
    }

    private static void WriteIfMissing(string path, string content)
    {
        if (File.Exists(path))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, Encoding.UTF8);
    }

    private static void AtomicWrite(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = $"{path}.tmp";
        File.WriteAllText(temp, content, Encoding.UTF8);
        File.Copy(temp, path, true);
        File.Delete(temp);
    }

    private void NormalizeLayoutDocument(LayoutDocument document)
    {
        var catalog = LoadPackageCatalog();
        foreach (var item in document.Widgets)
        {
            item.Placement ??= PlacementFromBounds(item.Bounds);

            if (string.IsNullOrWhiteSpace(item.Placement.Anchor))
            {
                item.Placement.Anchor = "TopLeft";
            }

            if (string.IsNullOrWhiteSpace(item.SelectedSizePresetId))
            {
                item.SelectedSizePresetId = SelectSizePresetId(item, catalog);
            }

            ApplyLayoutContractToBounds(item, catalog);
        }
    }

    private static void ApplyLayoutContractToBounds(LayoutWidgetItem item, PackageCatalog catalog)
    {
        if (item.Placement is not null)
        {
            item.Bounds.X = Math.Round(item.Placement.OffsetX);
            item.Bounds.Y = Math.Round(item.Placement.OffsetY);
        }

        if (catalog.WidgetDefinitions.TryGetValue(item.WidgetType, out var definition))
        {
            var preset = definition.SizePresets.FirstOrDefault(candidate =>
                candidate.Id.Equals(item.SelectedSizePresetId, StringComparison.OrdinalIgnoreCase));
            if (preset is not null)
            {
                item.Bounds.Width = preset.Width;
                item.Bounds.Height = preset.Height;
            }
        }
    }

    private static WidgetPlacement PlacementFromBounds(WidgetBounds bounds) => new()
    {
        Anchor = "TopLeft",
        OffsetX = Math.Round(bounds.X),
        OffsetY = Math.Round(bounds.Y)
    };

    private static string SelectSizePresetId(LayoutWidgetItem item, PackageCatalog catalog)
    {
        if (!catalog.WidgetDefinitions.TryGetValue(item.WidgetType, out var definition) ||
            definition.SizePresets.Count == 0)
        {
            return string.IsNullOrWhiteSpace(item.SelectedSizePresetId) ? "medium" : item.SelectedSizePresetId;
        }

        if (!string.IsNullOrWhiteSpace(item.SelectedSizePresetId) &&
            definition.SizePresets.Any(candidate => candidate.Id.Equals(item.SelectedSizePresetId, StringComparison.OrdinalIgnoreCase)))
        {
            return item.SelectedSizePresetId;
        }

        return definition.SizePresets
            .OrderBy(candidate => Math.Abs(candidate.Width - item.Bounds.Width) + Math.Abs(candidate.Height - item.Bounds.Height))
            .FirstOrDefault()?.Id ?? definition.DefaultSizePresetId;
    }

    /// <summary>Generates a unique instance ID for the given prefix by scanning existing layout items.</summary>
    internal string GenerateUniqueInstanceId(string prefix)
    {
        var maxSuffix = 0;
        foreach (var item in _layout.Widgets)
        {
            if (item.InstanceId.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase))
            {
                var suffix = item.InstanceId[(prefix.Length + 1)..];
                if (int.TryParse(suffix, out var num) && num > maxSuffix)
                {
                    maxSuffix = num;
                }
            }
        }

        var candidate = $"{prefix}-{maxSuffix + 1}";
        // Defense-in-depth: ensure the generated ID does not already exist in layout.
        if (_layout.Widgets.Any(w => string.Equals(w.InstanceId, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Generated instance ID '{candidate}' already exists in layout.");
        }

        return candidate;
    }

    private static WidgetBounds GetDefaultBounds(string widgetType)
    {
        return widgetType switch
        {
            "core.clock" => new WidgetBounds { X = 120, Y = 120, Width = 320, Height = 150 },
            "core.performance" => new WidgetBounds { X = 120, Y = 120, Width = 280, Height = 180 },
            "core.launcher" => new WidgetBounds { X = 120, Y = 120, Width = 320, Height = 120 },
            "core.weather" => new WidgetBounds { X = 120, Y = 120, Width = 360, Height = 220 },
            "core.calendar" => new WidgetBounds { X = 120, Y = 120, Width = 360, Height = 340 },
            _ => new WidgetBounds { X = 120, Y = 120, Width = 320, Height = 180 }
        };
    }

    private static string GetDefaultRenderer(string widgetType)
    {
        return widgetType switch
        {
            "core.weather" => "webview2",
            _ => "wpf"
        };
    }

    private static string GetDefaultInteractionMode(string widgetType)
    {
        return widgetType switch
        {
            "core.launcher" or "core.calendar" => "Interactive",
            _ => "Passive"
        };
    }

    private static JsonObject GetDefaultSettings(string widgetType)
    {
        return widgetType switch
        {
            "core.clock" => new JsonObject { ["showSeconds"] = true },
            "core.weather" => new JsonObject { ["location"] = "Shanghai", ["unit"] = "metric" },
            "core.performance" => new JsonObject { ["label"] = "System" },
            "core.launcher" => new JsonObject { ["items"] = "notepad|calc|explorer" },
            "core.calendar" => new JsonObject { ["weeks"] = 5 },
            _ => new JsonObject()
        };
    }

    public IReadOnlyList<LayoutWidgetItem> GetLayoutItems()
    {
        return _layout.Widgets.ToList();
    }

    public void SetWidgetEnabled(string instanceId, bool enabled)
    {
        var item = _layout.Widgets.FirstOrDefault(w => w.InstanceId == instanceId);
        if (item is null)
        {
            return;
        }

        item.Enabled = enabled;
        SaveLayoutImmediately();
    }

    public string AddWidgetInstance(string widgetType, string renderer, string themeId = "", string sizePresetId = "")
    {
        var prefix = widgetType.Replace("core.", "");
        var instanceId = GenerateUniqueInstanceId(prefix);

        var catalog = LoadPackageCatalog();
        catalog.WidgetDefinitions.TryGetValue(widgetType, out var manifest);

        if (string.IsNullOrWhiteSpace(renderer))
        {
            renderer = manifest?.Renderer switch
            {
                "native" => "wpf",
                not null => manifest.Renderer,
                null => GetDefaultRenderer(widgetType)
            };
        }

        var bounds = GetDefaultBounds(widgetType);
        if (manifest is not null)
        {
            if (string.IsNullOrWhiteSpace(sizePresetId))
            {
                sizePresetId = manifest.DefaultSizePresetId;
            }

            var preset = manifest.SizePresets.FirstOrDefault(p =>
                string.Equals(p.Id, sizePresetId, StringComparison.OrdinalIgnoreCase));
            if (preset is not null)
            {
                bounds = new WidgetBounds { X = bounds.X, Y = bounds.Y, Width = preset.Width, Height = preset.Height };
                sizePresetId = preset.Id;
            }
        }

        if (string.IsNullOrWhiteSpace(sizePresetId))
        {
            sizePresetId = "medium";
        }

        if (string.IsNullOrWhiteSpace(themeId))
        {
            themeId = manifest is null ? "" : GetPackageDefaultTheme(manifest.PackageId);
        }
        if (string.IsNullOrWhiteSpace(themeId))
        {
            themeId = manifest?.DefaultThemeId ?? "";
        }
        if (string.IsNullOrWhiteSpace(themeId))
        {
            themeId = AppSettings.Theme;
        }

        if (catalog.Packages.Count > 0 && manifest is not null && !string.IsNullOrWhiteSpace(themeId))
        {
            var themePackageId = manifest.PackageId;
            var themesForPackage = catalog.GetThemesForPackage(themePackageId);
            if (themesForPackage.Count > 0 && themesForPackage.All(t => !string.Equals(t.Id, themeId, StringComparison.OrdinalIgnoreCase)))
            {
                themeId = themesForPackage.FirstOrDefault()?.Id ?? themeId;
            }
        }

        var interactionMode = GetDefaultInteractionMode(widgetType);
        var settingsRef = $"widgets/{instanceId}.json";
        var settings = GetDefaultSettings(widgetType);

        var item = new LayoutWidgetItem
        {
            InstanceId = instanceId,
            WidgetType = widgetType,
            Renderer = renderer,
            Enabled = true,
            Bounds = bounds,
            SelectedSizePresetId = sizePresetId,
            Placement = PlacementFromBounds(bounds),
            ThemeId = themeId,
            InteractionMode = interactionMode,
            SettingsRef = settingsRef
        };

        _layout.Widgets.Add(item);

        var document = new WidgetSettingsDocument
        {
            InstanceId = instanceId,
            WidgetType = widgetType,
            Settings = settings
        };
        var settingsPath = Path.Combine(WidgetsDirectory, $"{instanceId}.json");
        var json = JsonSerializer.Serialize(document, WidgetDeskJsonContext.Default.WidgetSettingsDocument);
        AtomicWrite(settingsPath, json);

        SaveLayoutImmediately();
        return instanceId;
    }

    public void RemoveWidgetInstance(string instanceId)
    {
        _layout.Widgets.RemoveAll(w => w.InstanceId == instanceId);

        var settingsPath = Path.Combine(WidgetsDirectory, $"{instanceId}.json");
        if (File.Exists(settingsPath))
        {
            File.Delete(settingsPath);
        }

        SaveLayoutImmediately();
    }

    public void UpdateWidgetLayout(string instanceId, WidgetBounds bounds, string interactionMode, bool locked)
    {
        var item = _layout.Widgets.FirstOrDefault(w => w.InstanceId == instanceId);
        if (item is null)
        {
            return;
        }

        item.Bounds = bounds;
        item.Placement = PlacementFromBounds(bounds);
        item.SelectedSizePresetId = SelectSizePresetId(item, LoadPackageCatalog());
        ApplyLayoutContractToBounds(item, LoadPackageCatalog());
        item.InteractionMode = interactionMode;
        item.Locked = locked;
        SaveLayoutImmediately();
    }

    public void SwitchWidgetSizePreset(string instanceId, string sizePresetId)
    {
        var item = _layout.Widgets.FirstOrDefault(w => w.InstanceId == instanceId);
        if (item is null)
        {
            return;
        }

        var catalog = LoadPackageCatalog();
        if (catalog.WidgetDefinitions.TryGetValue(item.WidgetType, out var definition))
        {
            var preset = definition.SizePresets.FirstOrDefault(candidate =>
                candidate.Id.Equals(sizePresetId, StringComparison.OrdinalIgnoreCase));
            if (preset is not null)
            {
                item.SelectedSizePresetId = preset.Id;
                item.Bounds.Width = preset.Width;
                item.Bounds.Height = preset.Height;
            }
        }
        else
        {
            item.SelectedSizePresetId = sizePresetId;
        }

        SaveLayoutImmediately();
    }

    public void UpdateWidgetPlacement(string instanceId, WidgetPlacement placement)
    {
        var item = _layout.Widgets.FirstOrDefault(w => w.InstanceId == instanceId);
        if (item is null)
        {
            return;
        }

        item.Placement = new WidgetPlacement
        {
            Anchor = string.IsNullOrWhiteSpace(placement.Anchor) ? "TopLeft" : placement.Anchor,
            OffsetX = Math.Round(placement.OffsetX),
            OffsetY = Math.Round(placement.OffsetY)
        };
        ApplyLayoutContractToBounds(item, LoadPackageCatalog());
        SaveLayoutImmediately();
    }

    public void UpdateWidgetSettings(string instanceId, JsonObject settings)
    {
        var item = _layout.Widgets.FirstOrDefault(w => w.InstanceId == instanceId);
        if (item is null)
        {
            return;
        }

        var path = Path.Combine(ConfigDirectory, (item.SettingsRef ?? $"widgets/{instanceId}.json").Replace('/', Path.DirectorySeparatorChar));
        var document = File.Exists(path)
            ? JsonSerializer.Deserialize(File.ReadAllText(path), WidgetDeskJsonContext.Default.WidgetSettingsDocument) ?? new WidgetSettingsDocument { InstanceId = instanceId, WidgetType = item.WidgetType }
            : new WidgetSettingsDocument { InstanceId = instanceId, WidgetType = item.WidgetType };

        document.Settings = settings;
        var json = JsonSerializer.Serialize(document, WidgetDeskJsonContext.Default.WidgetSettingsDocument);
        AtomicWrite(path, json);

        WidgetSettingsChanged?.Invoke(instanceId, settings);
    }

    public JsonObject GetWidgetSettings(string instanceId)
    {
        var item = _layout.Widgets.FirstOrDefault(w => w.InstanceId == instanceId);
        if (item is null)
        {
            return new JsonObject();
        }

        var path = Path.Combine(ConfigDirectory, (item.SettingsRef ?? $"widgets/{instanceId}.json").Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            return new JsonObject();
        }

        try
        {
            var document = JsonSerializer.Deserialize(File.ReadAllText(path), WidgetDeskJsonContext.Default.WidgetSettingsDocument);
            return document?.Settings ?? new JsonObject();
        }
        catch
        {
            return new JsonObject();
        }
    }

    private string ResolveWidgetTheme(LayoutWidgetItem item, WidgetDefinition? definition)
    {
        if (!string.IsNullOrWhiteSpace(item.ThemeId))
        {
            return item.ThemeId;
        }

        if (definition is not null)
        {
            return GetPackageDefaultTheme(definition.PackageId);
        }

        return AppSettings.Theme;
    }

    public void Dispose()
    {
        _configWatcher.Dispose();
        _themeWatcher.Dispose();
        _webWidgetWatcher.Dispose();
        _saveTimer.Stop();
        foreach (var timer in _reloadTimers.Values)
        {
            timer.Stop();
        }
    }
}
