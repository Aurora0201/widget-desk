using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using WidgetDesk.Sdk;
using WpfRenderer = WidgetDesk.App.IWidgetRenderer;
using SdkRenderer = WidgetDesk.Sdk.IWidgetRenderer;

namespace WidgetDesk.App;

public sealed class NativePackageLoader : IDisposable
{
    private readonly List<PackageLoadDiagnostic> _diagnostics = [];
    private readonly List<AssemblyLoadContext> _loadContexts = [];

    public IReadOnlyList<PackageLoadDiagnostic> Diagnostics => _diagnostics;

    public void LoadNativePackages(PluginHost pluginHost, PackageCatalog catalog, string packagesDirectory)
    {
        foreach (var (packageId, manifest) in catalog.Packages)
        {
            if (!IsTrustedForNativeLoad(manifest))
                continue;

            if (!IsCompatible(manifest, packageId))
                continue;

            var nativeDir = Path.Combine(packagesDirectory, packageId, "native");
            if (!Directory.Exists(nativeDir))
            {
                if (RequiresPackageLocalNativeDll(catalog, packageId))
                {
                    _diagnostics.Add(new PackageLoadDiagnostic(
                        packageId,
                        PackageLoadOutcome.LoadException,
                        $"Package '{packageId}' declares native implementations but has no native directory."));
                }
                continue;
            }

            var dllPaths = Directory.EnumerateFiles(nativeDir, "*.dll").ToList();
            if (dllPaths.Count == 0)
            {
                if (RequiresPackageLocalNativeDll(catalog, packageId))
                {
                    _diagnostics.Add(new PackageLoadDiagnostic(
                        packageId,
                        PackageLoadOutcome.LoadException,
                        $"Package '{packageId}' declares native implementations but native directory contains no DLL files."));
                }
                continue;
            }

            foreach (var dllPath in dllPaths)
            {
                LoadPackageDll(pluginHost, packageId, dllPath);
            }
        }
    }

    private static bool IsTrustedForNativeLoad(WidgetPackageManifest manifest)
    {
        return manifest.Protected &&
            string.Equals(manifest.NativeTrust, "trusted", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsCompatible(WidgetPackageManifest manifest, string packageId)
    {
        if (!string.IsNullOrWhiteSpace(manifest.SdkVersion))
        {
            if (!Version.TryParse(manifest.SdkVersion, out var packageSdkVersion))
            {
                _diagnostics.Add(new PackageLoadDiagnostic(
                    packageId,
                    PackageLoadOutcome.SdkVersionMismatch,
                    $"Package sdkVersion '{manifest.SdkVersion}' is not a valid version."));
                return false;
            }

            if (packageSdkVersion > WidgetDeskSdkInfo.Version)
            {
                _diagnostics.Add(new PackageLoadDiagnostic(
                    packageId,
                    PackageLoadOutcome.SdkVersionMismatch,
                    $"Package sdkVersion {packageSdkVersion} is newer than runtime SDK {WidgetDeskSdkInfo.Version}."));
                return false;
            }

            if (packageSdkVersion < WidgetDeskSdkInfo.MinimumSupportedVersion)
            {
                _diagnostics.Add(new PackageLoadDiagnostic(
                    packageId,
                    PackageLoadOutcome.SdkVersionMismatch,
                    $"Package sdkVersion {packageSdkVersion} is older than minimum supported SDK {WidgetDeskSdkInfo.MinimumSupportedVersion}."));
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(manifest.MinimumWidgetDeskVersion))
        {
            if (!Version.TryParse(manifest.MinimumWidgetDeskVersion, out var minimumWidgetDeskVersion))
            {
                _diagnostics.Add(new PackageLoadDiagnostic(
                    packageId,
                    PackageLoadOutcome.LoadException,
                    $"Package minimumWidgetDeskVersion '{manifest.MinimumWidgetDeskVersion}' is not a valid version."));
                return false;
            }

            if (minimumWidgetDeskVersion > WidgetDeskRuntimeInfo.Version)
            {
                _diagnostics.Add(new PackageLoadDiagnostic(
                    packageId,
                    PackageLoadOutcome.LoadException,
                    $"Package requires WidgetDesk {minimumWidgetDeskVersion} but runtime is {WidgetDeskRuntimeInfo.Version}."));
                return false;
            }
        }

        return true;
    }

    private static bool RequiresPackageLocalNativeDll(PackageCatalog catalog, string packageId)
    {
        return catalog.WidgetDefinitions.Values.Any(definition =>
            string.Equals(definition.PackageId, packageId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(definition.Renderer, "native", StringComparison.OrdinalIgnoreCase) &&
            definition.ImplementationRef.StartsWith("native:", StringComparison.OrdinalIgnoreCase));
    }

    private void LoadPackageDll(PluginHost pluginHost, string packageId, string dllPath)
    {
        try
        {
            var alc = new AssemblyLoadContext(Path.GetFileNameWithoutExtension(dllPath), isCollectible: true);
            var resolver = new AssemblyDependencyResolver(dllPath);
            alc.Resolving += (_, assemblyName) =>
            {
                var resolvedPath = resolver.ResolveAssemblyToPath(assemblyName);
                return resolvedPath is null ? null : alc.LoadFromAssemblyPath(resolvedPath);
            };
            _loadContexts.Add(alc);
            var assembly = alc.LoadFromAssemblyPath(dllPath);

            var entrypointType = assembly.GetExportedTypes()
                .FirstOrDefault(t => typeof(Sdk.INativeWidgetPackage).IsAssignableFrom(t)
                    && !t.IsAbstract && !t.IsInterface);

            if (entrypointType is null)
            {
                _diagnostics.Add(new PackageLoadDiagnostic(
                    packageId,
                    PackageLoadOutcome.MissingEntrypoint,
                    $"No type implementing INativeWidgetPackage found in '{Path.GetFileName(dllPath)}'."));
                return;
            }

            var entrypoint = (Sdk.INativeWidgetPackage)Activator.CreateInstance(entrypointType)!;

            if (!string.Equals(entrypoint.PackageId, packageId, StringComparison.OrdinalIgnoreCase))
            {
                _diagnostics.Add(new PackageLoadDiagnostic(
                    packageId,
                    PackageLoadOutcome.LoadException,
                    $"Package entrypoint PackageId '{entrypoint.PackageId}' does not match manifest id '{packageId}'."));
                return;
            }

            if (entrypoint.SdkVersion > WidgetDeskSdkInfo.Version)
            {
                _diagnostics.Add(new PackageLoadDiagnostic(
                    packageId,
                    PackageLoadOutcome.SdkVersionMismatch,
                    $"Package SDK version {entrypoint.SdkVersion} is newer than runtime SDK {WidgetDeskSdkInfo.Version}."));
                return;
            }

            if (entrypoint.SdkVersion < WidgetDeskSdkInfo.MinimumSupportedVersion)
            {
                _diagnostics.Add(new PackageLoadDiagnostic(
                    packageId,
                    PackageLoadOutcome.SdkVersionMismatch,
                    $"Package SDK version {entrypoint.SdkVersion} is older than minimum supported {WidgetDeskSdkInfo.MinimumSupportedVersion}."));
                return;
            }

            var context = new SdkRegistrationContext(pluginHost, packageId, _diagnostics);
            entrypoint.Register(context);
            _diagnostics.Add(new PackageLoadDiagnostic(
                packageId,
                PackageLoadOutcome.Success,
                $"Package '{packageId}' loaded and registered successfully from '{Path.GetFileName(dllPath)}'."));
        }
        catch (Exception ex)
        {
            _diagnostics.Add(new PackageLoadDiagnostic(
                packageId,
                PackageLoadOutcome.LoadException,
                $"Failed to load native package '{packageId}' from '{Path.GetFileName(dllPath)}': {ex.Message}",
                ex));
        }
    }

    public void Dispose()
    {
        foreach (var loadContext in _loadContexts)
        {
            loadContext.Unload();
        }

        _loadContexts.Clear();
    }
}

// Bridges SDK INativePackageRegistrationContext into PluginHost registries.
public sealed class SdkRegistrationContext : Sdk.INativePackageRegistrationContext
{
    private readonly PluginHost _pluginHost;
    private readonly List<PackageLoadDiagnostic> _diagnostics;
    private readonly string _packageId;

    public string PackageId => _packageId;

    public SdkRegistrationContext(PluginHost pluginHost, string packageId, List<PackageLoadDiagnostic> diagnostics)
    {
        _pluginHost = pluginHost;
        _packageId = packageId;
        _diagnostics = diagnostics;
    }

    public void RegisterRenderer(string implementationRef, Sdk.IWidgetRendererFactory factory)
    {
        if (_pluginHost.NativeImplementationRegistry.ContainsKey(implementationRef))
        {
            _diagnostics.Add(new PackageLoadDiagnostic(
                _packageId,
                PackageLoadOutcome.DuplicateRegistration,
                $"Renderer implementationRef '{implementationRef}' is already registered."));
            return;
        }

        _pluginHost.NativeImplementationRegistry[implementationRef] = context =>
        {
            var sdkContext = new SdkWidgetContext(context);
            var sdkRenderer = factory.CreateRenderer(sdkContext);
            return new SdkWidgetRendererAdapter(sdkRenderer, sdkContext);
        };
    }

    public void RegisterDataProvider(string providerId, IReadOnlyCollection<string> dataKeys)
    {
        _pluginHost.DataProviders.Add(new SdkRegisteredDataProvider(providerId, dataKeys));
        _diagnostics.Add(new PackageLoadDiagnostic(
            _packageId,
            PackageLoadOutcome.Success,
            $"Data provider '{providerId}' registered for keys: {string.Join(", ", dataKeys)}."));
    }

    public void RegisterAction(string actionId, Func<IReadOnlyDictionary<string, object?>, Task> handler)
    {
        _pluginHost.ActionRegistrars.Add(actions =>
        {
            actions.Register(actionId, parameters => handler(parameters));
        });
    }
}

public sealed class SdkRegisteredDataProvider : IDataProvider
{
    public SdkRegisteredDataProvider(string providerId, IReadOnlyCollection<string> keys)
    {
        Id = providerId;
        Keys = keys.Where(key => !string.IsNullOrWhiteSpace(key))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public string Id { get; }
    public IReadOnlyCollection<string> Keys { get; }
    public TimeSpan DefaultRefreshInterval => TimeSpan.FromMinutes(5);

    public Task<DataSnapshot> ReadAsync(string key, JsonObject parameters, CancellationToken cancellationToken)
    {
        var error = Keys.Contains(key, StringComparer.OrdinalIgnoreCase)
            ? "NativeProviderReadNotImplemented"
            : "UnsupportedKey";
        var snapshot = new DataSnapshot(key, null, DateTimeOffset.Now, DataFreshness.Error, Id, error);
        return Task.FromResult(snapshot);
    }
}

// Adapts WidgetRuntimeContext to Sdk.IWidgetContext.
public sealed class SdkWidgetContext : Sdk.IWidgetContext
{
    private readonly WidgetRuntimeContext _context;

    public SdkWidgetContext(WidgetRuntimeContext context)
    {
        _context = context;
    }

    public string WidgetType => _context.Instance.WidgetType;
    public string ImplementationRef => _context.Definition?.ImplementationRef ?? "";
    public double Width => _context.Instance.Bounds.Width;
    public double Height => _context.Instance.Bounds.Height;
    public IReadOnlyDictionary<string, object?> Settings => _context.Instance.Settings;
}

// Adapts Sdk.IWidgetRenderer to the app's IWidgetRenderer (with FrameworkElement View).
public sealed class SdkWidgetRendererAdapter : WpfRenderer
{
    private readonly SdkRenderer _inner;
    private readonly Border _root;

    public SdkWidgetRendererAdapter(SdkRenderer inner, Sdk.IWidgetContext context)
    {
        _inner = inner;
        _root = new Border
        {
            Child = new TextBlock
            {
                Text = $"SDK Widget: {context.WidgetType}",
                FontSize = 14,
                Foreground = System.Windows.Media.Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            },
            Padding = new Thickness(8),
            MinWidth = 100,
            MinHeight = 40
        };
        View = _root;
    }

    public FrameworkElement View { get; }

    public Task InitializeAsync() => _inner.InitializeAsync();
    public Task ApplyThemeAsync(ResolvedTheme theme) => Task.CompletedTask;
    public Task UpdateSettingsAsync(JsonObject settings) => Task.CompletedTask;
    public Task OnEditModeChangedAsync(bool isEditMode) => Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync();
    }
}
