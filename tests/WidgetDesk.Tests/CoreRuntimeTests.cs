using System.IO;
using System.Windows.Threading;
using WidgetDesk.App;

namespace WidgetDesk.Tests;

public sealed class CoreRuntimeTests
{
    [Fact]
    public async Task DataHub_MergesMatchingSubscriptionsAndPublishesSnapshots()
    {
        using var hub = new DataHub(action => action());
        var provider = new CountingProvider();
        hub.RegisterProvider(provider);

        var first = new TaskCompletionSource<DataSnapshot>();
        var second = new TaskCompletionSource<DataSnapshot>();

        using var sub1 = hub.Subscribe("test.value", new JsonObject { ["scope"] = "same" }, snapshot => first.TrySetResult(snapshot));
        using var sub2 = hub.Subscribe("test.value", new JsonObject { ["scope"] = "same" }, snapshot => second.TrySetResult(snapshot));

        await WaitUntilAsync(() => first.Task.IsCompleted && second.Task.IsCompleted);
        var firstSnapshot = await first.Task;

        Assert.Equal("test.value", firstSnapshot.Key);
        Assert.Equal(DataFreshness.Fresh, firstSnapshot.Freshness);
        Assert.Equal(1, provider.ReadCount);
        Assert.NotNull(hub.GetLatest("test.value"));
    }

    [Fact]
    public async Task DataHub_ReturnsStructuredErrorForMissingProvider()
    {
        using var hub = new DataHub(action => action());
        var result = new TaskCompletionSource<DataSnapshot>();

        using var subscription = hub.Subscribe("missing.value", new JsonObject(), snapshot => result.TrySetResult(snapshot));

        await WaitUntilAsync(() => result.Task.IsCompleted);
        var snapshot = await result.Task;

        Assert.Equal(DataFreshness.Error, snapshot.Freshness);
        Assert.Equal("ProviderUnavailable", snapshot.Error);
    }

    [Fact]
    public void PluginHost_RegistersBuiltInRuntimeCapabilities()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();

        host.RegisterBuiltIns(config);

        Assert.Contains("core.clock", host.WidgetRegistry.Keys);
        Assert.Contains("core.weather", host.WidgetRegistry.Keys);
        Assert.Contains("wpf", host.RendererRegistry.Keys);
        Assert.Contains("webview2", host.RendererRegistry.Keys);
        Assert.Contains(host.DataProviders, provider => provider.Keys.Contains("time.now"));
        Assert.NotEmpty(host.ActionRegistrars);
    }

    [Fact]
    public void ConfigStore_LoadsDefaultLayoutAndCanSwitchTheme()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var instances = config.LoadWidgetInstances(host.WidgetRegistry);
        config.SwitchTheme("minimal-solid");
        var theme = config.LoadTheme("minimal-solid");

        Assert.True(instances.Count >= 5);
        Assert.Contains(instances, widget => widget.WidgetType == "core.weather" && widget.Renderer == "webview2");
        Assert.Equal("minimal-solid", config.AppSettings.Theme);
        Assert.Equal("minimal-solid", theme.Id);
    }

    [Fact]
    public async Task WpfRenderer_UpdateSettingsCanRebuildWithoutLogicalParentCrash()
    {
        await RunOnStaThreadAsync(async () =>
        {
            using var temp = new TempWorkspace();
            using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
            var dataHub = new DataHub(action => action());
            dataHub.RegisterProvider(new WidgetDesk.App.TimeProvider());
            var actions = new ActionService();
            var theme = new ThemeEngine(config);
            var instance = new WidgetInstance
            {
                InstanceId = "clock-test",
                WidgetType = "core.clock",
                Renderer = "wpf",
                Bounds = new System.Windows.Rect(0, 0, 320, 150),
                InteractionMode = WidgetInteractionMode.Passive,
                Settings = new JsonObject { ["showSeconds"] = true }
            };
            var definition = new WidgetDefinition("core.clock", "Clock", "wpf", new System.Windows.Size(320, 150), WidgetInteractionMode.Passive, true, ["time.now"], ["data.time.read"]);
            var renderer = new ClockRenderer(new WidgetRuntimeContext(instance, definition, config, dataHub, theme, actions));

            await renderer.InitializeAsync();
            await renderer.UpdateSettingsAsync(new JsonObject { ["showSeconds"] = false });

            await renderer.DisposeAsync();
            dataHub.Dispose();
        });
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTimeOffset.Now.AddSeconds(3);
        while (!condition())
        {
            if (DateTimeOffset.Now > deadline)
            {
                throw new TimeoutException("Condition was not reached while pumping the dispatcher.");
            }

            await Task.Delay(10);
        }
    }

    private static Task RunOnStaThreadAsync(Func<Task> action)
    {
        var completion = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            try
            {
                action().GetAwaiter().GetResult();
                completion.SetResult();
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private sealed class CountingProvider : IDataProvider
    {
        public int ReadCount { get; private set; }
        public string Id => "test.provider";
        public IReadOnlyCollection<string> Keys { get; } = ["test.value"];
        public TimeSpan DefaultRefreshInterval => TimeSpan.FromMinutes(5);

        public Task<DataSnapshot> ReadAsync(string key, JsonObject parameters, CancellationToken cancellationToken)
        {
            ReadCount++;
            return Task.FromResult(new DataSnapshot(key, new { ok = true }, DateTimeOffset.Now, DataFreshness.Fresh, Id));
        }
    }

    private sealed class TempWorkspace : IDisposable
    {
        public TempWorkspace()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"widgetdesk-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, true);
            }
        }
    }
}
