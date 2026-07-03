using System.Text.Json;
using System.Windows.Threading;
using WidgetDesk.Core;

namespace WidgetDesk.App;

public sealed class WidgetRuntime : IDisposable
{
    private readonly ConfigStore _configStore;
    private readonly PluginHost _pluginHost;
    private readonly DataHub _dataHub;
    private readonly ThemeEngine _themeEngine;
    private readonly ActionService _actionService;
    private readonly Dictionary<string, WidgetWindow> _windows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, WidgetInstance> _instances = new(StringComparer.OrdinalIgnoreCase);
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
    }

    public bool IsEditMode => _isEditMode;

    public IReadOnlyList<WidgetInstance> CurrentWidgets =>
        _instances.Values.OrderBy(widget => widget.InstanceId).ToList();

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
        _configStore.ReloadLayoutFromDisk();
        var nextById = _configStore
            .LoadWidgetInstances(_pluginHost.WidgetRegistry)
            .ToDictionary(instance => instance.InstanceId, StringComparer.OrdinalIgnoreCase);

        var diff = LayoutDiffAnalyzer.Diff(ToSnapshots(_instances), ToSnapshots(nextById));
        if (!diff.HasChanges)
        {
            return;
        }

        foreach (var removed in diff.Removed)
        {
            CloseInstance(removed.InstanceId);
        }

        foreach (var changed in diff.RendererChanged)
        {
            CloseInstance(changed.InstanceId);
            await CreateOrReplaceAsync(nextById[changed.InstanceId]);
        }

        foreach (var added in diff.Added)
        {
            await CreateOrReplaceAsync(nextById[added.InstanceId]);
        }

        foreach (var changed in diff.BoundsChanged)
        {
            var instance = nextById[changed.InstanceId];
            if (_windows.TryGetValue(instance.InstanceId, out var window))
            {
                window.ApplyBounds(instance.Bounds);
            }

            _instances[instance.InstanceId] = instance;
        }

        foreach (var changed in diff.SettingsChanged)
        {
            var instance = nextById[changed.InstanceId];
            if (_windows.TryGetValue(instance.InstanceId, out var window))
            {
                await window.UpdateSettingsAsync(instance.Settings);
                await window.ApplyThemeAsync(ResolveTheme(instance));
            }

            _instances[instance.InstanceId] = instance;
        }

        foreach (var changed in diff.InteractionChanged)
        {
            var instance = nextById[changed.InstanceId];
            if (_windows.TryGetValue(instance.InstanceId, out var window))
            {
                window.UpdateInstance(instance);
                window.SetEditMode(_isEditMode);
            }

            _instances[instance.InstanceId] = instance;
        }
    }

    public async Task RestartAsync()
    {
        foreach (var id in _windows.Keys.ToList())
        {
            CloseInstance(id);
        }

        await StartAsync();
        SetEditMode(_isEditMode);
    }

    public async Task UpdateSettingsAsync(string instanceId, JsonObject settings)
    {
        if (_windows.TryGetValue(instanceId, out var window))
        {
            await window.UpdateSettingsAsync(settings);
        }

        if (_instances.TryGetValue(instanceId, out var instance))
        {
            instance.Settings = settings;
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
        foreach (var (instanceId, window) in _windows)
        {
            if (_instances.TryGetValue(instanceId, out var instance))
            {
                await window.ApplyThemeAsync(ResolveTheme(instance));
            }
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
        _instances[instance.InstanceId] = instance;
        await window.MountRendererAsync(renderer);
        await window.ApplyThemeAsync(ResolveTheme(instance));
        window.SetEditMode(_isEditMode);
        window.Show();
        instance.State = WidgetInstanceState.Running;
    }

    private ResolvedTheme ResolveTheme(WidgetInstance instance)
    {
        return string.IsNullOrWhiteSpace(instance.ThemeId)
            ? _themeEngine.Current
            : _configStore.LoadTheme(instance.ThemeId);
    }

    private void CloseInstance(string instanceId)
    {
        if (_windows.Remove(instanceId, out var window))
        {
            window.Close();
        }

        _instances.Remove(instanceId);
    }

    private static IReadOnlyDictionary<string, WidgetSnapshot> ToSnapshots(IReadOnlyDictionary<string, WidgetInstance> instances)
    {
        return instances.ToDictionary(
            pair => pair.Key,
            pair => ToSnapshot(pair.Value),
            StringComparer.OrdinalIgnoreCase);
    }

    private static WidgetSnapshot ToSnapshot(WidgetInstance instance)
    {
        return new WidgetSnapshot(
            instance.InstanceId,
            instance.WidgetType,
            instance.Renderer,
            Math.Round(instance.Bounds.X, 1),
            Math.Round(instance.Bounds.Y, 1),
            Math.Round(instance.Bounds.Width, 1),
            Math.Round(instance.Bounds.Height, 1),
            instance.Locked,
            instance.InteractionMode.ToString(),
            JsonSerializer.Serialize(new { instance.ThemeId, instance.Settings }));
    }

    public void Dispose()
    {
        foreach (var id in _windows.Keys.ToList())
        {
            CloseInstance(id);
        }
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
