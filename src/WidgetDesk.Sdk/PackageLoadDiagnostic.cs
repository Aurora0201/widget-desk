namespace WidgetDesk.Sdk;

/// <summary>
/// Outcome of a native package load or registration attempt.
/// </summary>
public enum PackageLoadOutcome
{
    /// <summary>The package was loaded and registered successfully.</summary>
    Success,

    /// <summary>The package assembly does not contain a type implementing INativeWidgetPackage.</summary>
    MissingEntrypoint,

    /// <summary>The package SdkVersion is not compatible with the runtime SDK version.</summary>
    SdkVersionMismatch,

    /// <summary>An exception occurred while loading or invoking the package assembly.</summary>
    LoadException,

    /// <summary>The package attempted to register a capability with an id that is already registered.</summary>
    DuplicateRegistration
}

/// <summary>
/// Diagnostic record produced when loading or registering a native package.
/// </summary>
/// <param name="PackageId">The package identifier.</param>
/// <param name="Outcome">The load/registration outcome.</param>
/// <param name="Message">Human-readable diagnostic message.</param>
/// <param name="Exception">Optional exception that caused the failure.</param>
public record PackageLoadDiagnostic(
    string PackageId,
    PackageLoadOutcome Outcome,
    string Message,
    Exception? Exception = null);

/// <summary>
/// Describes the kind of SDK version mismatch detected between a native package and the runtime.
/// </summary>
public enum SdkVersionMismatchKind
{
    /// <summary>The package was compiled against a newer SDK version than the runtime supports.</summary>
    PackageTooNew,

    /// <summary>The package was compiled against an older SDK version that is no longer supported.</summary>
    PackageTooOld,

    /// <summary>The package specified an SDK version that could not be parsed or validated.</summary>
    UnknownPackageVersion
}

/// <summary>
/// Describes an SDK version mismatch between a native package and the WidgetDesk runtime.
/// </summary>
/// <param name="PackageId">The package identifier.</param>
/// <param name="PackageSdkVersion">The SDK version the package was compiled against.</param>
/// <param name="RuntimeSdkVersion">The current runtime SDK version.</param>
/// <param name="MismatchKind">The type of version mismatch.</param>
/// <param name="Message">Human-readable diagnostic message.</param>
public record SdkVersionMismatchDiagnostic(
    string PackageId,
    Version PackageSdkVersion,
    Version RuntimeSdkVersion,
    SdkVersionMismatchKind MismatchKind,
    string Message);
