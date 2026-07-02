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
        }
        catch (Exception ex)
        {
            await AppCrashLog.WriteAsync(ex);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        base.OnExit(e);
    }
}
