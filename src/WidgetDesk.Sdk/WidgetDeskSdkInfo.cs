namespace WidgetDesk.Sdk;

/// <summary>
/// Version and identification metadata for the WidgetDesk Native SDK.
/// Native packages are trusted code; they run in-process with full .NET capabilities.
/// They must not access WidgetDesk application internals or raw package filesystem internals directly.
/// Use only the registration context provided in INativeWidgetPackage.Register().
/// </summary>
public static class WidgetDeskSdkInfo
{
    /// <summary>
    /// The current SDK version. The native package loader will reject packages
    /// whose SdkVersion exceeds this value (indicating the package was built against a future SDK).
    /// </summary>
    public static Version Version => new(1, 0, 0);

    /// <summary>
    /// Human-readable SDK name for diagnostic messages.
    /// </summary>
    public const string SdkName = "WidgetDesk Native SDK";

    /// <summary>
    /// The minimum SDK version that the runtime supports for loading native packages.
    /// Packages compiled against a version below this will be rejected.
    /// </summary>
    public static Version MinimumSupportedVersion => new(1, 0, 0);
}
