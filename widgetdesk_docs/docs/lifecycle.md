# Lifecycle

Lifecycle design keeps creation, refresh, disposal, hot reload, and shutdown responsibilities explicit.

## Startup

```text
User starts WidgetDesk
  -> AppHost initializes
  -> single-instance check
  -> logging and exception handling
  -> config directory resolved
  -> ConfigStore loads app.toml
  -> ThemeEngine initializes
  -> DataHub initializes
  -> PluginHost initializes
  -> built-in widgets, providers, renderers, actions, and themes register
  -> layout.json and widgets/*.json load
  -> WidgetRuntime creates widget instances
  -> WindowManager creates widget windows
  -> renderers mount
  -> tray and hot reload watchers start
```

Startup order matters: configuration first, PluginHost before WidgetRuntime resolution, ThemeEngine before visible windows, and DataHub before renderer subscriptions.

## Widget Instance States

```text
Configured
  -> Resolved
  -> Creating
  -> Running
  -> Reloading
  -> Disabled / Disposed / Failed
```

- `Configured`: read from layout but not resolved.
- `Resolved`: widget definition, settings, and theme are available.
- `Creating`: window and renderer are being created.
- `Running`: visible and updating.
- `Reloading`: settings, renderer, theme, or layout is changing.
- `Disabled`: configuration remains but no window is shown.
- `Disposed`: removed or application shutdown.
- `Failed`: creation or runtime failed and an error view is shown.

## Widget Creation

```text
LayoutStore reads widget item
  -> WidgetRuntime queries WidgetRegistry
  -> WidgetDefinition resolves
  -> settingsRef loads
  -> WidgetInstance is built
  -> RendererRegistry creates renderer
  -> WindowManager creates WidgetWindow
  -> WidgetWindow mounts renderer
  -> Renderer.InitializeAsync()
  -> WidgetInstance becomes Running
```

## Runtime Updates

Settings changes should call renderer update paths without rebuilding windows.

Layout bounds changes should move or resize windows without rebuilding renderers.

Renderer changes should dispose the old renderer, create the new renderer, and keep the widget window when possible.

Theme changes should flow through ThemeEngine to WPF resources and WebBridge events.

## Shutdown

```text
User exits WidgetDesk
  -> AppHost emits shutdown signal
  -> ConfigWatcher stops
  -> WidgetRuntime stops all instances
  -> renderers dispose
  -> widget windows close
  -> DataHub cancels subscriptions and provider watchers
  -> PluginHost disposes plugins
  -> pending config writes flush or safely discard
  -> WebView2 resources release
  -> logs flush
```

Rule: stop background work before closing windows that may still receive callbacks.

## Error Lifecycle

WidgetDesk should not exit because one widget, provider, theme, or web widget failed.

- Widget creation failure becomes `WidgetErrorView` or `MissingWidgetView`.
- Provider failure becomes `DataSnapshot.Error`.
- WebView2 initialization failure becomes `RendererErrorView`.
- JavaScript failure marks the WebWidgetSession failed and exposes details in edit mode.
- Config or theme hot reload failure keeps the previous valid state.

## Lifecycle Rules

1. The module that creates a resource owns disposal.
2. WidgetWindow does not hold business data.
3. Renderer owns UI subscriptions and releases them during disposal.
4. DataHub refreshes only while subscriptions exist.
5. Hot reload failure never destroys the previous valid runtime state.
6. Plugin failure does not stop unrelated plugins.
7. Shutdown cancels background tasks before window disposal.
