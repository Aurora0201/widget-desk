namespace WidgetDesk.Sdk;

/// <summary>
/// Context provided to <see cref="IWidgetRendererFactory.CreateRenderer"/>.
/// Exposes only the information a renderer is allowed to access.
/// No app-internal services, windows, or filesystem paths are exposed.
/// </summary>
public interface IWidgetContext
{
    /// <summary>
    /// The widget type identifier (e.g. "system-monitor-pro.cpu").
    /// </summary>
    string WidgetType { get; }

    /// <summary>
    /// The implementation reference that identifies this renderer.
    /// Matches the implementationRef in the widget manifest.
    /// </summary>
    string ImplementationRef { get; }

    /// <summary>
    /// The width of the widget content area in device-independent pixels.
    /// </summary>
    double Width { get; }

    /// <summary>
    /// The height of the widget content area in device-independent pixels.
    /// </summary>
    double Height { get; }

    /// <summary>
    /// The current settings for this widget instance, as a read-only dictionary.
    /// Keys are case-insensitive setting names.
    /// </summary>
    IReadOnlyDictionary<string, object?> Settings { get; }
}
