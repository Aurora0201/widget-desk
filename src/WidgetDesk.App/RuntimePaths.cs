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
    public string PackagesDirectory => Path.Combine(UserDataDirectory, "packages");
    public string LayoutPath => Path.Combine(ConfigDirectory, "layout.json");
    public string AppTomlPath => Path.Combine(ConfigDirectory, "app.toml");
    public string PluginsPath => Path.Combine(ConfigDirectory, "plugins.json");

    public string BundledConfigDirectory => Path.Combine(BundledDefaultsDirectory, "config");
    public string BundledPackagesDirectory => Path.Combine(BundledDefaultsDirectory, "packages");

    /// <summary>Seeds missing user config files from bundled defaults directory, then falls back to inline defaults.</summary>
    public static void SeedFromBundledOrDefaults(RuntimePaths paths)
    {
        Directory.CreateDirectory(paths.ConfigDirectory);
        Directory.CreateDirectory(paths.WidgetsDirectory);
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
