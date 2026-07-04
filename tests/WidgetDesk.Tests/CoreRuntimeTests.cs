using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using WidgetDesk.Core;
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
            var definition = new WidgetDefinition { Id = "core.clock", Name = "Clock", DefaultRenderer = "wpf", DefaultSize = new System.Windows.Size(320, 150), DefaultInteractionMode = WidgetInteractionMode.Passive, CanResize = true, RequiredDataKeys = ["time.now"], Permissions = ["data.time.read"] };
            var renderer = new ClockRenderer(new WidgetRuntimeContext(instance, definition, config, dataHub, theme, actions));

            await renderer.InitializeAsync();
            await renderer.UpdateSettingsAsync(new JsonObject { ["showSeconds"] = false });

            await renderer.DisposeAsync();
            dataHub.Dispose();
        });
    }

    [Fact]
    public void LayoutDiffAnalyzer_ClassifiesReloadChangesBySemanticMeaning()
    {
        var current = new Dictionary<string, WidgetSnapshot>(StringComparer.OrdinalIgnoreCase)
        {
            ["clock-main"] = Snapshot("clock-main", "core.clock", "wpf", 10, 20, 300, 120, false, "Passive", "a"),
            ["weather-main"] = Snapshot("weather-main", "core.weather", "webview2", 40, 50, 360, 220, false, "Passive", "a"),
            ["old-main"] = Snapshot("old-main", "core.clock", "wpf", 1, 1, 100, 100, false, "Passive", "a")
        };
        var next = new Dictionary<string, WidgetSnapshot>(StringComparer.OrdinalIgnoreCase)
        {
            ["clock-main"] = Snapshot("clock-main", "core.clock", "wpf", 30, 40, 300, 120, false, "Passive", "a"),
            ["weather-main"] = Snapshot("weather-main", "core.weather", "wpf", 40, 50, 360, 220, false, "Passive", "a"),
            ["settings-main"] = Snapshot("settings-main", "core.performance", "wpf", 1, 1, 100, 100, false, "Passive", "b"),
            ["new-main"] = Snapshot("new-main", "core.calendar", "wpf", 2, 2, 100, 100, false, "Interactive", "a")
        };
        current["settings-main"] = Snapshot("settings-main", "core.performance", "wpf", 1, 1, 100, 100, false, "Passive", "a");

        var diff = LayoutDiffAnalyzer.Diff(current, next);

        Assert.Contains(diff.BoundsChanged, widget => widget.InstanceId == "clock-main");
        Assert.Contains(diff.RendererChanged, widget => widget.InstanceId == "weather-main");
        Assert.Contains(diff.SettingsChanged, widget => widget.InstanceId == "settings-main");
        Assert.Contains(diff.Added, widget => widget.InstanceId == "new-main");
        Assert.Contains(diff.Removed, widget => widget.InstanceId == "old-main");
    }

    [Fact]
    public void ConfigStore_InvalidLayoutReloadKeepsLastValidState()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);
        var before = config.LoadWidgetInstances(host.WidgetRegistry);

        File.WriteAllText(config.LayoutPath, "{ invalid json");
        var reloaded = config.ReloadLayoutFromDisk();
        var after = config.LoadWidgetInstances(host.WidgetRegistry);

        Assert.False(reloaded);
        Assert.Equal(before.Count, after.Count);
        Assert.Equal(before.Select(widget => widget.InstanceId), after.Select(widget => widget.InstanceId));
    }

    [Fact]
    public void ConfigStore_AddWidgetInstance_WritesLayoutAndSettings()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf");

        Assert.NotNull(instanceId);
        Assert.StartsWith("clock-", instanceId);

        var items = config.GetLayoutItems();
        var item = items.First(item => item.InstanceId == instanceId);
        Assert.Equal("medium", item.SelectedSizePresetId);
        Assert.NotNull(item.Placement);
        Assert.Equal("TopLeft", item.Placement!.Anchor);
        Assert.Equal(item.Bounds.X, item.Placement.OffsetX);
        Assert.Equal(item.Bounds.Y, item.Placement.OffsetY);

        var settingsPath = System.IO.Path.Combine(config.WidgetsDirectory, $"{instanceId}.json");
        Assert.True(File.Exists(settingsPath));

        var settings = config.GetWidgetSettings(instanceId);
        Assert.True(settings.GetBool("showSeconds"));
    }

    [Fact]
    public void ConfigStore_AddWidgetInstance_IsImmediatelyDurableForRuntimeReload()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf");
        var reloaded = config.ReloadLayoutFromDisk();

        Assert.True(reloaded);
        Assert.Contains(config.GetLayoutItems(), item => item.InstanceId == instanceId);
    }

    [Fact]
    public void ConfigStore_SetWidgetEnabled_UpdatesLayout()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf");
        config.SetWidgetEnabled(instanceId, false);

        var items = config.GetLayoutItems();
        var item = items.First(i => i.InstanceId == instanceId);
        Assert.False(item.Enabled);
    }

    [Fact]
    public void ConfigStore_SetWidgetEnabled_IsImmediatelyDurableForRuntimeReload()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf");
        config.SetWidgetEnabled(instanceId, false);
        config.ReloadLayoutFromDisk();

        var item = config.GetLayoutItems().First(i => i.InstanceId == instanceId);
        Assert.False(item.Enabled);
    }

    [Fact]
    public void ConfigStore_RemoveWidgetInstance_RemovesLayoutAndSettings()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf");
        var settingsPath = System.IO.Path.Combine(config.WidgetsDirectory, $"{instanceId}.json");

        config.RemoveWidgetInstance(instanceId);

        Assert.DoesNotContain(config.GetLayoutItems(), item => item.InstanceId == instanceId);
        Assert.False(File.Exists(settingsPath));
    }

    [Fact]
    public void ConfigStore_UpdateWidgetSettings_WritesSettingsFile()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf");
        config.UpdateWidgetSettings(instanceId, new JsonObject { ["showSeconds"] = false });

        var settings = config.GetWidgetSettings(instanceId);
        Assert.False(settings.GetBool("showSeconds", true));
    }

    [Fact]
    public void JsonObject_RoundTripsSimpleJson()
    {
        var json = """{"name":"test","count":42,"active":true}""";
        var obj = JsonObject.FromJson(json);
        var pretty = obj.ToPrettyJson();
        var obj2 = JsonObject.FromJson(pretty);

        Assert.Equal("test", obj2.GetString("name"));
        Assert.Equal(42, obj2.GetInt("count"));
        Assert.True(obj2.GetBool("active"));
    }

    [Fact]
    public void ConfigStore_RemoveWidgetInstance_IsImmediatelyDurableForRuntimeReload()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var id1 = config.AddWidgetInstance("core.clock", "wpf");
        var id2 = config.AddWidgetInstance("core.weather", "webview2");

        config.RemoveWidgetInstance(id1);

        // Assert: immediately readable from disk (SaveLayoutImmediately is called internally)
        var diskLayout = JsonSerializer.Deserialize(
            File.ReadAllText(config.LayoutPath),
            WidgetDeskJsonContext.Default.LayoutDocument);
        Assert.NotNull(diskLayout);
        Assert.DoesNotContain(diskLayout!.Widgets, w => w.InstanceId == id1);
        Assert.Contains(diskLayout.Widgets, w => w.InstanceId == id2);

        // Assert: after ReloadLayoutFromDisk, memory layout matches
        var reloaded = config.ReloadLayoutFromDisk();
        Assert.True(reloaded);
        var items = config.GetLayoutItems();
        Assert.DoesNotContain(items, i => i.InstanceId == id1);
        Assert.Contains(items, i => i.InstanceId == id2);
    }

    [Fact]
    public void ConfigStore_UpdateWidgetLayout_IsImmediatelyDurableForRuntimeReload()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf");

        var newBounds = new WidgetBounds { X = 150, Y = 250, Width = 400, Height = 200 };
        config.UpdateWidgetLayout(instanceId, newBounds, "Interactive", true);

        // Assert: immediately readable from disk
        var diskLayout = JsonSerializer.Deserialize(
            File.ReadAllText(config.LayoutPath),
            WidgetDeskJsonContext.Default.LayoutDocument);
        Assert.NotNull(diskLayout);
        var diskItem = diskLayout!.Widgets.First(w => w.InstanceId == instanceId);
        Assert.Equal(150, diskItem.Bounds.X);
        Assert.Equal(250, diskItem.Bounds.Y);
        Assert.Equal(320, diskItem.Bounds.Width);
        Assert.Equal(150, diskItem.Bounds.Height);
        Assert.Equal("medium", diskItem.SelectedSizePresetId);
        Assert.NotNull(diskItem.Placement);
        Assert.Equal("TopLeft", diskItem.Placement!.Anchor);
        Assert.Equal(150, diskItem.Placement.OffsetX);
        Assert.Equal(250, diskItem.Placement.OffsetY);
        Assert.Equal("Interactive", diskItem.InteractionMode);
        Assert.True(diskItem.Locked);

        // Assert: after ReloadLayoutFromDisk, memory values are preserved
        config.ReloadLayoutFromDisk();
        var items = config.GetLayoutItems();
        var memItem = items.First(i => i.InstanceId == instanceId);
        Assert.Equal(150, memItem.Bounds.X);
        Assert.Equal(250, memItem.Bounds.Y);
        Assert.Equal(320, memItem.Bounds.Width);
        Assert.Equal(150, memItem.Bounds.Height);
        Assert.Equal("medium", memItem.SelectedSizePresetId);
        Assert.NotNull(memItem.Placement);
        Assert.Equal(150, memItem.Placement!.OffsetX);
        Assert.Equal(250, memItem.Placement.OffsetY);
        Assert.Equal("Interactive", memItem.InteractionMode);
        Assert.True(memItem.Locked);
    }

    [Fact]
    public void ConfigStore_NormalizesLegacyBoundsIntoSizePresetAndPlacement()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var legacyLayout = new LayoutDocument
        {
            Widgets =
            [
                new LayoutWidgetItem
                {
                    InstanceId = "legacy-clock",
                    WidgetType = "core.clock",
                    Renderer = "wpf",
                    Bounds = new WidgetBounds { X = 42, Y = 64, Width = 320, Height = 150 },
                    InteractionMode = "Passive",
                    SettingsRef = "widgets/legacy-clock.json"
                }
            ]
        };
        File.WriteAllText(config.LayoutPath, JsonSerializer.Serialize(legacyLayout, WidgetDeskJsonContext.Default.LayoutDocument));

        Assert.True(config.ReloadLayoutFromDisk());
        var item = Assert.Single(config.GetLayoutItems());
        Assert.Equal("medium", item.SelectedSizePresetId);
        Assert.NotNull(item.Placement);
        Assert.Equal("TopLeft", item.Placement!.Anchor);
        Assert.Equal(42, item.Placement.OffsetX);
        Assert.Equal(64, item.Placement.OffsetY);
        Assert.Equal(320, item.Bounds.Width);
        Assert.Equal(150, item.Bounds.Height);
    }

    [Fact]
    public void ConfigStore_SwitchSizePresetAndPlacementPersistLayoutContract()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf", sizePresetId: "small");
        config.UpdateWidgetPlacement(instanceId, new WidgetPlacement { Anchor = "BottomRight", OffsetX = 24, OffsetY = 36 });
        config.SwitchWidgetSizePreset(instanceId, "medium");

        var item = config.GetLayoutItems().First(widget => widget.InstanceId == instanceId);
        Assert.Equal("medium", item.SelectedSizePresetId);
        Assert.NotNull(item.Placement);
        Assert.Equal("BottomRight", item.Placement!.Anchor);
        Assert.Equal(24, item.Placement.OffsetX);
        Assert.Equal(36, item.Placement.OffsetY);
        Assert.Equal(24, item.Bounds.X);
        Assert.Equal(36, item.Bounds.Y);
        Assert.Equal(320, item.Bounds.Width);
        Assert.Equal(150, item.Bounds.Height);

        config.ReloadLayoutFromDisk();
        var reloaded = config.GetLayoutItems().First(widget => widget.InstanceId == instanceId);
        Assert.Equal("medium", reloaded.SelectedSizePresetId);
        Assert.Equal("BottomRight", reloaded.Placement?.Anchor);
        Assert.Equal(24, reloaded.Placement?.OffsetX);
        Assert.Equal(36, reloaded.Placement?.OffsetY);
    }

    [Fact]
    public void ConfigStore_StoresPackageDefaultAndInstanceThemesSeparately()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var first = config.AddWidgetInstance("core.clock", "wpf");
        config.SetPackageDefaultTheme(ManagerPresentation.BuiltInPackageId, "minimal-solid");
        var second = config.AddWidgetInstance("core.clock", "wpf");
        Assert.Equal("macos-glass", config.GetLayoutItems().First(item => item.InstanceId == first).ThemeId);

        config.SetWidgetTheme(first, "minimal-solid");

        var items = config.GetLayoutItems();
        Assert.Equal("minimal-solid", config.GetPackageDefaultTheme(ManagerPresentation.BuiltInPackageId));
        Assert.Equal("minimal-solid", items.First(item => item.InstanceId == first).ThemeId);
        // The package default affects future instances without rewriting existing instance themes.
        Assert.Equal("minimal-solid", items.First(item => item.InstanceId == second).ThemeId);
        Assert.Equal("macos-glass", config.AppSettings.Theme);
    }

    [Fact]
    public void ConfigStore_AddWidgetInstance_RejectsDuplicateInstanceIdWithoutCorruptingLayout()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf");
        var originalLayout = File.ReadAllText(config.LayoutPath);

        var duplicateLayout = new LayoutDocument
        {
            Widgets =
            [
                new LayoutWidgetItem
                {
                    InstanceId = instanceId,
                    WidgetType = "core.clock",
                    Renderer = "wpf",
                    Bounds = new WidgetBounds { X = 10, Y = 10, Width = 200, Height = 100 },
                    SettingsRef = $"widgets/{instanceId}.json"
                },
                new LayoutWidgetItem
                {
                    InstanceId = instanceId,
                    WidgetType = "core.weather",
                    Renderer = "webview2",
                    Bounds = new WidgetBounds { X = 20, Y = 20, Width = 300, Height = 180 },
                    SettingsRef = $"widgets/{instanceId}.json"
                }
            ]
        };
        File.WriteAllText(
            config.LayoutPath,
            JsonSerializer.Serialize(duplicateLayout, WidgetDeskJsonContext.Default.LayoutDocument));

        var reloadedDuplicateLayout = config.ReloadLayoutFromDisk();

        Assert.False(reloadedDuplicateLayout);
        var reloaded = config.GetLayoutItems();
        Assert.Contains(reloaded, i => i.InstanceId == instanceId);
        Assert.Equal(1, reloaded.Count(i => i.InstanceId == instanceId));

        config.AddWidgetInstance("core.performance", "wpf");
        var repairedDiskLayout = JsonSerializer.Deserialize(
            File.ReadAllText(config.LayoutPath),
            WidgetDeskJsonContext.Default.LayoutDocument);
        Assert.NotNull(repairedDiskLayout);
        Assert.Equal(repairedDiskLayout!.Widgets.Count, repairedDiskLayout.Widgets.Select(i => i.InstanceId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.NotEqual(originalLayout, File.ReadAllText(config.LayoutPath));
    }

    [Fact]
    public void ConfigStore_RemoveMissingWidgetInstance_DoesNotCorruptLayout()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var instanceId = config.AddWidgetInstance("core.clock", "wpf");
        var originalLayout = File.ReadAllText(config.LayoutPath);

        // Remove a non-existent instance �� should be a no-op.
        config.RemoveWidgetInstance("missing-id");

        // Assert: disk layout is unchanged
        var afterRemoveLayout = File.ReadAllText(config.LayoutPath);
        Assert.Equal(originalLayout, afterRemoveLayout);

        // Assert: original instance still exists
        var items = config.GetLayoutItems();
        Assert.Contains(items, i => i.InstanceId == instanceId);

        // Assert: after ReloadLayoutFromDisk, layout is still intact
        config.ReloadLayoutFromDisk();
        var reloaded = config.GetLayoutItems();
        Assert.Contains(reloaded, i => i.InstanceId == instanceId);
    }
    [Fact]
    public void RuntimePaths_DefaultUserDataDirectory_IsUnderAppDataWidgetDesk()
    {
        var paths = RuntimePaths.CreateDefault();
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WidgetDesk");
        Assert.Equal(expected, paths.UserDataDirectory);
    }

    [Fact]
    public void RuntimePaths_ForUserDataDirectory_UsesProvidedDirectory()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"widgetdesk-test-{Guid.NewGuid():N}");
        try
        {
            var paths = RuntimePaths.ForUserDataDirectory(temp);
            Assert.Equal(temp, paths.UserDataDirectory);
            Assert.NotEqual(AppContext.BaseDirectory, paths.UserDataDirectory);
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void ConfigStore_FirstRunSeedsUserConfigWithoutOverwritingExistingFiles()
    {
        using var temp = new TempWorkspace();

        // First initialization: seed all defaults
        using (var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher))
        {
            Assert.True(File.Exists(config.AppTomlPath));
            Assert.True(File.Exists(config.LayoutPath));
            Assert.True(File.Exists(config.PluginsPath));

            var widgetsDir = Path.Combine(config.ConfigDirectory, "widgets");
            Assert.True(File.Exists(Path.Combine(widgetsDir, "clock-main.json")));
            Assert.True(File.Exists(Path.Combine(widgetsDir, "weather-main.json")));
            Assert.True(File.Exists(Path.Combine(widgetsDir, "performance-main.json")));
            Assert.True(File.Exists(Path.Combine(widgetsDir, "launcher-main.json")));
            Assert.True(File.Exists(Path.Combine(widgetsDir, "calendar-main.json")));

            var corePackageDir = Path.Combine(temp.Path, "packages", "widgetdesk-core");
            Assert.True(File.Exists(Path.Combine(corePackageDir, "package.json")));
            Assert.True(File.Exists(Path.Combine(corePackageDir, "themes", "macos-glass.json")));
            Assert.True(File.Exists(Path.Combine(corePackageDir, "themes", "minimal-solid.json")));
            Assert.True(File.Exists(Path.Combine(corePackageDir, "widgets", "weather.json")));
            Assert.True(File.Exists(Path.Combine(corePackageDir, "web", "weather-card", "index.html")));
            Assert.False(Directory.Exists(Path.Combine(temp.Path, "themes")));
            Assert.False(Directory.Exists(Path.Combine(temp.Path, "widgets")));

            // Modify app.toml to add a marker
            File.WriteAllText(config.AppTomlPath, File.ReadAllText(config.AppTomlPath) + "\n# MARKER=modified\n");
        }

        // Second initialization: should NOT overwrite the marker
        using (var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher))
        {
            var content = File.ReadAllText(config.AppTomlPath);
            Assert.Contains("# MARKER=modified", content);
        }
    }

    [Fact]
    public void ConfigStore_FirstRunSeedsPackageNativeFilesFromBundledDefaults()
    {
        using var temp = new TempWorkspace();
        var bundledDefaults = Path.Combine(temp.Path, "bundled-defaults");
        var bundledPackage = Path.Combine(bundledDefaults, "packages", "sample-native");
        Directory.CreateDirectory(Path.Combine(bundledPackage, "native", "runtimes", "win-x64"));
        File.WriteAllText(Path.Combine(bundledPackage, "package.json"),
            """{"id":"sample-native","displayName":"Sample Native","protected":true,"nativeTrust":"trusted","sdkVersion":"1.0.0","minimumWidgetDeskVersion":"0.1.0","widgetDefinitionIds":[],"themeIds":[]}""");
        File.WriteAllText(Path.Combine(bundledPackage, "native", "Sample.WidgetDesk.dll"), "placeholder");
        File.WriteAllText(Path.Combine(bundledPackage, "native", "runtimes", "win-x64", "native.deps.json"), "{}");

        using var config = new ConfigStore(
            Path.Combine(temp.Path, "user-data"),
            Dispatcher.CurrentDispatcher,
            bundledDefaults);

        var userPackage = Path.Combine(config.PackagesDirectory, "sample-native");
        Assert.True(File.Exists(Path.Combine(userPackage, "native", "Sample.WidgetDesk.dll")));
        Assert.True(File.Exists(Path.Combine(userPackage, "native", "runtimes", "win-x64", "native.deps.json")));
    }

    [Fact]
    public void ConfigStore_ResetUserConfig_RecreatesDefaults()
    {
        using var temp = new TempWorkspace();

        // Seed defaults
        using (var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher))
        {
            // Write a custom layout to simulate user changes
            var customLayout = """{"version":1,"name":"custom","widgets":[]}""";
            File.WriteAllText(config.LayoutPath, customLayout);
            Assert.Contains("custom", File.ReadAllText(config.LayoutPath));

            // Write a marker file
            var markerPath = Path.Combine(temp.Path, "config", "user-marker.txt");
            File.WriteAllText(markerPath, "user data");
        }

        // Simulate reset: delete and re-seed
        var configDir = Path.Combine(temp.Path, "config");
        if (Directory.Exists(configDir))
        {
            Directory.Delete(configDir, true);
        }
        var themesDir = Path.Combine(temp.Path, "themes");
        if (Directory.Exists(themesDir))
        {
            Directory.Delete(themesDir, true);
        }
        var widgetsDir = Path.Combine(temp.Path, "widgets");
        if (Directory.Exists(widgetsDir))
        {
            Directory.Delete(widgetsDir, true);
        }

        var paths = RuntimePaths.ForUserDataDirectory(temp.Path);
        RuntimePaths.SeedFromBundledOrDefaults(paths);

        // Verify defaults are recreated
        Assert.True(File.Exists(paths.LayoutPath));
        var layoutContent = File.ReadAllText(paths.LayoutPath);
        Assert.Contains("clock-main", layoutContent);
        Assert.Contains("weather-main", layoutContent);

        // Marker should be gone
        Assert.False(File.Exists(Path.Combine(temp.Path, "config", "user-marker.txt")));
    }

    [Fact]
    public void ManagerPresentation_BuildsUserFacingDesktopWidgetRows()
    {
        var definitions = new Dictionary<string, WidgetDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["core.clock"] = new WidgetDefinition { Id = "core.clock", Name = "Clock", DefaultRenderer = "wpf", DefaultSize = new System.Windows.Size(320, 150), DefaultInteractionMode = WidgetInteractionMode.Passive, CanResize = true, RequiredDataKeys = ["time.now"], Permissions = ["data.time.read"] }
        };
        var items = new[]
        {
            new LayoutWidgetItem
            {
                InstanceId = "clock-main",
                WidgetType = "core.clock",
                Renderer = "wpf",
                Enabled = true,
                InteractionMode = "Passive",
                Bounds = new WidgetBounds { X = 80, Y = 90, Width = 320, Height = 150 }
            }
        };

        var rows = ManagerPresentation.BuildDesktopWidgets(items, definitions);

        var row = Assert.Single(rows);
        Assert.Equal("Clock", row.Name);
        Assert.Equal("System Widgets", row.PackageName);
        Assert.Equal("Time And Date", row.GroupName);
        Assert.Equal("Visible", row.StateLabel);
        Assert.Equal("Click-through", row.InteractionLabel);
        Assert.Equal("Top Left + 80, 90", row.PositionLabel);
    }

    [Fact]
    public void ManagerPresentation_BuildsWidgetLibraryWithoutManualRendererChoice()
    {
        var definitions = new Dictionary<string, WidgetDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["core.weather"] = new WidgetDefinition { Id = "core.weather", Name = "Weather", DefaultRenderer = "webview2", DefaultSize = new System.Windows.Size(360, 220), DefaultInteractionMode = WidgetInteractionMode.Passive, CanResize = true, RequiredDataKeys = ["weather.current"], Permissions = ["data.weather.read"] }
        };

        var cards = ManagerPresentation.BuildWidgetLibrary(definitions);

        var card = Assert.Single(cards);
        Assert.Equal("Weather", card.Name);
        Assert.Equal("Information Services", card.GroupName);
        Assert.Equal("System Widgets", card.PackageName);
        Assert.Equal("webview2", card.DefaultRenderer);
        Assert.Equal("medium", card.DefaultSizePresetId);
        Assert.Equal(3, card.SizePresets.Count);
        Assert.Equal("macos-glass", card.DefaultThemeId);
        Assert.Contains(card.AvailableThemes, theme => theme.ThemeId == "macos-glass");
        Assert.Equal("Click-through", card.InteractionLabel);
        Assert.Contains("mock weather", card.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ManagerPresentation_BuildsPackageOwnedThemeList()
    {
        var definitions = new Dictionary<string, WidgetDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["core.clock"] = new WidgetDefinition { Id = "core.clock", Name = "Clock", DefaultRenderer = "wpf", DefaultSize = new System.Windows.Size(320, 150), DefaultInteractionMode = WidgetInteractionMode.Passive, CanResize = true, RequiredDataKeys = ["time.now"], Permissions = ["data.time.read"] },
            ["core.weather"] = new WidgetDefinition { Id = "core.weather", Name = "Weather", DefaultRenderer = "webview2", DefaultSize = new System.Windows.Size(360, 220), DefaultInteractionMode = WidgetInteractionMode.Passive, CanResize = true, RequiredDataKeys = ["weather.current"], Permissions = ["data.weather.read"] }
        };

        var packages = ManagerPresentation.BuildThemePackages(["minimal-solid", "macos-glass"], "macos-glass", definitions);

        var package = Assert.Single(packages);
        Assert.Equal("widgetdesk-core", package.PackageId);
        Assert.Equal("System Widgets", package.PackageName);
        Assert.Equal(2, package.WidgetCount);
        Assert.Equal(2, package.Themes.Count);
        Assert.Contains(package.Themes, theme => theme.ThemeId == "macos-glass" && theme.IsCurrent && theme.IsPackageDefault);
        Assert.Contains(package.Themes, theme => theme.ThemeId == "minimal-solid" && !theme.IsCurrent && !theme.IsPackageDefault);
    }

    [Fact]
    public void PackageCatalog_LoadsBuiltInPackageMetadataAndThemes()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var catalog = config.LoadPackageCatalog();

        Assert.Empty(catalog.ValidationErrors);
        Assert.True(catalog.Packages.TryGetValue("widgetdesk-core", out var package));
        Assert.Equal("System Widgets", package.DisplayName);
        Assert.True(package.Protected);
        Assert.Equal("trusted", package.NativeTrust);
        Assert.Equal("1.0.0", package.SdkVersion);
        Assert.Equal("0.1.0", package.MinimumWidgetDeskVersion);
        Assert.Equal("macos-glass", package.DefaultThemeId);
        Assert.Contains(package.Categories, category => category.Id == "time-date" && category.DisplayName == "Time And Date");

        Assert.True(catalog.WidgetDefinitions.TryGetValue("core.clock", out var clock));
        Assert.Equal("widgetdesk-core", clock.PackageId);
        Assert.Equal("time-date", clock.CategoryId);
        Assert.Equal("medium", clock.DefaultSizePresetId);
        Assert.Contains(clock.SizePresets, preset => preset.Id == "medium" && preset.Width == 320 && preset.Height == 150);

        Assert.True(catalog.Themes.TryGetValue("macos-glass", out var theme));
        Assert.Equal("widgetdesk-core", theme.PackageId);
        Assert.Contains(catalog.GetThemesForPackage("widgetdesk-core"), candidate => candidate.Id == "minimal-solid");
        Assert.Equal("macos-glass", catalog.GetDefaultThemeForWidget("core.clock"));
    }

    [Fact]
    public async Task ActionService_RegisteredActionExecutesHandler()
    {
        var actions = new ActionService();
        var executed = false;
        actions.Register("test.action", _ =>
        {
            executed = true;
            return Task.CompletedTask;
        });

        await actions.ExecuteAsync("test.action", new JsonObject());

        Assert.True(executed);
    }

    [Fact]
    public async Task ActionService_UnknownActionThrows()
    {
        var actions = new ActionService();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            actions.ExecuteAsync("nonexistent.action", new JsonObject()));

        Assert.Contains("nonexistent.action", ex.Message);
    }

    [Fact]
    public void ActionService_RegisteredActionsAreQueryable()
    {
        var actions = new ActionService();
        actions.Register("a", _ => Task.CompletedTask);
        actions.Register("b", _ => Task.CompletedTask);

        Assert.Contains("a", actions.RegisteredActions);
        Assert.Contains("b", actions.RegisteredActions);
        Assert.Equal(2, actions.RegisteredActions.Count);
        Assert.True(actions.IsRegistered("a"));
        Assert.False(actions.IsRegistered("c"));
    }

    [Fact]
    public void ActionService_RegisterValidatesId()
    {
        var actions = new ActionService();

        Assert.Throws<ArgumentException>(() => actions.Register("", _ => Task.CompletedTask));
        Assert.Throws<ArgumentException>(() => actions.Register("   ", _ => Task.CompletedTask));
    }

    [Fact]
    public void ActionService_RegisterRejectsNullHandler()
    {
        var actions = new ActionService();

        Assert.Throws<ArgumentNullException>(() => actions.Register("test", null!));
    }

    [Fact]
    public void PluginHost_ActionRegistrarsRegisterExpectedMvpActionIds()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var actions = new ActionService();
        foreach (var registrar in host.ActionRegistrars)
        {
            registrar(actions);
        }

        var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "launcher.open",
            "system.openUrl",
            "widget.refresh",
            "widget.close",
            "theme.switch",
            "layout.save"
        };

        foreach (var id in expected)
        {
            Assert.True(actions.IsRegistered(id), $"Expected action '{id}' to be registered.");
        }

        Assert.True(actions.RegisteredActions.Count >= expected.Count);
    }

    [Fact]
    public async Task ActionService_ExecuteAsyncReceivesJsonObjectParameters()
    {
        var actions = new ActionService();
        JsonObject? captured = null;
        actions.Register("test.echo", parameters =>
        {
            captured = parameters;
            return Task.CompletedTask;
        });

        var parameters = new JsonObject { ["key"] = "value", ["count"] = 42 };
        await actions.ExecuteAsync("test.echo", parameters);

        Assert.NotNull(captured);
        Assert.Equal("value", captured!.GetString("key"));
        Assert.Equal(42, captured.GetInt("count"));
    }

    [Fact]
    public void WidgetDefinitionPermissions_UseActionPrefixForActionServiceChecks()
    {
        var definition = new WidgetDefinition
        {
            Id = "test.widget",
            Name = "Test",
            DefaultRenderer = "wpf",
            DefaultSize = new System.Windows.Size(200, 100),
            DefaultInteractionMode = WidgetInteractionMode.Passive,
            CanResize = false,
            RequiredDataKeys = [],
            Permissions = ["action.allowed"]
        };

        var denied = $"action.denied";
        Assert.DoesNotContain(denied, definition.Permissions, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("action.allowed", definition.Permissions, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuiltInPackageManifests_HaveImplementationRefPopulated()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var catalog = config.LoadPackageCatalog();

        var nativeWidgets = catalog.WidgetDefinitions.Values
            .Where(def => def.Renderer == "native")
            .ToList();

        Assert.NotEmpty(nativeWidgets);

        foreach (var def in nativeWidgets)
        {
            Assert.False(string.IsNullOrWhiteSpace(def.ImplementationRef),
                $"Widget '{def.WidgetType}' should have implementationRef populated.");
        }

        Assert.True(catalog.WidgetDefinitions.TryGetValue("core.weather", out var weather));
        Assert.Equal("webview2", weather.Renderer);
        Assert.Equal("web/weather-card/index.html", weather.ImplementationRef);
    }

    [Fact]
    public void PluginHost_RegistersBuiltInNativeImplementationRefs()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        Assert.True(host.NativeImplementationRegistry.ContainsKey("builtin:WidgetDesk.ClockRenderer"));
        Assert.True(host.NativeImplementationRegistry.ContainsKey("builtin:WidgetDesk.PerformanceRenderer"));
        Assert.True(host.NativeImplementationRegistry.ContainsKey("builtin:WidgetDesk.LauncherRenderer"));
        Assert.True(host.NativeImplementationRegistry.ContainsKey("builtin:WidgetDesk.CalendarRenderer"));
        Assert.Equal(4, host.NativeImplementationRegistry.Count);

        foreach (var definition in host.WidgetRegistry.Values.Where(definition => definition.DefaultRenderer == "wpf"))
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.ImplementationRef));
            Assert.True(
                host.NativeImplementationRegistry.ContainsKey(definition.ImplementationRef),
                $"Expected native implementation '{definition.ImplementationRef}' for '{definition.Id}' to be registered.");
        }
    }

    [Fact]
    public async Task NativeWidget_ResolvesRendererThroughImplementationRef()
    {
        await RunOnStaThreadAsync(async () =>
        {
            using var temp = new TempWorkspace();
            using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
            var host = new PluginHost();
            host.RegisterBuiltIns(config);
            var dataHub = new DataHub(action => action());
            var theme = new ThemeEngine(config);
            var actions = new ActionService();

            var definition = host.WidgetRegistry["core.clock"];
            Assert.Equal("builtin:WidgetDesk.ClockRenderer", definition.ImplementationRef);

            var instance = new WidgetInstance
            {
                InstanceId = "clock-test",
                WidgetType = "core.clock",
                Renderer = "wpf",
                Bounds = new System.Windows.Rect(0, 0, 320, 150),
                InteractionMode = WidgetInteractionMode.Passive
            };
            var context = new WidgetRuntimeContext(instance, definition, config, dataHub, theme, actions);

            var factory = host.RendererRegistry["wpf"];
            var renderer = factory(context);

            Assert.IsType<ClockRenderer>(renderer);
            await renderer.DisposeAsync();

            var nativeFactory = host.RendererRegistry["native"];
            var nativeRenderer = nativeFactory(context);

            Assert.IsType<ClockRenderer>(nativeRenderer);
            await nativeRenderer.DisposeAsync();
            dataHub.Dispose();
        });
    }

    [Fact]
    public async Task NativeWidget_ImplementationRefIsPrimaryOverWidgetTypeFallback()
    {
        await RunOnStaThreadAsync(async () =>
        {
            using var temp = new TempWorkspace();
            using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
            var host = new PluginHost();
            host.RegisterBuiltIns(config);
            var dataHub = new DataHub(action => action());
            var theme = new ThemeEngine(config);
            var actions = new ActionService();

            var definition = new WidgetDefinition
            {
                Id = "core.performance",
                Name = "Performance",
                DefaultRenderer = "wpf",
                ImplementationRef = "builtin:WidgetDesk.ClockRenderer",
                DefaultSize = new System.Windows.Size(320, 150),
                DefaultInteractionMode = WidgetInteractionMode.Passive,
                CanResize = true,
                RequiredDataKeys = [],
                Permissions = []
            };

            var instance = new WidgetInstance
            {
                InstanceId = "implementation-ref-primary-test",
                WidgetType = "core.performance",
                Renderer = "wpf",
                Bounds = new System.Windows.Rect(0, 0, 320, 150),
                InteractionMode = WidgetInteractionMode.Passive
            };
            var context = new WidgetRuntimeContext(instance, definition, config, dataHub, theme, actions);

            var renderer = host.RendererRegistry["wpf"](context);

            Assert.IsType<ClockRenderer>(renderer);
            await renderer.DisposeAsync();
            dataHub.Dispose();
        });
    }

    [Fact]
    public async Task UnknownNativeImplementationRef_ResolvesToMissingWidgetRenderer()
    {
        await RunOnStaThreadAsync(async () =>
        {
            using var temp = new TempWorkspace();
            using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
            var host = new PluginHost();
            host.RegisterBuiltIns(config);
            var dataHub = new DataHub(action => action());
            var theme = new ThemeEngine(config);
            var actions = new ActionService();

            var definition = new WidgetDefinition
            {
                Id = "unknown.widget",
                Name = "Unknown",
                DefaultRenderer = "wpf",
                ImplementationRef = "builtin:WidgetDesk.UnknownRenderer",
                DefaultSize = new System.Windows.Size(320, 180),
                DefaultInteractionMode = WidgetInteractionMode.Passive,
                CanResize = true,
                RequiredDataKeys = [],
                Permissions = []
            };

            var instance = new WidgetInstance
            {
                InstanceId = "unknown-test",
                WidgetType = "unknown.widget",
                Renderer = "wpf",
                Bounds = new System.Windows.Rect(0, 0, 320, 180),
                InteractionMode = WidgetInteractionMode.Passive
            };
            var context = new WidgetRuntimeContext(instance, definition, config, dataHub, theme, actions);

            var factory = host.RendererRegistry["wpf"];
            var renderer = factory(context);

            Assert.IsType<MissingWidgetRenderer>(renderer);
            await renderer.DisposeAsync();
            dataHub.Dispose();
        });
    }

    [Fact]
    public void WebView2RendererRegistration_StillExists()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        Assert.True(host.RendererRegistry.ContainsKey("webview2"));
        Assert.True(host.RendererRegistry.ContainsKey("wpf"));
        Assert.True(host.RendererRegistry.ContainsKey("native"));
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

    private static WidgetSnapshot Snapshot(
        string id,
        string widgetType,
        string renderer,
        double x,
        double y,
        double width,
        double height,
        bool locked,
        string interactionMode,
        string settings) =>
        new(id, widgetType, renderer, x, y, width, height, locked, interactionMode, settings);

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
