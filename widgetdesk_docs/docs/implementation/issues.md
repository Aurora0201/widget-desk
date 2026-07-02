# Implementation Issues

These are tracer-bullet slices. Each issue should leave the app more demoable than before.

## 1. Create The Multi-Window Runtime Spike

## What to build

Create a WPF application that can show multiple transparent widget windows, toggle edit/display mode, drag windows in edit mode, apply display-mode click-through for passive windows, and persist layout.

## Acceptance criteria

- [ ] The app can show at least three transparent borderless widget windows.
- [ ] A tray or keyboard-accessible command toggles edit mode and display mode.
- [ ] Windows can be dragged in edit mode.
- [ ] Passive windows click through in display mode.
- [ ] Window bounds persist to `layout.json` and restore on restart.
- [ ] Idle CPU is measured and recorded.

## Blocked by

None - can start immediately.

## 2. Introduce WidgetRuntime And WPF Clock

## What to build

Replace spike-only windows with the first real WidgetDefinition -> WidgetInstance -> WidgetWindow -> Renderer path, using a WPF clock widget backed by DataHub time data.

## Acceptance criteria

- [ ] `layout.json` declares a `core.clock` instance.
- [ ] WidgetRuntime resolves the widget definition and creates the instance.
- [ ] WindowManager creates the window through the runtime path.
- [ ] ClockRenderer subscribes to `time.now` through DataHub.
- [ ] The clock updates without owning a private timer.

## Blocked by

Issue 1.

## 3. Add DataHub Snapshot And Subscription Basics

## What to build

Create the first DataHub implementation with provider registration, snapshot delivery, merged subscriptions, memory cache, and provider lifecycle for time and mock performance data.

## Acceptance criteria

- [ ] Providers can register supported data keys.
- [ ] Multiple subscribers to the same key and parameters share one provider watcher.
- [ ] DataSnapshot includes value, timestamp, freshness, source, and error.
- [ ] Unsubscribing releases subscribers and eventually stops unused provider watchers.
- [ ] WPF renderers can subscribe and dispose cleanly.

## Blocked by

Issue 2.

## 4. Add WebView2 Renderer With Mock Weather

## What to build

Add WebView2 as a renderer option by loading a local weather widget page and delivering mock weather data through WebBridge.

## Acceptance criteria

- [ ] `layout.json` can declare a WebView2-rendered `core.weather` instance.
- [ ] WebView2 loads a local widget entry file.
- [ ] The web page sends a ready message.
- [ ] Runtime sends initialization data to the page.
- [ ] WebBridge supports `data.subscribe` for mock `weather.current`.
- [ ] Web content updates from a runtime-pushed data event.

## Blocked by

Issue 3.

## 5. Apply Theme Tokens To WPF And Web

## What to build

Add ThemeEngine with design-token loading and outputs for WPF resources and Web CSS variables.

## Acceptance criteria

- [ ] A theme file resolves into a ResolvedTheme.
- [ ] WPF widgets consume theme values through ResourceDictionary.
- [ ] Web widgets receive CSS variables through WebBridge.
- [ ] Theme hot reload updates both WPF and WebView2 widgets.
- [ ] Invalid theme changes keep the previous valid theme.

## Blocked by

Issue 4.

## 6. Harden ConfigStore And Layout Hot Reload

## What to build

Implement responsibility-split config files with validation, semantic hot reload, debounced writes, atomic writes, and last-known-good recovery.

## Acceptance criteria

- [ ] `app.toml`, `layout.json`, and `widgets/*.json` load separately.
- [ ] Layout diff can add, remove, move, resize, and renderer-swap widgets.
- [ ] Widget settings changes update renderers without full runtime rebuild.
- [ ] Runtime writes do not trigger reload loops.
- [ ] Invalid config preserves the last valid running state.

## Blocked by

Issue 5.

## 7. Register Built-In Capabilities Through PluginHost

## What to build

Move built-in widget, renderer, data provider, action, and theme registration behind PluginHost registries.

## Acceptance criteria

- [ ] Built-in widgets register through BuiltinWidgetsPlugin.
- [ ] WidgetRuntime resolves widget types through WidgetRegistry.
- [ ] RendererRegistry, DataProviderRegistry, ActionRegistry, and ThemeRegistry are populated through plugin registration.
- [ ] Disabling a built-in capability produces a controlled missing-widget or unavailable-provider state.

## Blocked by

Issue 6.

## 8. Complete The First Daily-Use Widget Set

## What to build

Deliver the first useful widget set: clock, performance monitor, launcher, weather, and calendar, all using the runtime paths established above.

## Acceptance criteria

- [ ] Clock, performance, launcher, weather, and calendar can be placed together.
- [ ] Each widget has per-instance settings.
- [ ] Each widget follows its declared interaction mode.
- [ ] Widgets share layout persistence and theme behavior.
- [ ] Widget failures are isolated to the affected instance.

## Blocked by

Issue 7.

## 9. Add Local Web Widget Packages

## What to build

Support local Web Widget packages with manifests, validated permissions, local asset loading, a small JS SDK, and WebBridge error handling.

## Acceptance criteria

- [ ] `widgets/*/widget.json` manifests are discovered and validated.
- [ ] Local web assets load without arbitrary external navigation.
- [ ] Web widgets can request allowed data through the SDK.
- [ ] Denied data or action requests return structured errors.
- [ ] Web widget hot reload works during development.

## Blocked by

Issue 8.
