using System.Windows;
using System.Windows.Threading;

namespace WidgetDesk.App;

public sealed class WidgetRuntime : IDisposable
{
    private readonly ConfigStore _configStore;
    private readonly PluginHost _pluginHost;
    private readonly DataHub _dataHub;
    private readonly ThemeEngine _themeEngine;
    private readonly ActionService _actionService;
    private readonly Dictionary<string, WidgetWindow> _windows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dispatcher _dispatcher;
    private bool _isEditMode;

    public WidgetRuntime(
        ConfigStore configStore,
        PluginHost pluginHost,
        DataHub dataHub,
        ThemeEngine themeEngine,
        ActionService actionService,
        Dispatcher dispatcher)
    {
        _configStore = configStore;
        _pluginHost = pluginHost;
        _dataHub = dataHub;
        _themeEngine = themeEngine;
        _actionService = actionService;
        _dispatcher = dispatcher;
    }

    public bool IsEditMode => _isEditMode;

    public async Task StartAsync()
    {
        var instances = _configStore.LoadWidgetInstances(_pluginHost.WidgetRegistry);
        foreach (var instance in instances)
        {
            await CreateOrReplaceAsync(instance);
        }
    }

    public async Task ReloadLayoutAsync()
    {
        var nextInstances = _configStore.LoadWidgetInstances(_pluginHost.WidgetRegistry);
        var nextIds = nextInstances.Select(instance => instance.InstanceId).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var id in _windows.Keys.Where(id => !nextIds.Contains(id)).ToList())
        {
            _windows[id].Close();
            _windows.Remove(id);
        }

        foreach (var instance in nextInstances)
        {
            if (_windows.TryGetValue(instance.InstanceId, out var window))
            {
                window.Left = instance.Bounds.X;
                window.Top = instance.Bounds.Y;
                window.Width = instance.Bounds.Width;
                window.Height = instance.Bounds.Height;
                await window.UpdateSettingsAsync(instance.Settings);
                window.SetEditMode(_isEditMode);
            }
            else
            {
                await CreateOrReplaceAsync(instance);
            }
        }
    }

    public async Task RestartAsync()
    {
        foreach (var window in _windows.Values)
        {
            window.Close();
        }

        _windows.Clear();
        await StartAsync();
        SetEditMode(_isEditMode);
    }

    public async Task UpdateSettingsAsync(string instanceId, JsonObject settings)
    {
        if (_windows.TryGetValue(instanceId, out var window))
        {
            await window.UpdateSettingsAsync(settings);
        }
    }

    public void ToggleEditMode()
    {
        SetEditMode(!_isEditMode);
    }

    public void SetEditMode(bool isEditMode)
    {
        _isEditMode = isEditMode;
        foreach (var window in _windows.Values)
        {
            window.SetEditMode(isEditMode);
        }
    }

    public async Task ApplyThemeAsync(ResolvedTheme theme)
    {
        foreach (var window in _windows.Values)
        {
            await window.ApplyThemeAsync(theme);
        }
    }

    private async Task CreateOrReplaceAsync(WidgetInstance instance)
    {
        instance.State = WidgetInstanceState.Creating;

        _pluginHost.WidgetRegistry.TryGetValue(instance.WidgetType, out var definition);
        if (definition is null)
        {
            instance.Renderer = "wpf";
        }

        if (!_pluginHost.RendererRegistry.TryGetValue(instance.Renderer, out var rendererFactory))
        {
            rendererFactory = context => new MissingWidgetRenderer(context);
        }

        var context = new WidgetRuntimeContext(instance, definition, _configStore, _dataHub, _themeEngine, _actionService);
        var renderer = rendererFactory(context);
        var window = new WidgetWindow(instance, _configStore.UpdateBounds);
        _windows[instance.InstanceId] = window;
        await window.MountRendererAsync(renderer);
        await window.ApplyThemeAsync(_themeEngine.Current);
        window.SetEditMode(_isEditMode);
        window.Show();
        instance.State = WidgetInstanceState.Running;
    }

    public void Dispose()
    {
        foreach (var window in _windows.Values)
        {
            window.Close();
        }

        _windows.Clear();
    }
}

public sealed class IdleCpuSampler
{
    public async Task<string> MeasureAsync()
    {
        var process = System.Diagnostics.Process.GetCurrentProcess();
        var startCpu = process.TotalProcessorTime;
        var start = DateTime.UtcNow;
        await Task.Delay(1500);
        process.Refresh();
        var cpuMs = (process.TotalProcessorTime - startCpu).TotalMilliseconds;
        var wallMs = (DateTime.UtcNow - start).TotalMilliseconds;
        var percentage = cpuMs / Environment.ProcessorCount / wallMs * 100;
        return $"{percentage:0.00}%";
    }
}
