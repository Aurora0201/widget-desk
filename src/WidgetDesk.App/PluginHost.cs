using System.Diagnostics;
using System.Windows;
using WidgetDesk.Sdk;

namespace WidgetDesk.App;

public sealed class PluginHost
{
    public Dictionary<string, WidgetDefinition> WidgetRegistry { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Func<WidgetRuntimeContext, IWidgetRenderer>> RendererRegistry { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Func<WidgetRuntimeContext, IWidgetRenderer>> NativeImplementationRegistry { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<PackageLoadDiagnostic> NativePackageDiagnostics { get; } = [];
    public List<IDataProvider> DataProviders { get; } = [];
    public List<Action<ActionService>> ActionRegistrars { get; } = [];

    private static readonly Lazy<WidgetDefinition[]> FallbackDefinitions = new(() =>
    [
        new WidgetDefinition { Id = "core.clock", Name = "Clock", DefaultRenderer = "wpf", DefaultSize = new Size(320, 150), DefaultInteractionMode = WidgetInteractionMode.Passive, CanResize = true, RequiredDataKeys = ["time.now"], Permissions = ["data.time.read"] },
        new WidgetDefinition { Id = "core.performance", Name = "Performance", DefaultRenderer = "wpf", DefaultSize = new Size(280, 180), DefaultInteractionMode = WidgetInteractionMode.Passive, CanResize = true, RequiredDataKeys = ["system.performance"], Permissions = ["data.system.cpu.read", "data.system.memory.read"] },
        new WidgetDefinition { Id = "core.launcher", Name = "Launcher", DefaultRenderer = "wpf", DefaultSize = new Size(320, 120), DefaultInteractionMode = WidgetInteractionMode.Interactive, CanResize = true, RequiredDataKeys = ["launcher.apps"], Permissions = ["data.launcher.apps.read", "action.launcher.open"] },
        new WidgetDefinition { Id = "core.weather", Name = "Weather", DefaultRenderer = "webview2", DefaultSize = new Size(360, 220), DefaultInteractionMode = WidgetInteractionMode.Passive, CanResize = true, RequiredDataKeys = ["weather.current"], Permissions = ["data.weather.read"] },
        new WidgetDefinition { Id = "core.calendar", Name = "Calendar", DefaultRenderer = "wpf", DefaultSize = new Size(360, 340), DefaultInteractionMode = WidgetInteractionMode.Interactive, CanResize = true, RequiredDataKeys = ["calendar.month"], Permissions = ["data.calendar.read"] }
    ]);

    public void RegisterBuiltIns(ConfigStore configStore)
    {
        var catalog = configStore.LoadPackageCatalog();
        var hasSystemPackage = catalog.Packages.ContainsKey("widgetdesk-core");

        if (hasSystemPackage)
        {
            // Primary path: register widget definitions from package manifests.
            foreach (var def in catalog.WidgetDefinitions.Values)
            {
                var size = def.SizePresets
                    .Where(p => string.Equals(p.Id, def.DefaultSizePresetId, StringComparison.OrdinalIgnoreCase))
                    .Select(p => new Size(p.Width, p.Height))
                    .FirstOrDefault();

                RegisterWidget(new WidgetDefinition
                {
                    Id = def.WidgetType,
                    Name = def.DisplayName,
                    PackageId = def.PackageId,
                    CategoryId = def.CategoryId,
                    Description = def.Description,
                    DefaultRenderer = def.Renderer switch
                    {
                        "native" => "wpf",
                        _ => def.Renderer
                    },
                    ImplementationRef = def.ImplementationRef,
                    DefaultSize = size != default ? size : new Size(320, 180),
                    DefaultInteractionMode = WidgetInteractionMode.Passive,
                    CanResize = true,
                    DefaultSizePresetId = def.DefaultSizePresetId,
                    DefaultThemeId = def.DefaultThemeId,
                    SizePresets = def.SizePresets
                        .Select(p => new WidgetSizePreset(p.Id, p.DisplayName, p.Width, p.Height, p.Description))
                        .ToList(),
                    RequiredDataKeys = def.RequiredDataKeys,
                    Permissions = def.Permissions
                });
            }
        }

        // Compatibility fallback: ensure at least basic definitions exist.
        if (!WidgetRegistry.ContainsKey("core.clock"))
        {
            foreach (var fallback in FallbackDefinitions.Value)
            {
                RegisterWidget(fallback);
            }
        }

        // Register built-in native renderers by implementationRef (primary resolution path).
        NativeImplementationRegistry["builtin:WidgetDesk.ClockRenderer"] = context => new ClockRenderer(context);
        NativeImplementationRegistry["builtin:WidgetDesk.PerformanceRenderer"] = context => new PerformanceRenderer(context);
        NativeImplementationRegistry["builtin:WidgetDesk.LauncherRenderer"] = context => new LauncherRenderer(context);
        NativeImplementationRegistry["builtin:WidgetDesk.CalendarRenderer"] = context => new CalendarRenderer(context);

        // Primary path: resolve native renderers through implementationRef from widget definition.
        // WidgetType-based switch is kept as a named compatibility fallback only.
        RendererRegistry["native"] = context => ResolveNativeRenderer(context);
        RendererRegistry["wpf"] = context => ResolveNativeRenderer(context);
        RendererRegistry["webview2"] = context => new WebView2WidgetRenderer(context);

        // Data providers (unchanged).
        DataProviders.Add(new TimeProvider());
        DataProviders.Add(new MockPerformanceProvider());
        DataProviders.Add(new MockWeatherProvider());
        DataProviders.Add(new CalendarProvider());
        DataProviders.Add(new LauncherProvider());

        // Action registrars (unchanged).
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

    private IWidgetRenderer ResolveNativeRenderer(WidgetRuntimeContext context)
    {
        // Primary path: implementationRef from widget definition.
        if (context.Definition is not null &&
            !string.IsNullOrWhiteSpace(context.Definition.ImplementationRef))
        {
            if (NativeImplementationRegistry.TryGetValue(context.Definition.ImplementationRef, out var factory))
            {
                return factory(context);
            }

            // Unknown native implementationRef: controlled missing-widget state, not a crash.
            return new MissingWidgetRenderer(context);
        }

        // Compatibility fallback: widgetType-based switch for definitions without implementationRef
        // (e.g. FallbackDefinitions or legacy layout entries).
        return context.Instance.WidgetType switch
        {
            "core.clock" => new ClockRenderer(context),
            "core.performance" => new PerformanceRenderer(context),
            "core.launcher" => new LauncherRenderer(context),
            "core.calendar" => new CalendarRenderer(context),
            _ => new MissingWidgetRenderer(context)
        };
    }

    private void RegisterWidget(WidgetDefinition definition)
    {
        WidgetRegistry[definition.Id] = definition;
    }
}
