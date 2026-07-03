# Rendering And WebBridge

Renderers display widget content inside widget windows. They do not own desktop window behavior.

## Renderer Interface

A renderer should cover:

```text
CreateView()
InitializeAsync()
ApplyThemeAsync()
UpdateSettingsAsync()
OnEditModeChangedAsync()
DisposeAsync()
```

The interface should stay small. Internals can be large.

## WPF Renderer

Use WPF renderers for:

- clock
- performance monitor
- launcher
- system status
- high-frequency or low-resource widgets

The data path is:

```text
DataProvider
  -> DataHub
  -> WPF ViewModel
  -> observable properties
  -> WPF binding
  -> WPF view
```

WPF renderer subscriptions belong to the ViewModel or renderer context and must be released on disposal.

## WebView2 Renderer

Use WebView2 renderers for:

- weather cards
- calendar cards
- visually rich layouts
- third-party web widgets

WebView2 is a renderer, not the application runtime. It must not control windows, layout persistence, global lifecycle, direct system access, or unrestricted navigation.

Prefer `WebView2CompositionControl` when possible so WPF edit overlays can appear above web content.

## WebView2 Initialization

```text
WidgetWindow created
  -> WebView2WidgetRenderer creates WebWidgetHost
  -> WebView2 environment initializes
  -> local widget entry loads
  -> WebWidgetSession starts
  -> init message sends instanceId, widgetType, settings, theme tokens, editMode
  -> JS SDK sends ready
  -> data and theme events begin
```

## WebBridge

WebBridge is a JSON-RPC-style controlled channel between Web Widget JavaScript and runtime modules.

JavaScript to runtime:

```text
Web Widget JS
  -> window.chrome.webview.postMessage
  -> WebMessageRouter
  -> PermissionService
  -> DataHub / ActionService / ThemeEngine / SettingsStore
```

Runtime to JavaScript:

```text
DataHub / ThemeEngine
  -> WebWidgetSession
  -> PostWebMessageAsJson
  -> message event
  -> Widget JS SDK callback
```

## Message Examples

Subscribe to data:

```json
{
  "id": "req-001",
  "type": "invoke",
  "method": "data.subscribe",
  "params": {
    "key": "weather.current",
    "parameters": {
      "location": "Tokyo"
    }
  }
}
```

Data event:

```json
{
  "type": "event",
  "event": "data.changed",
  "payload": {
    "key": "weather.current",
    "snapshot": {
      "value": {
        "temperature": 26,
        "condition": "Cloudy"
      },
      "freshness": "Fresh",
      "timestamp": "2026-07-02T10:00:00+09:00"
    }
  }
}
```

Error response:

```json
{
  "id": "req-002",
  "type": "response",
  "ok": false,
  "error": {
    "code": "PermissionDenied",
    "message": "Missing permission: data.weather.read"
  }
}
```

## Web Widget Package

```text
packages/
  weather-card/
    package.json
    widgets/
      weather.json
    web/
      weather-card/
        index.html
        assets/
          widget.js
          style.css
```

The widget manifest declares ID, `renderer: "webview2"`, `implementationRef`, default size preset, data keys, and permissions. Web widget implementation lives in local web assets; the manifest is not a UI drawing DSL.

## WebView2 Rules

- load local widget entries only by default
- block arbitrary external navigation
- block popups
- block direct local-file browsing
- block direct process execution
- route data through DataHub
- route side effects through ActionService
- enforce permissions in WebBridge before calling runtime modules

## MVP Rendering Scope

WPF:

- clock widget
- mock performance widget

WebView2:

- local weather placeholder page
- init message
- ready handshake
- `theme.changed`
- mock `data.changed`

WebBridge:

- `data.subscribe`
- `settings.get`
- `theme.get`
- `action.execute` placeholder
