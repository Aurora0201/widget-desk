using System.IO;
using System.Diagnostics;
using System.Windows.Threading;
using WidgetDesk.App;
using WidgetDesk.Sdk;

namespace WidgetDesk.Tests;

public sealed class NativePackageLoaderTests
{
    [Fact]
    public void Loader_SkipsPackagesWithoutNativeTrust()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var pkgDir = Directory.CreateDirectory(Path.Combine(temp.Path, "packages", "test-no-trust"));
        File.WriteAllText(Path.Combine(pkgDir.FullName, "package.json"),
            """{"id":"test-no-trust","displayName":"Test","protected":true,"widgetDefinitionIds":[],"themeIds":[]}""");
        Directory.CreateDirectory(Path.Combine(pkgDir.FullName, "native"));

        var catalog = config.LoadPackageCatalog();
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var loader = new NativePackageLoader();
        loader.LoadNativePackages(host, catalog, config.PackagesDirectory);

        Assert.Empty(loader.Diagnostics);
    }

    [Fact]
    public void Loader_SkipsNonProtectedPackagesEvenWhenNativeTrustIsSet()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var pkgDir = Directory.CreateDirectory(Path.Combine(temp.Path, "packages", "test-unprotected"));
        File.WriteAllText(Path.Combine(pkgDir.FullName, "package.json"),
            """{"id":"test-unprotected","displayName":"Test","protected":false,"nativeTrust":"trusted","widgetDefinitionIds":[],"themeIds":[]}""");
        Directory.CreateDirectory(Path.Combine(pkgDir.FullName, "native"));

        var catalog = config.LoadPackageCatalog();
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var loader = new NativePackageLoader();
        loader.LoadNativePackages(host, catalog, config.PackagesDirectory);

        Assert.Empty(loader.Diagnostics);
    }

    [Fact]
    public void Loader_ProtectedPackageWithoutNativeDir_ProducesNoDiagnostics()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);

        var pkgDir = Directory.CreateDirectory(Path.Combine(temp.Path, "packages", "test-protected"));
        File.WriteAllText(Path.Combine(pkgDir.FullName, "package.json"),
            """{"id":"test-protected","displayName":"Test","protected":true,"nativeTrust":"trusted","widgetDefinitionIds":[],"themeIds":[]}""");

        var catalog = config.LoadPackageCatalog();
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var loader = new NativePackageLoader();
        loader.LoadNativePackages(host, catalog, config.PackagesDirectory);

        Assert.Empty(loader.Diagnostics);
    }

    [Fact]
    public void Loader_RecordsMissingEntrypoint()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"wd-test-mep-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempPath);
            using var config = new ConfigStore(tempPath, Dispatcher.CurrentDispatcher);

            var pkgDir = Directory.CreateDirectory(Path.Combine(tempPath, "packages", "test-protected"));
            File.WriteAllText(Path.Combine(pkgDir.FullName, "package.json"),
                """{"id":"test-protected","displayName":"Test","protected":true,"nativeTrust":"trusted","widgetDefinitionIds":[],"themeIds":[]}""");

            var nativeDir = Directory.CreateDirectory(Path.Combine(pkgDir.FullName, "native"));
            var coreDllPath = typeof(WidgetDesk.Core.LayoutDiffAnalyzer).Assembly.Location;
            var destDll = Path.Combine(nativeDir.FullName, "WidgetDesk.Core.dll");
            File.Copy(coreDllPath, destDll, overwrite: true);

            var catalog = config.LoadPackageCatalog();
            var host = new PluginHost();
            host.RegisterBuiltIns(config);

            var loader = new NativePackageLoader();
            loader.LoadNativePackages(host, catalog, config.PackagesDirectory);

            var diagnostic = Assert.Single(loader.Diagnostics);
            Assert.Equal(PackageLoadOutcome.MissingEntrypoint, diagnostic.Outcome);
            Assert.Contains("test-protected", diagnostic.PackageId);
            Assert.Contains("INativeWidgetPackage", diagnostic.Message);
        }
        finally
        {
            CleanupTempDirectory(tempPath);
        }
    }

    [Fact]
    public void Loader_RecordsMissingDllForPackageLocalNativeImplementation()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var packageDir = Directory.CreateDirectory(Path.Combine(config.PackagesDirectory, "test-native-missing"));
        File.WriteAllText(Path.Combine(packageDir.FullName, "package.json"),
            """{"id":"test-native-missing","displayName":"Missing Native","protected":true,"nativeTrust":"trusted","widgetDefinitionIds":["test-native-missing.sample"],"themeIds":[]}""");
        var widgetsDir = Directory.CreateDirectory(Path.Combine(packageDir.FullName, "widgets"));
        File.WriteAllText(Path.Combine(widgetsDir.FullName, "sample.json"),
            """
            {
              "widgetType": "test-native-missing.sample",
              "packageId": "test-native-missing",
              "categoryId": "sample",
              "displayName": "Sample",
              "renderer": "native",
              "implementationRef": "native:MissingRenderer",
              "defaultSizePresetId": "medium",
              "sizePresets": [{ "id": "medium", "displayName": "Medium", "width": 320, "height": 180 }]
            }
            """);

        var catalog = config.LoadPackageCatalog();
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var loader = new NativePackageLoader();
        loader.LoadNativePackages(host, catalog, config.PackagesDirectory);

        var diagnostic = Assert.Single(loader.Diagnostics);
        Assert.Equal(PackageLoadOutcome.LoadException, diagnostic.Outcome);
        Assert.Contains("no native directory", diagnostic.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Loader_RejectsFutureSdkCompatibility()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var packageDir = Directory.CreateDirectory(Path.Combine(config.PackagesDirectory, "test-future-sdk"));
        File.WriteAllText(Path.Combine(packageDir.FullName, "package.json"),
            """{"id":"test-future-sdk","displayName":"Future SDK","protected":true,"nativeTrust":"trusted","sdkVersion":"99.0.0","widgetDefinitionIds":[],"themeIds":[]}""");
        Directory.CreateDirectory(Path.Combine(packageDir.FullName, "native"));

        var catalog = config.LoadPackageCatalog();
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var loader = new NativePackageLoader();
        loader.LoadNativePackages(host, catalog, config.PackagesDirectory);

        var diagnostic = Assert.Single(loader.Diagnostics);
        Assert.Equal(PackageLoadOutcome.SdkVersionMismatch, diagnostic.Outcome);
        Assert.Contains("newer than runtime SDK", diagnostic.Message);
    }

    [Fact]
    public void Loader_RejectsFutureWidgetDeskCompatibility()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var packageDir = Directory.CreateDirectory(Path.Combine(config.PackagesDirectory, "test-future-app"));
        File.WriteAllText(Path.Combine(packageDir.FullName, "package.json"),
            """{"id":"test-future-app","displayName":"Future App","protected":true,"nativeTrust":"trusted","minimumWidgetDeskVersion":"99.0.0","widgetDefinitionIds":[],"themeIds":[]}""");
        Directory.CreateDirectory(Path.Combine(packageDir.FullName, "native"));

        var catalog = config.LoadPackageCatalog();
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var loader = new NativePackageLoader();
        loader.LoadNativePackages(host, catalog, config.PackagesDirectory);

        var diagnostic = Assert.Single(loader.Diagnostics);
        Assert.Equal(PackageLoadOutcome.LoadException, diagnostic.Outcome);
        Assert.Contains("requires WidgetDesk", diagnostic.Message);
    }

    private static void CleanupTempDirectory(string path)
    {
        if (!Directory.Exists(path)) return;
        try { Directory.Delete(path, true); }
        catch
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Thread.Sleep(100);
            try { Directory.Delete(path, true); }
            catch { }
        }
    }

    [Fact]
    public void SdkRegistrationContext_RecordsDuplicateRegistration()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        host.NativeImplementationRegistry["test:Existing"] = _ => null!;

        var diagnostics = new List<PackageLoadDiagnostic>();
        var context = new SdkRegistrationContext(host, "test-package", diagnostics);

        context.RegisterRenderer("test:Existing", new TestRendererFactory("test:Existing"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(PackageLoadOutcome.DuplicateRegistration, diagnostic.Outcome);
        Assert.Contains("test:Existing", diagnostic.Message);
    }

    [Fact]
    public void SdkRegistrationContext_BridgesRendererFactoryIntoNativeRegistry()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var diagnostics = new List<PackageLoadDiagnostic>();
        var context = new SdkRegistrationContext(host, "test-package", diagnostics);

        var factory = new TestRendererFactory("test:NewRenderer");
        context.RegisterRenderer("test:NewRenderer", factory);

        Assert.Empty(diagnostics);
        Assert.True(host.NativeImplementationRegistry.ContainsKey("test:NewRenderer"));
    }

    [Fact]
    public async Task SdkRegistrationContext_BridgesActionIntoActionRegistrars()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var diagnostics = new List<PackageLoadDiagnostic>();
        var context = new SdkRegistrationContext(host, "test-package", diagnostics);
        var executed = false;

        context.RegisterAction("test.sdkAction", async _ =>
        {
            executed = true;
            await Task.CompletedTask;
        });

        var actionService = new ActionService();
        foreach (var registrar in host.ActionRegistrars)
        {
            registrar(actionService);
        }

        Assert.True(actionService.IsRegistered("test.sdkAction"));

        await actionService.ExecuteAsync("test.sdkAction", new JsonObject());
        Assert.True(executed);
    }

    [Fact]
    public async Task SdkRegistrationContext_BridgesDataProviderIntoDataHub()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var diagnostics = new List<PackageLoadDiagnostic>();
        var context = new SdkRegistrationContext(host, "test-package", diagnostics);

        context.RegisterDataProvider("test.nativeProvider", ["test.native.value"]);

        var provider = Assert.Single(host.DataProviders, provider => provider.Id == "test.nativeProvider");
        Assert.Contains("test.native.value", provider.Keys);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(PackageLoadOutcome.Success, diagnostic.Outcome);
        Assert.DoesNotContain("not yet implemented", diagnostic.Message, StringComparison.OrdinalIgnoreCase);

        using var hub = new DataHub(action => action());
        hub.RegisterProvider(provider);

        var result = new TaskCompletionSource<DataSnapshot>();
        using var subscription = hub.Subscribe(
            "test.native.value",
            new JsonObject(),
            snapshot => result.TrySetResult(snapshot));

        var snapshot = await result.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal("test.native.value", snapshot.Key);
        Assert.Equal("test.nativeProvider", snapshot.Source);
        Assert.Equal(DataFreshness.Error, snapshot.Freshness);
        Assert.Equal("NativeProviderReadNotImplemented", snapshot.Error);
    }

    [Fact]
    public void SdkWidgetContext_ExposesWidgetInfo()
    {
        var instance = new WidgetInstance
        {
            InstanceId = "test-sdk",
            WidgetType = "test-package.sample",
            Renderer = "native",
            Bounds = new System.Windows.Rect(0, 0, 320, 180),
            InteractionMode = WidgetInteractionMode.Passive,
            Settings = new JsonObject { ["key"] = "value" }
        };
        var definition = new WidgetDefinition
        {
            Id = "test-package.sample",
            Name = "Sample",
            DefaultRenderer = "native",
            ImplementationRef = "test:SampleRenderer",
            DefaultSize = new System.Windows.Size(320, 180),
            DefaultInteractionMode = WidgetInteractionMode.Passive,
            CanResize = true,
            RequiredDataKeys = [],
            Permissions = []
        };

        var sdkContext = new SdkWidgetContext(
            new WidgetRuntimeContext(instance, definition, null!, null!, null!, null!));

        Assert.Equal("test-package.sample", sdkContext.WidgetType);
        Assert.Equal("test:SampleRenderer", sdkContext.ImplementationRef);
        Assert.Equal(320, sdkContext.Width);
        Assert.Equal(180, sdkContext.Height);
        Assert.Equal("value", sdkContext.Settings["key"]);
    }

    [Fact]
    public void NativePackageDiagnostics_AreAccessibleFromPluginHost()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        // Record a synthetic diagnostic
        host.NativePackageDiagnostics.Add(new PackageLoadDiagnostic(
            "test-package", PackageLoadOutcome.Success, "OK"));

        var diagnostic = Assert.Single(host.NativePackageDiagnostics);
        Assert.Equal("test-package", diagnostic.PackageId);
        Assert.Equal(PackageLoadOutcome.Success, diagnostic.Outcome);
    }

    [Fact]
    public void NativePackageLoader_DoesNotThrowOnNormalStartupPath()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        var catalog = config.LoadPackageCatalog();
        var loader = new NativePackageLoader();

        // Should not throw regardless of catalog state
        var ex = Record.Exception(() =>
            loader.LoadNativePackages(host, catalog, config.PackagesDirectory));

        Assert.Null(ex);
    }

    [Fact]
    public void Loader_LoadsProtectedNativeDllAndRegistersRenderer()
    {
        using var temp = new TempWorkspace();
        using var config = new ConfigStore(temp.Path, Dispatcher.CurrentDispatcher);
        var packageId = "test-native";
        var packageDir = Directory.CreateDirectory(Path.Combine(config.PackagesDirectory, packageId));
        File.WriteAllText(Path.Combine(packageDir.FullName, "package.json"),
            """{"id":"test-native","displayName":"Test Native","protected":true,"nativeTrust":"trusted","sdkVersion":"1.0.0","minimumWidgetDeskVersion":"0.1.0","widgetDefinitionIds":[],"themeIds":[]}""");
        var nativeDir = Directory.CreateDirectory(Path.Combine(packageDir.FullName, "native"));

        BuildNativePackageProject(temp.Path, nativeDir.FullName, packageId, "native:TestRenderer");

        var catalog = config.LoadPackageCatalog();
        var host = new PluginHost();
        host.RegisterBuiltIns(config);

        using var loader = new NativePackageLoader();
        loader.LoadNativePackages(host, catalog, config.PackagesDirectory);

        Assert.Contains(loader.Diagnostics, diagnostic =>
            diagnostic.PackageId == packageId && diagnostic.Outcome == PackageLoadOutcome.Success);
        Assert.True(host.NativeImplementationRegistry.ContainsKey("native:TestRenderer"));
        host.NativeImplementationRegistry.Remove("native:TestRenderer");
    }

    private static void BuildNativePackageProject(string workspacePath, string outputDirectory, string packageId, string implementationRef)
    {
        var projectDirectory = Path.Combine(workspacePath, "native-src");
        Directory.CreateDirectory(projectDirectory);
        var repositoryRoot = FindRepositoryRoot();
        var sdkProject = Path.Combine(repositoryRoot, "src", "WidgetDesk.Sdk", "WidgetDesk.Sdk.csproj");

        File.WriteAllText(Path.Combine(projectDirectory, "TestNativePackage.csproj"), $$"""
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="{{sdkProject}}" />
  </ItemGroup>
</Project>
""");

        File.WriteAllText(Path.Combine(projectDirectory, "TestPackage.cs"), $$"""
using WidgetDesk.Sdk;

public sealed class TestNativePackage : INativeWidgetPackage
{
    public string PackageId => "{{packageId}}";
    public Version SdkVersion => WidgetDeskSdkInfo.Version;

    public void Register(INativePackageRegistrationContext context)
    {
        context.RegisterRenderer("{{implementationRef}}", new TestRendererFactory());
    }
}

public sealed class TestRendererFactory : IWidgetRendererFactory
{
    public string ImplementationRef => "{{implementationRef}}";
    public IWidgetRenderer CreateRenderer(IWidgetContext context) => new TestRenderer();
}

public sealed class TestRenderer : IWidgetRenderer
{
    public Task InitializeAsync() => Task.CompletedTask;
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
""");

        var result = RunDotnet(projectDirectory, "publish", "-c", "Release", "-o", outputDirectory, "--nologo");
        Assert.True(result.ExitCode == 0, result.Output);
    }

    private static (int ExitCode, string Output) RunDotnet(string workingDirectory, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "WidgetDesk.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root from test output directory.");
    }

    private sealed class TempWorkspace : IDisposable
    {
        public string Path { get; }

        public TempWorkspace()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"wd-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public void Dispose()
        {
            CleanupTempDirectory(Path);
        }

        private static void CleanupTempDirectory(string path)
        {
            for (var attempt = 0; attempt < 5; attempt++)
            {
                if (!Directory.Exists(path))
                {
                    return;
                }

                try
                {
                    Directory.Delete(path, true);
                    return;
                }
                catch (UnauthorizedAccessException) when (attempt < 4)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    Thread.Sleep(100);
                }
                catch (IOException) when (attempt < 4)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    Thread.Sleep(100);
                }
            }
        }
    }
}

public sealed class TestRendererFactory : Sdk.IWidgetRendererFactory
{
    public string ImplementationRef { get; }

    public TestRendererFactory(string implementationRef) => ImplementationRef = implementationRef;

    public Sdk.IWidgetRenderer CreateRenderer(Sdk.IWidgetContext context) => new TestRenderer();
}

public sealed class TestRenderer : Sdk.IWidgetRenderer
{
    public Task InitializeAsync() => Task.CompletedTask;
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
