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

        _host = new AppHost();
        try
        {
            await _host.StartAsync();

            if (e.Args.Contains("--smoke-reload-layout", StringComparer.OrdinalIgnoreCase))
            {
                await _host.ReloadLayoutAsync();
                await _host.WriteValidationReportAsync();
                Shutdown(0);
            }

            if (e.Args.Contains("--smoke-manager-crud", StringComparer.OrdinalIgnoreCase))
            {
                await RunSmokeManagerCrudAsync();
                Shutdown(0);
            }
        }
        catch (Exception ex)
        {
            await AppCrashLog.WriteAsync(ex);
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

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        base.OnExit(e);
    }
}