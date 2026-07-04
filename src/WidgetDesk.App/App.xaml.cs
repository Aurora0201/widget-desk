using System.IO;
using System.Windows;

namespace WidgetDesk.App;

public partial class App : System.Windows.Application
{
    private AppHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var args = e.Args.Select(a => a.Trim()).ToArray();

        if (args.Contains("--reset-user-config", StringComparer.OrdinalIgnoreCase))
        {
            HandleResetUserConfig(args);
            return;
        }

        var userDataDir = ParseUserDataDir(args);
        _host = new AppHost(userDataDir);
        try
        {
            await _host.StartAsync();

            if (args.Contains("--smoke-reload-layout", StringComparer.OrdinalIgnoreCase))
            {
                await _host.ReloadLayoutAsync();
                await _host.WriteValidationReportAsync();
                Shutdown(0);
            }

            if (args.Contains("--smoke-manager-crud", StringComparer.OrdinalIgnoreCase))
            {
                await RunSmokeManagerCrudAsync();
                Shutdown(0);
            }

            if (args.Contains("--smoke-mvp-package", StringComparer.OrdinalIgnoreCase))
            {
                await RunSmokeMvpPackageAsync();
                Shutdown(0);
            }

            if (args.Contains("--show-manager", StringComparer.OrdinalIgnoreCase))
            {
                _host.ShowManager();
            }
        }
        catch (Exception ex)
        {
            await AppCrashLog.WriteAsync(ex);
            Shutdown(1);
        }
    }

    private static string? ParseUserDataDir(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals("--user-data-dir", StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }
        return null;
    }

    private void HandleResetUserConfig(string[] args)
    {
        try
        {
            var userDataDir = ParseUserDataDir(args)
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WidgetDesk");

            var fullPath = Path.GetFullPath(userDataDir);
            var dirName = Path.GetFileName(fullPath);

            // Safety check: only allow reset if the directory name contains "WidgetDesk"
            // or if it's under the system temp directory (for test scenarios).
            var isUnderTemp = fullPath.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase);
            var isWidgetDeskDir = dirName.IndexOf("WidgetDesk", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!isUnderTemp && !isWidgetDeskDir)
            {
                throw new InvalidOperationException(
                    $"Refusing to reset user config: directory '{fullPath}' does not contain 'WidgetDesk' in its name and is not under TEMP.");
            }

            if (Directory.Exists(fullPath))
            {
                Directory.Delete(fullPath, true);
            }

            // Re-seed defaults
            var paths = RuntimePaths.ForUserDataDirectory(fullPath);
            RuntimePaths.SeedFromBundledOrDefaults(paths);

            Shutdown(0);
        }
        catch (Exception ex)
        {
            _ = AppCrashLog.WriteAsync(ex);
            Shutdown(1);
        }
    }

    private async Task RunSmokeManagerCrudAsync()
    {
        // Back up the original layout.json so we can restore it after the smoke test.
        var configDir = _host!.ConfigDirectory;
        var layoutPath = System.IO.Path.Combine(configDir, "layout.json");
        string? layoutBackup = null;
        var preExistingSettings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var settingsDir = System.IO.Path.Combine(configDir, "widgets");

        if (File.Exists(layoutPath))
        {
            layoutBackup = await File.ReadAllTextAsync(layoutPath);
        }

        if (Directory.Exists(settingsDir))
        {
            foreach (var f in Directory.GetFiles(settingsDir))
            {
                preExistingSettings.Add(f);
            }
        }

        try
        {
            // 1. Add a widget instance
            var instanceId = await _host.AddWidgetInstanceAsync("core.clock", "wpf");
            if (string.IsNullOrWhiteSpace(instanceId))
                throw new InvalidOperationException("AddWidgetInstance returned empty ID");

            // 2. Disable it
            await _host.SetWidgetEnabledAsync(instanceId, false);

            // 3. Re-enable it
            await _host.SetWidgetEnabledAsync(instanceId, true);

            // 4. Update its position and interaction mode
            await _host.UpdateWidgetLayoutAsync(instanceId,
                new WidgetBounds { X = 200, Y = 200, Width = 400, Height = 200 },
                "Interactive", false);

            // 5. Reload layout from disk
            await _host.ReloadLayoutAsync();

            // 6. Remove the widget (cleanup)
            await _host.RemoveWidgetInstanceAsync(instanceId);

            // 7. Reload layout again after removal
            await _host.ReloadLayoutAsync();
        }
        finally
        {
            // Restore original layout.json so the user's config is not polluted.
            if (layoutBackup is not null)
            {
                await File.WriteAllTextAsync(layoutPath, layoutBackup);
            }

            // Remove any orphaned widget settings files created during the test.
            if (Directory.Exists(settingsDir))
            {
                foreach (var f in Directory.GetFiles(settingsDir))
                {
                    if (!preExistingSettings.Contains(f))
                    {
                        try { File.Delete(f); } catch { /* best effort cleanup */ }
                    }
                }
            }
        }
    }

    private async Task RunSmokeMvpPackageAsync()
    {
        var host = _host!;
        var dataDir = host.UserDataDirectory;
        var configDir = host.ConfigDirectory;

        // Verify we're using the user data directory, not AppContext.BaseDirectory
        if (string.IsNullOrWhiteSpace(dataDir))
            throw new InvalidOperationException("UserDataDirectory is empty");
        if (dataDir.Equals(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("UserDataDirectory must not be AppContext.BaseDirectory");

        // Verify directories exist
        if (!Directory.Exists(configDir))
            throw new InvalidOperationException($"Config directory does not exist: {configDir}");

        // Verify key config files exist
        AssertFileExists(System.IO.Path.Combine(configDir, "app.toml"), "app.toml");
        AssertFileExists(System.IO.Path.Combine(configDir, "layout.json"), "layout.json");
        AssertFileExists(System.IO.Path.Combine(configDir, "plugins.json"), "plugins.json");

        // Verify widget settings
        var widgetsDir = System.IO.Path.Combine(configDir, "widgets");
        AssertFileExists(System.IO.Path.Combine(widgetsDir, "clock-main.json"), "clock-main.json");
        AssertFileExists(System.IO.Path.Combine(widgetsDir, "weather-main.json"), "weather-main.json");
        AssertFileExists(System.IO.Path.Combine(widgetsDir, "performance-main.json"), "performance-main.json");
        AssertFileExists(System.IO.Path.Combine(widgetsDir, "launcher-main.json"), "launcher-main.json");
        AssertFileExists(System.IO.Path.Combine(widgetsDir, "calendar-main.json"), "calendar-main.json");

        // Verify package-local themes, manifests, and web assets
        var corePackageDir = System.IO.Path.Combine(dataDir, "packages", "widgetdesk-core");
        AssertFileExists(System.IO.Path.Combine(corePackageDir, "package.json"), "widgetdesk-core/package.json");
        AssertFileExists(System.IO.Path.Combine(corePackageDir, "themes", "macos-glass.json"), "widgetdesk-core/themes/macos-glass.json");
        AssertFileExists(System.IO.Path.Combine(corePackageDir, "themes", "minimal-solid.json"), "widgetdesk-core/themes/minimal-solid.json");
        AssertFileExists(System.IO.Path.Combine(corePackageDir, "widgets", "weather.json"), "widgetdesk-core/widgets/weather.json");
        AssertFileExists(System.IO.Path.Combine(corePackageDir, "web", "weather-card", "index.html"), "widgetdesk-core/web/weather-card/index.html");

        if (Directory.Exists(System.IO.Path.Combine(dataDir, "themes")))
            throw new InvalidOperationException("Legacy top-level themes directory should not be seeded");
        if (Directory.Exists(System.IO.Path.Combine(dataDir, "widgets")))
            throw new InvalidOperationException("Legacy top-level web widgets directory should not be seeded");

        // Verify runtime can start and reload
        await host.ReloadLayoutAsync();

        // Verify CRUD flow
        var instanceId = await host.AddWidgetInstanceAsync("core.clock", "wpf");
        await host.SetWidgetEnabledAsync(instanceId, false);
        await host.SetWidgetEnabledAsync(instanceId, true);
        await host.UpdateWidgetLayoutAsync(instanceId,
            new WidgetBounds { X = 200, Y = 200, Width = 400, Height = 200 },
            "Interactive", false);
        await host.ReloadLayoutAsync();
        await host.RemoveWidgetInstanceAsync(instanceId);
        await host.ReloadLayoutAsync();
    }

    private static void AssertFileExists(string path, string label)
    {
        if (!File.Exists(path))
            throw new InvalidOperationException($"Required file missing: {label} ({path})");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        base.OnExit(e);
    }
}
