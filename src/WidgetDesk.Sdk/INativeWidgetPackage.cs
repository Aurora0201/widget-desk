namespace WidgetDesk.Sdk;

/// <summary>
/// Entrypoint interface that every native widget package DLL must implement.
/// The runtime discovers the implementing class and calls Register() during package loading.
/// Native packages are trusted code; they run in-process with full .NET capabilities.
/// Use only the provided <see cref="INativePackageRegistrationContext"/> to register capabilities.
/// Do not depend on WidgetDesk application internals or unmanaged package-folder access.
/// </summary>
public interface INativeWidgetPackage
{
    /// <summary>
    /// The stable package identifier. Must match the "id" field in the package's package.json.
    /// </summary>
    string PackageId { get; }

    /// <summary>
    /// The SDK version this package was compiled against.
    /// The loader compares this against <see cref="WidgetDeskSdkInfo.Version"/>
    /// to detect version mismatches before calling Register().
    /// </summary>
    Version SdkVersion { get; }

    /// <summary>
    /// Register all renderers, data providers, and actions provided by this package.
    /// Called once during package load after SDK version validation passes.
    /// </summary>
    void Register(INativePackageRegistrationContext context);
}
