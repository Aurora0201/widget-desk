using System.IO;

namespace WidgetDesk.App;

public sealed record RuntimePaths
{
    public string UserDataDirectory { get; init; }
    public string BundledDefaultsDirectory { get; init; }

    public RuntimePaths(string userDataDirectory, string bundledDefaultsDirectory)
    {
        UserDataDirectory = userDataDirectory;
        BundledDefaultsDirectory = bundledDefaultsDirectory;
    }

    public static RuntimePaths CreateDefault()
    {
        var userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WidgetDesk");
        var bundledDefaults = Path.Combine(AppContext.BaseDirectory, "defaults");
        return new RuntimePaths(userData, bundledDefaults);
    }

    public static RuntimePaths ForUserDataDirectory(string userDataDirectory)
    {
        var bundledDefaults = Path.Combine(AppContext.BaseDirectory, "defaults");
        return new RuntimePaths(userDataDirectory, bundledDefaults);
    }

    public string ConfigDirectory => Path.Combine(UserDataDirectory, "config");
    public string WidgetsDirectory => Path.Combine(ConfigDirectory, "widgets");
    public string ThemesDirectory => Path.Combine(UserDataDirectory, "themes");
    public string WebWidgetsDirectory => Path.Combine(UserDataDirectory, "widgets");
    public string PackagesDirectory => Path.Combine(UserDataDirectory, "packages");
    public string LayoutPath => Path.Combine(ConfigDirectory, "layout.json");
    public string AppTomlPath => Path.Combine(ConfigDirectory, "app.toml");
    public string PluginsPath => Path.Combine(ConfigDirectory, "plugins.json");

    public string BundledConfigDirectory => Path.Combine(BundledDefaultsDirectory, "config");
    public string BundledWidgetsDirectory => Path.Combine(BundledDefaultsDirectory, "widgets");
    public string BundledThemesDirectory => Path.Combine(BundledDefaultsDirectory, "themes");
    public string BundledPackagesDirectory => Path.Combine(BundledDefaultsDirectory, "packages");

    /// <summary>Seeds missing user config files from bundled defaults directory, then falls back to inline defaults.</summary>
    public static void SeedFromBundledOrDefaults(RuntimePaths paths)
    {
        Directory.CreateDirectory(paths.ConfigDirectory);
        Directory.CreateDirectory(paths.WidgetsDirectory);
        Directory.CreateDirectory(paths.ThemesDirectory);
        Directory.CreateDirectory(paths.WebWidgetsDirectory);
        Directory.CreateDirectory(paths.PackagesDirectory);

        SeedFile(paths.AppTomlPath,
            paths.BundledConfigDirectory, "app.toml",
            """
version = 1

[app]
show_tray_icon = true
enable_hot_reload = true

[layout]
save_debounce_ms = 500

[theme]
current = "macos-glass"

[webview2]
max_web_widgets = 5
""");

        SeedFile(paths.PluginsPath,
            paths.BundledConfigDirectory, "plugins.json",
            """{"version":1,"enabled":["builtin"]}""");

        SeedFile(paths.LayoutPath,
            paths.BundledConfigDirectory, "layout.json", null);

        SeedWidgetSettings(paths, "clock-main", "core.clock", new JsonObject { ["showSeconds"] = true });
        SeedWidgetSettings(paths, "performance-main", "core.performance", new JsonObject { ["label"] = "System" });
        SeedWidgetSettings(paths, "launcher-main", "core.launcher", new JsonObject { ["items"] = "notepad|calc|explorer" });
        SeedWidgetSettings(paths, "weather-main", "core.weather", new JsonObject { ["location"] = "Shanghai", ["unit"] = "metric" });
        SeedWidgetSettings(paths, "calendar-main", "core.calendar", new JsonObject { ["weeks"] = 5 });

        SeedFile(Path.Combine(paths.ThemesDirectory, "macos-glass.json"),
            paths.BundledThemesDirectory, "macos-glass.json",
            """
{
  "color.background.card": "#CC20242C",
  "color.background.card.alt": "#CC2B3038",
  "color.text.primary": "#FFF7F8FA",
  "color.text.secondary": "#FFB8C0CC",
  "color.border.card": "#40FFFFFF",
  "color.accent": "#FF7AA2FF",
  "radius.card": "24",
  "shadow.card": "0",
  "font.family": "Segoe UI Variable Display"
}
""");

        SeedFile(Path.Combine(paths.ThemesDirectory, "minimal-solid.json"),
            paths.BundledThemesDirectory, "minimal-solid.json",
            """
{
  "color.background.card": "#F2F6F7F9",
  "color.background.card.alt": "#FFFFFFFF",
  "color.text.primary": "#FF15171A",
  "color.text.secondary": "#FF5D6673",
  "color.border.card": "#22000000",
  "color.accent": "#FF116D6E",
  "radius.card": "12",
  "shadow.card": "0",
  "font.family": "Segoe UI"
}
""");

        SeedWeatherPackage(paths);
        SeedPackages(paths);

        if (!File.Exists(paths.LayoutPath))
        {
            var layout = CreateDefaultLayout();
            var json = System.Text.Json.JsonSerializer.Serialize(layout, WidgetDeskJsonContext.Default.LayoutDocument);
            File.WriteAllText(paths.LayoutPath, json);
        }
    }

    private static void SeedFile(string userPath, string bundledDir, string fileName, string? inlineFallback)
    {
        if (File.Exists(userPath))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(userPath)!);
        var bundled = Path.Combine(bundledDir, fileName);
        if (File.Exists(bundled))
        {
            File.Copy(bundled, userPath, false);
            return;
        }

        if (inlineFallback is not null)
        {
            File.WriteAllText(userPath, inlineFallback);
        }
    }

    private static void SeedWidgetSettings(RuntimePaths paths, string instanceId, string widgetType, JsonObject settings)
    {
        var path = Path.Combine(paths.WidgetsDirectory, $"{instanceId}.json");
        if (File.Exists(path))
        {
            return;
        }

        var document = new WidgetSettingsDocument
        {
            InstanceId = instanceId,
            WidgetType = widgetType,
            Settings = settings
        };
        var json = System.Text.Json.JsonSerializer.Serialize(document, WidgetDeskJsonContext.Default.WidgetSettingsDocument);
        File.WriteAllText(path, json);
    }

    private static void SeedWeatherPackage(RuntimePaths paths)
    {
        var weatherDir = Path.Combine(paths.WebWidgetsDirectory, "weather-card");
        var distDir = Path.Combine(weatherDir, "dist");
        Directory.CreateDirectory(weatherDir);
        Directory.CreateDirectory(distDir);

        var bundledManifest = Path.Combine(paths.BundledWebWidgetsDirectory, "weather-card", "widget.json");
        var bundledIndex = Path.Combine(paths.BundledWebWidgetsDirectory, "weather-card", "dist", "index.html");

        var userManifest = Path.Combine(weatherDir, "widget.json");
        var userIndex = Path.Combine(distDir, "index.html");

        if (!File.Exists(userManifest))
        {
            if (File.Exists(bundledManifest))
            {
                File.Copy(bundledManifest, userManifest, false);
            }
            else
            {
                File.WriteAllText(userManifest, """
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
            }
        }

        if (!File.Exists(userIndex))
        {
            if (File.Exists(bundledIndex))
            {
                File.Copy(bundledIndex, userIndex, false);
            }
            else
            {
                File.WriteAllText(userIndex, """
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
        }
    }

    private static void SeedPackages(RuntimePaths paths)
    {
        if (!Directory.Exists(paths.BundledPackagesDirectory))
        {
            return;
        }

        foreach (var bundledPackageDir in Directory.EnumerateDirectories(paths.BundledPackagesDirectory))
        {
            var packageId = Path.GetFileName(bundledPackageDir);
            var userPackageDir = Path.Combine(paths.PackagesDirectory, packageId);
            if (Directory.Exists(userPackageDir))
            {
                continue;
            }

            CopyDirectory(bundledPackageDir, userPackageDir);
        }
    }

    private static void CopyDirectory(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDir, file);
            var target = Path.Combine(targetDir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (!File.Exists(target))
            {
                File.Copy(file, target, false);
            }
        }
    }

    private string BundledWebWidgetsDirectory => Path.Combine(BundledDefaultsDirectory, "widgets");

    private static LayoutDocument CreateDefaultLayout() => new()
    {
        Widgets =
        [
            DefaultLayoutItem("clock-main", "core.clock", "wpf", 80, 80, 320, 150, "Passive", "widgets/clock-main.json"),
            DefaultLayoutItem("performance-main", "core.performance", "wpf", 430, 80, 280, 180, "Passive", "widgets/performance-main.json"),
            DefaultLayoutItem("launcher-main", "core.launcher", "wpf", 80, 260, 320, 120, "Interactive", "widgets/launcher-main.json"),
            DefaultLayoutItem("weather-main", "core.weather", "webview2", 430, 290, 360, 220, "Passive", "widgets/weather-main.json"),
            DefaultLayoutItem("calendar-main", "core.calendar", "wpf", 820, 80, 360, 340, "Interactive", "widgets/calendar-main.json")
        ]
    };

    private static LayoutWidgetItem DefaultLayoutItem(
        string instanceId,
        string widgetType,
        string renderer,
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
            Bounds = bounds,
            SelectedSizePresetId = "medium",
            Placement = new WidgetPlacement { Anchor = "TopLeft", OffsetX = x, OffsetY = y },
            InteractionMode = interactionMode,
            SettingsRef = settingsRef
        };
    }
}
