using System.Diagnostics;
using System.Windows;

namespace WidgetDesk.App;

public sealed class PluginHost
{
    public Dictionary<string, WidgetDefinition> WidgetRegistry { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Func<WidgetRuntimeContext, IWidgetRenderer>> RendererRegistry { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<IDataProvider> DataProviders { get; } = [];
    public List<Action<ActionService>> ActionRegistrars { get; } = [];

    public void RegisterBuiltIns(ConfigStore configStore)
    {
        RegisterWidget(new WidgetDefinition("core.clock", "Clock", "wpf", new Size(320, 150), WidgetInteractionMode.Passive, true, ["time.now"], ["data.time.read"]));
        RegisterWidget(new WidgetDefinition("core.performance", "Performance", "wpf", new Size(280, 180), WidgetInteractionMode.Passive, true, ["system.performance"], ["data.system.cpu.read", "data.system.memory.read"]));
        RegisterWidget(new WidgetDefinition("core.launcher", "Launcher", "wpf", new Size(320, 120), WidgetInteractionMode.Interactive, true, ["launcher.apps"], ["data.launcher.apps.read", "action.launcher.open"]));
        RegisterWidget(new WidgetDefinition("core.weather", "Weather", "webview2", new Size(360, 220), WidgetInteractionMode.Passive, true, ["weather.current"], ["data.weather.read"]));
        RegisterWidget(new WidgetDefinition("core.calendar", "Calendar", "wpf", new Size(360, 340), WidgetInteractionMode.Interactive, true, ["calendar.month"], ["data.calendar.read"]));

        foreach (var manifest in configStore.LoadWebWidgetManifests())
        {
            if (!WidgetRegistry.ContainsKey(manifest.Id))
            {
                RegisterWidget(new WidgetDefinition(
                    manifest.Id,
                    manifest.Name,
                    manifest.Renderer,
                    new Size(manifest.DefaultSize.Width, manifest.DefaultSize.Height),
                    WidgetInteractionMode.Passive,
                    true,
                    manifest.Data,
                    manifest.Permissions));
            }
        }

        RendererRegistry["wpf"] = context => context.Instance.WidgetType switch
        {
            "core.clock" => new ClockRenderer(context),
            "core.performance" => new PerformanceRenderer(context),
            "core.launcher" => new LauncherRenderer(context),
            "core.calendar" => new CalendarRenderer(context),
            _ => new MissingWidgetRenderer(context)
        };
        RendererRegistry["webview2"] = context => new WebView2WidgetRenderer(context);

        DataProviders.Add(new TimeProvider());
        DataProviders.Add(new MockPerformanceProvider());
        DataProviders.Add(new MockWeatherProvider());
        DataProviders.Add(new CalendarProvider());
        DataProviders.Add(new LauncherProvider());

        ActionRegistrars.Add(actions =>
        {
            actions.Register("system.openUrl", parameters =>
            {
                var url = parameters.GetString("url");
                if (!string.IsNullOrWhiteSpace(url))
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }

                return Task.CompletedTask;
            });
            actions.Register("launcher.open", parameters =>
            {
                var appId = parameters.GetString("appId");
                var file = appId switch
                {
                    "calc" => "calc.exe",
                    "explorer" => "explorer.exe",
                    _ => "notepad.exe"
                };
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
                return Task.CompletedTask;
            });
            actions.Register("widget.refresh", _ => Task.CompletedTask);
            actions.Register("widget.close", _ => Task.CompletedTask);
            actions.Register("theme.switch", _ => Task.CompletedTask);
            actions.Register("layout.save", _ => Task.CompletedTask);
        });
    }

    private void RegisterWidget(WidgetDefinition definition)
    {
        WidgetRegistry[definition.Id] = definition;
    }
}
