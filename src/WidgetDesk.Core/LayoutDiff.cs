namespace WidgetDesk.Core;

public sealed record WidgetSnapshot(
    string InstanceId,
    string WidgetType,
    string Renderer,
    double X,
    double Y,
    double Width,
    double Height,
    bool Locked,
    string InteractionMode,
    string SettingsFingerprint);

public sealed record LayoutDiff(
    IReadOnlyList<WidgetSnapshot> Added,
    IReadOnlyList<WidgetSnapshot> Removed,
    IReadOnlyList<WidgetSnapshot> BoundsChanged,
    IReadOnlyList<WidgetSnapshot> SettingsChanged,
    IReadOnlyList<WidgetSnapshot> RendererChanged,
    IReadOnlyList<WidgetSnapshot> InteractionChanged)
{
    public bool HasChanges =>
        Added.Count > 0 ||
        Removed.Count > 0 ||
        BoundsChanged.Count > 0 ||
        SettingsChanged.Count > 0 ||
        RendererChanged.Count > 0 ||
        InteractionChanged.Count > 0;
}

public static class LayoutDiffAnalyzer
{
    public static LayoutDiff Diff(
        IReadOnlyDictionary<string, WidgetSnapshot> current,
        IReadOnlyDictionary<string, WidgetSnapshot> next)
    {
        var added = new List<WidgetSnapshot>();
        var removed = new List<WidgetSnapshot>();
        var boundsChanged = new List<WidgetSnapshot>();
        var settingsChanged = new List<WidgetSnapshot>();
        var rendererChanged = new List<WidgetSnapshot>();
        var interactionChanged = new List<WidgetSnapshot>();

        foreach (var (id, nextWidget) in next)
        {
            if (!current.TryGetValue(id, out var currentWidget))
            {
                added.Add(nextWidget);
                continue;
            }

            if (!currentWidget.Renderer.Equals(nextWidget.Renderer, StringComparison.OrdinalIgnoreCase) ||
                !currentWidget.WidgetType.Equals(nextWidget.WidgetType, StringComparison.OrdinalIgnoreCase))
            {
                rendererChanged.Add(nextWidget);
                continue;
            }

            if (HasBoundsChanged(currentWidget, nextWidget))
            {
                boundsChanged.Add(nextWidget);
            }

            if (!currentWidget.SettingsFingerprint.Equals(nextWidget.SettingsFingerprint, StringComparison.Ordinal))
            {
                settingsChanged.Add(nextWidget);
            }

            if (currentWidget.Locked != nextWidget.Locked ||
                !currentWidget.InteractionMode.Equals(nextWidget.InteractionMode, StringComparison.OrdinalIgnoreCase))
            {
                interactionChanged.Add(nextWidget);
            }
        }

        foreach (var (id, currentWidget) in current)
        {
            if (!next.ContainsKey(id))
            {
                removed.Add(currentWidget);
            }
        }

        return new LayoutDiff(added, removed, boundsChanged, settingsChanged, rendererChanged, interactionChanged);
    }

    private static bool HasBoundsChanged(WidgetSnapshot current, WidgetSnapshot next)
    {
        return Math.Abs(current.X - next.X) > 0.1 ||
               Math.Abs(current.Y - next.Y) > 0.1 ||
               Math.Abs(current.Width - next.Width) > 0.1 ||
               Math.Abs(current.Height - next.Height) > 0.1;
    }
}
