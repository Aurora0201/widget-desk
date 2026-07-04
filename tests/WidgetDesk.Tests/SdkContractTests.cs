using WidgetDesk.Sdk;

namespace WidgetDesk.Tests;

public sealed class SdkContractTests
{
    [Fact]
    public void SampleNativePackage_ImplementsEntrypointContract()
    {
        var package = new SampleNativePackage();
        Assert.Equal("test-package", package.PackageId);
        Assert.Equal(WidgetDeskSdkInfo.Version, package.SdkVersion);
    }

    [Fact]
    public void SampleNativePackage_RegistersRendererThroughContext()
    {
        var context = new FakeRegistrationContext("test-package");
        var package = new SampleNativePackage();
        package.Register(context);

        Assert.True(context.Renderers.ContainsKey("test:SampleRenderer"));
    }

    [Fact]
    public void SampleNativePackage_RegistersDataProviderThroughContext()
    {
        var context = new FakeRegistrationContext("test-package");
        var package = new SampleNativePackage();
        package.Register(context);

        Assert.True(context.DataProviders.ContainsKey("test.provider"));
    }

    [Fact]
    public void SampleNativePackage_RegistersActionThroughContext()
    {
        var context = new FakeRegistrationContext("test-package");
        var package = new SampleNativePackage();
        package.Register(context);

        Assert.True(context.Actions.ContainsKey("test.action"));
    }

    [Fact]
    public void WidgetDeskSdkInfo_VersionIsStable()
    {
        Assert.Equal(new Version(1, 0, 0), WidgetDeskSdkInfo.Version);
        Assert.Equal("WidgetDesk Native SDK", WidgetDeskSdkInfo.SdkName);
    }

    [Fact]
    public void PackageLoadDiagnostic_IncludesOutcomeAndMessage()
    {
        var diagnostic = new PackageLoadDiagnostic(
            "test-package",
            PackageLoadOutcome.MissingEntrypoint,
            "No type implementing INativeWidgetPackage found.");

        Assert.Equal("test-package", diagnostic.PackageId);
        Assert.Equal(PackageLoadOutcome.MissingEntrypoint, diagnostic.Outcome);
        Assert.Contains("INativeWidgetPackage", diagnostic.Message);
    }

    [Fact]
    public void SdkVersionMismatchDiagnostic_DescribesVersionDifference()
    {
        var runtimeVersion = new Version(1, 0, 0);
        var packageVersion = new Version(2, 0, 0);

        var diagnostic = new SdkVersionMismatchDiagnostic(
            "future-package",
            packageVersion,
            runtimeVersion,
            SdkVersionMismatchKind.PackageTooNew,
            "Package requires SDK 2.0.0 but runtime supports 1.0.0.");

        Assert.Equal("future-package", diagnostic.PackageId);
        Assert.Equal(packageVersion, diagnostic.PackageSdkVersion);
        Assert.Equal(runtimeVersion, diagnostic.RuntimeSdkVersion);
        Assert.Equal(SdkVersionMismatchKind.PackageTooNew, diagnostic.MismatchKind);
    }

    [Fact]
    public void WidgetContext_IsMinimumInformationForRenderer()
    {
        var context = new FakeWidgetContext(
            widgetType: "test-package.sample",
            implementationRef: "test:SampleRenderer",
            width: 320,
            height: 180,
            settings: new Dictionary<string, object?> { ["greeting"] = "Hello" });

        Assert.Equal("test-package.sample", context.WidgetType);
        Assert.Equal("test:SampleRenderer", context.ImplementationRef);
        Assert.Equal(320, context.Width);
        Assert.Equal(180, context.Height);
        Assert.Equal("Hello", context.Settings["greeting"]);
    }

    [Fact]
    public void SdkProject_DoesNotReferenceAppInternals()
    {
        var repositoryRoot = FindRepositoryRoot();
        var sdkProject = Path.Combine(repositoryRoot, "src", "WidgetDesk.Sdk", "WidgetDesk.Sdk.csproj");
        var sdkSourceDirectory = Path.Combine(repositoryRoot, "src", "WidgetDesk.Sdk");
        var projectContent = File.ReadAllText(sdkProject);

        Assert.DoesNotContain("ProjectReference", projectContent, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UseWPF", projectContent, StringComparison.OrdinalIgnoreCase);

        var forbiddenTokens = new[]
        {
            "WidgetDesk.App",
            "System.Windows",
            "AssemblyLoadContext",
            "NativePackageLoader",
            "ConfigStore",
            "ManagerBridge",
            "WidgetWindow"
        };

        foreach (var sourceFile in Directory.EnumerateFiles(sdkSourceDirectory, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var source = File.ReadAllText(sourceFile);
            foreach (var token in forbiddenTokens)
            {
                Assert.DoesNotContain(token, source, StringComparison.Ordinal);
            }
        }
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
}

// --- Sample native package implementing SDK contracts (WidgetDesk.Sdk only) ---

public sealed class SampleNativePackage : INativeWidgetPackage
{
    public string PackageId => "test-package";
    public Version SdkVersion => WidgetDeskSdkInfo.Version;

    public void Register(INativePackageRegistrationContext context)
    {
        context.RegisterRenderer("test:SampleRenderer", new SampleRendererFactory());
        context.RegisterDataProvider("test.provider", new[] { "test.value" });
        context.RegisterAction("test.action", async _ => await Task.CompletedTask);
    }
}

public sealed class SampleRendererFactory : IWidgetRendererFactory
{
    public string ImplementationRef => "test:SampleRenderer";

    public IWidgetRenderer CreateRenderer(IWidgetContext context) => new SampleRenderer(context);
}

public sealed class SampleRenderer : IWidgetRenderer
{
    public SampleRenderer(IWidgetContext context) => Context = context;

    public IWidgetContext Context { get; }

    public Task InitializeAsync() => Task.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

// --- Fake implementations for testing ---

public sealed class FakeRegistrationContext : INativePackageRegistrationContext
{
    public Dictionary<string, IWidgetRendererFactory> Renderers { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, IReadOnlyCollection<string>> DataProviders { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Func<IReadOnlyDictionary<string, object?>, Task>> Actions { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string PackageId { get; }

    public FakeRegistrationContext(string packageId) => PackageId = packageId;

    public void RegisterRenderer(string implementationRef, IWidgetRendererFactory factory)
        => Renderers[implementationRef] = factory;

    public void RegisterDataProvider(string providerId, IReadOnlyCollection<string> dataKeys)
        => DataProviders[providerId] = dataKeys;

    public void RegisterAction(string actionId, Func<IReadOnlyDictionary<string, object?>, Task> handler)
        => Actions[actionId] = handler;
}

public sealed class FakeWidgetContext : IWidgetContext
{
    public string WidgetType { get; }
    public string ImplementationRef { get; }
    public double Width { get; }
    public double Height { get; }
    public IReadOnlyDictionary<string, object?> Settings { get; }

    public FakeWidgetContext(
        string widgetType,
        string implementationRef,
        double width,
        double height,
        IReadOnlyDictionary<string, object?>? settings = null)
    {
        WidgetType = widgetType;
        ImplementationRef = implementationRef;
        Width = width;
        Height = height;
        Settings = settings ?? new Dictionary<string, object?>();
    }
}
