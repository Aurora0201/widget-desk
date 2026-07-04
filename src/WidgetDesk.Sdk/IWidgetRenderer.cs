namespace WidgetDesk.Sdk;

/// <summary>
/// Minimal renderer lifecycle contract for SDK-facing widgets.
/// Native packages return instances of this through <see cref="IWidgetRendererFactory.CreateRenderer"/>.
/// The runtime manages the full lifecycle: initialization, theme application, settings updates, and disposal.
/// </summary>
public interface IWidgetRenderer : IAsyncDisposable
{
    /// <summary>
    /// Initialize the renderer. Called once after creation, before the widget window is shown.
    /// Use this to set up visual content, subscribe to data, or load resources.
    /// </summary>
    Task InitializeAsync();
}
