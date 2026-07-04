namespace WidgetDesk.Sdk;

/// <summary>
/// Registration context provided to <see cref="INativeWidgetPackage.Register"/>.
/// This is the only interface through which native packages interact with the WidgetDesk runtime.
/// No app-internal services, windows, or raw package filesystem access are exposed.
/// </summary>
public interface INativePackageRegistrationContext
{
    /// <summary>
    /// Register a renderer factory for a specific implementationRef.
    /// The implementationRef must match the value declared in the package's widget manifest (widgets/*.json).
    /// </summary>
    void RegisterRenderer(string implementationRef, IWidgetRendererFactory factory);

    /// <summary>
    /// Register a data provider identified by providerId that supplies values for the specified data keys.
    /// </summary>
    void RegisterDataProvider(string providerId, IReadOnlyCollection<string> dataKeys);

    /// <summary>
    /// Register an action handler for a named action id.
    /// The handler receives parameters as a read-only dictionary and returns a Task.
    /// </summary>
    void RegisterAction(string actionId, Func<IReadOnlyDictionary<string, object?>, Task> handler);

    /// <summary>
    /// The package identifier for the package currently being registered.
    /// </summary>
    string PackageId { get; }
}
