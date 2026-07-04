namespace WidgetDesk.Sdk;

/// <summary>
/// Factory contract for creating widget renderers.
/// Native packages implement this to provide visual content for their widgets.
/// The factory must be stateless and thread-safe; the runtime creates a new
/// IWidgetRenderer instance per widget window via CreateRenderer().
/// </summary>
public interface IWidgetRendererFactory
{
    /// <summary>
    /// The implementation reference id that this factory produces renderers for.
    /// Must match the implementationRef declared in the widget manifest (widgets/*.json).
    /// </summary>
    string ImplementationRef { get; }

    /// <summary>
    /// Create a new renderer instance for the given widget context.
    /// Called once per widget window when the widget is placed on the desktop.
    /// </summary>
    IWidgetRenderer CreateRenderer(IWidgetContext context);
}
