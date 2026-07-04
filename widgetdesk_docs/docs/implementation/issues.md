# Implementation Issues

These are tracer-bullet slices. Each issue should leave the app more demoable than before.

Current implementation status: all nine original runtime slices have an initial working implementation in `src/WidgetDesk.App`.
The active follow-up is Stage 14 UI and documentation cleanup after the layout contract landed: normal Manager UI should continue hiding raw bounds and should keep Manager light/dark mode separate from desktop widget package themes.

## 1. Create The Multi-Window Runtime Spike

## What to build

Create a WPF application that can show multiple transparent widget windows, toggle edit/display mode, drag windows in edit mode, apply display-mode click-through for passive windows, and persist layout.

## Acceptance criteria

- [x] The app can show at least three transparent borderless widget windows.
- [x] A tray or keyboard-accessible command toggles edit mode and display mode.
- [x] Windows can be dragged in edit mode.
- [x] Passive windows click through in display mode.
- [x] Window bounds persist to `layout.json` and restore on restart.
- [x] Idle CPU is measured and recorded.

## Blocked by

None - can start immediately.

## 2. Introduce WidgetRuntime And WPF Clock

## What to build

Replace spike-only windows with the first real WidgetDefinition -> WidgetInstance -> WidgetWindow -> Renderer path, using a WPF clock widget backed by DataHub time data.

## Acceptance criteria

- [x] `layout.json` declares a `core.clock` instance.
- [x] WidgetRuntime resolves the widget definition and creates the instance.
- [x] WindowManager creates the window through the runtime path.
- [x] ClockRenderer subscribes to `time.now` through DataHub.
- [x] The clock updates without owning a private timer.

## Blocked by

Issue 1.

## 3. Add DataHub Snapshot And Subscription Basics

## What to build

Create the first DataHub implementation with provider registration, snapshot delivery, merged subscriptions, memory cache, and provider lifecycle for time and mock performance data.

## Acceptance criteria

- [x] Providers can register supported data keys.
- [x] Multiple subscribers to the same key and parameters share one provider watcher.
- [x] DataSnapshot includes value, timestamp, freshness, source, and error.
- [x] Unsubscribing releases subscribers and eventually stops unused provider watchers.
- [x] WPF renderers can subscribe and dispose cleanly.

## Blocked by

Issue 2.

## 4. Add WebView2 Renderer With Mock Weather

## What to build

Add WebView2 as a renderer option by loading a local weather widget page and delivering mock weather data through WebBridge.

## Acceptance criteria

- [x] `layout.json` can declare a WebView2-rendered `core.weather` instance.
- [x] WebView2 loads a local widget entry file.
- [x] The web page sends a ready message.
- [x] Runtime sends initialization data to the page.
- [x] WebBridge supports `data.subscribe` for mock `weather.current`.
- [x] Web content updates from a runtime-pushed data event.

## Blocked by

Issue 3.

## 5. Apply Theme Tokens To WPF And Web

## What to build

Add ThemeEngine with design-token loading and outputs for WPF resources and Web CSS variables.

## Acceptance criteria

- [x] A theme file resolves into a ResolvedTheme.
- [x] WPF widgets consume theme values through ResourceDictionary.
- [x] Web widgets receive CSS variables through WebBridge.
- [x] Theme hot reload updates both WPF and WebView2 widgets.
- [x] Invalid theme changes keep the previous valid theme.

## Blocked by

Issue 4.

## 6. Harden ConfigStore And Layout Hot Reload

## What to build

Implement responsibility-split config files with validation, semantic hot reload, debounced writes, atomic writes, and last-known-good recovery.

## Acceptance criteria

- [x] `app.toml`, `layout.json`, and `widgets/*.json` load separately.
- [x] Layout diff can add, remove, move, resize, and renderer-swap widgets.
- [x] Widget settings changes update renderers without full runtime rebuild.
- [x] Runtime writes do not trigger reload loops.
- [x] Invalid config preserves the last valid running state.

## Blocked by

Issue 5.

## 7. Register Built-In Capabilities Through PluginHost

## What to build

Move built-in widget, renderer, data provider, action, and theme registration behind PluginHost registries.

## Acceptance criteria

- [x] Built-in widgets register through BuiltinWidgetsPlugin.
- [x] WidgetRuntime resolves widget types through WidgetRegistry.
- [x] RendererRegistry, DataProviderRegistry, ActionRegistry, and ThemeRegistry are populated through plugin registration.
- [x] Disabling a built-in capability produces a controlled missing-widget or unavailable-provider state.

## Blocked by

Issue 6.

## 8. Complete The First Daily-Use Widget Set

## What to build

Deliver the first useful widget set: clock, performance monitor, launcher, weather, and calendar, all using the runtime paths established above.

## Acceptance criteria

- [x] Clock, performance, launcher, weather, and calendar can be placed together.
- [x] Each widget has per-instance settings.
- [x] Each widget follows its declared interaction mode.
- [x] Widgets share layout persistence and theme behavior.
- [x] Widget failures are isolated to the affected instance.

## Blocked by

Issue 7.

## 9. Add Local Web Widget Packages

## What to build

Support local Web Widget packages with manifests, validated permissions, local asset loading, a small JS SDK, and WebBridge error handling.

## Acceptance criteria

- [x] Web Widget package discovery uses `packages/*/package.json`, `packages/*/widgets/*.json`, and `packages/*/web/**` for package manifest-driven widgets.
- [x] legacy top-level `widgets/*/widget.json` discovery has been removed from the default runtime path.
- [x] Local web assets load without arbitrary external navigation.
- [x] Web widgets can request allowed data through the SDK.
- [x] Denied data or action requests return structured errors.
- [x] Web widget hot reload works during development.

## Blocked by

Issue 8.

## 10. Prepare WidgetDesk MVP Runtime Package

## What to build

Create a publishable Windows runtime artifact and move WidgetDesk from "developer can run it from source" to "MVP can be launched and verified from a clean output folder".

This issue should not add new widget features. It should harden the app boundary between bundled defaults, user-writable state, and packaged output.

## Acceptance criteria

- [x] `dotnet publish` produces a runnable package under `artifacts/widgetdesk-mvp/`.
- [x] The published app starts without depending on `src/WidgetDesk.App/config`, `src/WidgetDesk.App/themes`, or source-tree widget assets.
- [x] The published package contains `defaults/` and does not contain editable top-level `config/`, `themes`, `widgets`, or `packages` directories.
- [x] User-writable config is stored outside the publish directory, at `%AppData%/WidgetDesk`.
- [x] First launch seeds default `app.toml`, `layout.json`, widget settings, and bundled package copies into the user data root.
- [x] User layout, widget settings, and theme choice survive restart.
- [x] Deleting the user config root recreates default config on next launch.
- [x] Invalid `layout.json` preserves the last valid running state and records a diagnosable error.
- [x] Existing smoke commands still pass.
- [x] A packaged-app smoke (`--smoke-mvp-package`) verifies manager add, remove, enable, layout, settings, reload, and exit flows.
- [x] MVP run instructions document launch command, config location, reset procedure, mock data, and known non-goals.

## Suggested implementation notes

- Keep bundled defaults read-only from the application perspective.
- Treat `%AppData%/WidgetDesk` as user state, not as generated build output.
- Avoid an installer for this issue unless publishing proves a blocker; a zip-style folder is enough for MVP.
- Do not add cloud sync, marketplace behavior, account integrations, WorkerW binding, or a theme editor.

## Blocked by

Issue 9.

## 11. Productize Manager Information Architecture

## What to build

Upgrade `ManagerWindow` from a runtime debug surface into a product-facing Manager organized around Widget Packages, Widget Library, Desktop Widgets, Themes, Settings, and Developer diagnostics.

This issue should preserve current management and diagnostic capability, but move raw runtime fields out of the default user flow.

## Acceptance criteria

- [x] Manager has a page or tab shell with at least Desktop Widgets, Widget Library, Themes, and Developer areas.
- [x] The default Manager view uses user-facing labels such as Clock, Weather, System Widgets, visible, locked, and click-through.
- [x] The default Manager view does not expose `widgetType`, `renderer`, `instanceId`, raw bounds, or settings JSON.
- [x] Desktop Widgets page can enable, disable, update layout, update settings, remove, and reload existing widget instances.
- [x] Widget Library page groups built-in widgets by package and group.
- [x] Users can add built-in widgets from the Widget Library without manually choosing renderer.
- [x] Developer area preserves raw diagnostics: instance id, widget type, renderer, bounds, settings JSON, runtime state, and validation report.
- [x] Theme controls continue to use ThemeEngine and do not become per-widget style hacks.
- [x] Existing smoke commands still pass.
- [x] Add or update tests for Manager-facing view models, labels, grouping, or command flow where practical.

## Suggested implementation notes

- Introduce a small Manager presentation model instead of binding raw `LayoutWidgetItem` directly everywhere.
- Use `WidgetDefinition` metadata to derive display names, groups, default sizes, interaction labels, and add actions.
- Keep JSON editing as an Advanced or Developer escape hatch.
- Do not implement package import, marketplace behavior, public plugin management, or a full theme editor in this issue.

## Blocked by

Issue 10.

## 12. Add PackageCatalog And Package Theme Metadata

## What to build

Replace Manager hardcoding around `System Widgets` with a real package catalog model. The catalog should make `WidgetDesk Core` a first-class package and connect widgets, groups, package themes, data providers, actions, and assets back to their owning package.

This issue should clarify the relationship between packages and themes: themes are owned by packages and apply within that package. Do not model themes as global skins that can be applied across unrelated packages.

## Acceptance criteria

- [x] Add a `PackageCatalog` or equivalent model exposed by PluginHost/AppHost.
- [x] Register a built-in `WidgetDesk Core` package with display name `System Widgets`.
- [x] Built-in widgets resolve package id, package display name, and group from package metadata, not Manager hardcoded switches.
- [x] Built-in themes belong to `WidgetDesk Core`.
- [x] Theme metadata includes package id and optional widget variants, not global/package/widget scope.
- [x] Manager Widget Library groups widgets by package and package group from PackageCatalog.
- [x] Manager Desktop Widgets show the widget's source package from PackageCatalog.
- [x] Manager Themes page groups themes by package.
- [x] Existing smoke commands still pass.
- [x] Add tests for package catalog registration, widget grouping, and package theme metadata.

Current implementation status:

- `PackageCatalog` registration and package-owned theme metadata are covered by `CoreRuntimeTests`.
- `widgetdesk-core` is the canonical built-in package id.
- Package default themes are stored separately from the Manager/global theme and affect future widget instances without rewriting existing instance themes.

## Suggested implementation notes

- Keep package import out of scope; only make the built-in package model real.
- Do not build a marketplace, package installer, or full theme editor.
- Avoid treating `ThemeRegistry` as only a flat string list. It needs package ownership metadata even if ThemeEngine still resolves by theme id.
- Keep runtime registries separate from product-facing package organization.

## Blocked by

Issue 11.

## 13. Move Manager UI Rendering To React WebView2

## What to build

Replace WPF-rendered Manager pages with a first-party React Manager UI hosted inside WebView2. WPF should continue to own the native Manager window and runtime integration; React should own visual page rendering and product interaction surfaces.

This is a Manager-only architecture decision. It does not make WebView2 the application runtime and does not require all desktop widgets to be React widgets.

## Acceptance criteria

- [x] Add `src/WidgetDesk.ManagerUi` with React, Vite, TypeScript, Tailwind CSS v4, and lucide-react.
- [x] Wire Tailwind through `@tailwindcss/vite`.
- [x] Use lucide-react icons for Manager navigation, actions, status chips, and controls.
- [x] Build React static assets and load them from `ManagerWindow` through WebView2.
- [x] Add a `ManagerBridge` protocol for `manager.getState`, `manager.switchPackageTheme`, `manager.reloadLayout`, `manager.openConfigFolder`, `manager.addWidget`, `manager.updateDesktopWidget`, and `manager.removeDesktopWidget`.
- [x] React Overview shows installed skin packages first and lists package-owned themes under each package.
- [x] Manager UI styles use Tailwind utilities; global CSS remains limited to Tailwind import, theme tokens, and base styles.
- [x] Commit or otherwise package `dist/` so the WPF app can load the Manager UI without a frontend dev server.
- [x] React UI receives state snapshots from C# and does not directly access local files or runtime objects.
- [x] Web Widget `WebBridge` remains separate from Manager `ManagerBridge`.
- [x] Existing smoke commands and tests still pass.

## Suggested implementation notes

- Keep the current WebView2 Overview as a tracer bullet until the React project is ready.
- Prefer Tailwind v4 CSS `@theme` tokens over adding a traditional Tailwind config file.
- Do not rewrite WidgetRuntime, ConfigStore, ThemeEngine, or PluginHost for this issue.
- Keep WPF Desktop Widget windows and window behavior unchanged.
- Use structured bridge errors so React can render user-facing failures.

## Blocked by

Issue 12.

## 14. Add Size Presets, Package Tree Library, And Lightweight Layout

## What to build

Update the runtime and Manager to follow the latest product decisions: widgets use author-provided size presets instead of arbitrary width and height, placement persists as anchor + offset, Widget Library uses a package tree plus Widget Definition details, Running Widgets manages instances, and Desktop Layout only handles lightweight layout-level actions.

The implementation should treat the following fields as the target contract:

```text
WidgetDefinition
  widgetType
  packageId
  categoryId
  displayName
  renderer
  implementationRef
  defaultSizePresetId
  sizePresets[]
```

```text
LayoutWidgetItem / WidgetInstance
  instanceId
  widgetType
  renderer
  enabled
  locked
  interactionMode
  selectedSizePresetId
  placement
  settingsRef
```

```text
Placement
  anchor
  offsetX
  offsetY
```

Normal Manager state should expose:

```text
ManagerState
  packageTree[]
  runningWidgets[]
  desktopLayout
```

## Acceptance criteria

- [x] Extend `WidgetDefinition` with author-defined size presets.
- [x] Ensure every widget has at least one size preset.
- [x] Add `defaultSizePresetId` and validate that it references an existing preset.
- [x] Store selected size preset on each Widget Instance or layout item.
- [x] Remove free width and height editing from normal Manager UI.
- [x] Allow users to switch size preset in Running Widgets instance configuration.
- [x] Store placement as anchor + offset for each instance.
- [x] Migrate or derive anchor + offset from existing absolute bounds.
- [x] Runtime derives actual window bounds from selected size preset plus placement.
- [x] Continue automatic layout save after user placement.
- [x] Add Widget Library package tree: package -> optional category/group -> widget definition.
- [x] Clicking a library widget shows Widget Definition details, not running instance configuration.
- [x] Add or rename Running Widgets page for concrete instance management.
- [x] Add Desktop Layout page for restore defaults, reset positions, auto-save visibility, and optional reload diagnostics.
- [x] Do not add named layout profiles or complex layout scheme management.
- [x] Update ManagerBridge state with `packageTree`, `runningWidgets`, and `desktopLayout`.
- [x] Add or update ManagerBridge commands for `manager.addWidget`, `manager.switchSizePreset`, `manager.updatePlacement`, `manager.setWidgetLocked`, `manager.setAllWidgetsLocked`, `manager.resetDesktopPositions`, and `manager.restoreDefaultLayout`.
- [x] Add package-owned theme state: package default theme, widget definition default theme, and widget instance theme.
- [x] Add `manager.switchInstanceTheme` for changing an existing instance's package theme.
- [x] Add `manager.setPackageDefaultTheme` and ensure it affects only future instances.
- [x] Ensure `manager.addWidget` accepts an optional `themeId` chosen before adding.
- [x] Keep Manager UI light/dark mode separate from desktop widget package themes.
- [x] Keep raw bounds visible only in Developer diagnostics.
- [x] Existing smoke commands and tests still pass.

Current implementation status:

- `layout.json` now persists `selectedSizePresetId` and `placement` alongside legacy `bounds`; runtime bounds are normalized from the selected size preset and placement for compatibility with existing window code.
- Legacy layouts without `selectedSizePresetId` or `placement` are normalized from existing bounds during load.
- `manager.addWidget` accepts `sizePresetId`, `manager.switchSizePreset` writes the selected preset, and `manager.updatePlacement` writes anchor plus offset.
- Default source layout and inline first-run fallback layout include `selectedSizePresetId` and `placement`.
- Verified with `dotnet build WidgetDesk.slnx`, `dotnet test tests\WidgetDesk.Tests\WidgetDesk.Tests.csproj`, `npm run build`, and packaged `--smoke-mvp-package`.

## Suggested implementation notes

- Keep raw bounds visible only in Developer diagnostics.
- Keep renderer choice hidden from normal add flows.
- Treat size presets as part of package author intent, similar to Rainmeter skin variants.
- Add focused presentation-model tests before changing the React UI.
- Keep `manager.updateDesktopWidget` only as a temporary compatibility or Developer path if it is still needed during migration.
- Do not let React infer package hierarchy from display strings; use PackageCatalog or a Manager presentation model.

## Blocked by

Issue 13.

## 15. Align Package Implementations Around Native And Web Packages

## What to build

Make WidgetDesk's package implementation model explicit: widget manifests describe metadata and implementation entry points, while actual UI implementation is either a native compiled .NET implementation or local WebView2 assets.

Do not build a Rainmeter-style universal drawing DSL for MVP. Do not compile C# source files from package folders at runtime.

## Acceptance criteria

- [x] Widget manifests include `renderer` and `implementationRef`.
- [x] Supported renderer values are `native` and `webview2`.
- [x] Built-in widgets use package manifests plus built-in native implementation references.
- [x] Web widgets use `implementationRef` paths under `packages/<id>/web/**`.
- [x] Native public packages are documented as compiled `native/*.dll` assemblies built against a future WidgetDesk SDK.
- [x] Manager shows implementation type only in advanced or developer details.
- [x] Existing built-in widgets and WebView2 widgets still run.
- [x] Existing smoke commands and tests still pass.

## Suggested implementation notes

- Keep public native package loading out of this issue unless the SDK boundary is already stable.
- Treat `native/*.dll` as trusted code, not a sandbox.
- Use ADR 0020 as the source of truth for the extension model.

## Blocked by

Issue 14.

## 16. Harden ActionService Runtime Contract

## What to build

Harden ActionService from a silent best-effort dispatcher into a testable action registry with:

- queryable registered action ids
- `IsRegistered` check
- input validation on `Register`
- clear exception on unknown `ExecuteAsync`
- WebBridge permission check preserved before action execution
- structured errors for unknown/unauthorized actions through the existing bridge error path

## Acceptance criteria

- [x] `ActionService.RegisteredActions` exposes a queryable collection of action ids.
- [x] `ActionService.IsRegistered(string id)` returns whether an action is registered.
- [x] `Register` validates: empty/whitespace id throws `ArgumentException`, null handler throws `ArgumentNullException`.
- [x] `ExecuteAsync` throws `InvalidOperationException` for unknown action ids.
- [x] WebBridge `action.execute` preserves the existing `action.<action-id>` permission check.
- [x] Built-in MVP action ids are registered through PluginHost: `launcher.open`, `system.openUrl`, `widget.refresh`, `widget.close`, `theme.switch`, `layout.save`.
- [x] Existing runtime tests still pass.
- [x] Focused tests cover registered action execution, unknown action failure, queryable ids, PluginHost registration, Register validation, parameter passing, and permission-aware action flow.
- [x] No public plugin SDK or native package loading is introduced.

## Blocked by

Issue 15.

## 17. Resolve Native Built-Ins By Implementation Reference

## What to build

Move built-in native widget routing from a `widgetType` switch toward the same `implementationRef` resolution model that external native packages will use.

## Acceptance criteria

- [x] Add a native implementation registry keyed by `implementationRef`.
- [x] Register built-in native renderers using ids such as `builtin:WidgetDesk.ClockRenderer`.
- [x] Native renderer creation uses the widget definition's package manifest `implementationRef`.
- [x] Unknown native implementation ids produce a controlled missing-widget state or validation diagnostic, not a startup crash.
- [x] WebView2 widget resolution through package-local `web/**` still works.
- [x] Existing smoke commands and tests still pass.
- [x] Tests cover native implementationRef resolution and missing native implementation behavior.

## Suggested implementation notes

- Start with built-in renderers only; do not load external DLLs in this issue.
- Keep user-facing Manager flows free of implementation ids.
- Developer diagnostics may show renderer, implementation type, and implementationRef.

## Blocked by

Issue 16.

## 18. Define The WidgetDesk Native SDK Contract

## What to build

Create a narrow, versioned SDK contract that trusted native DLL packages can compile against without referencing app internals.

## Acceptance criteria

- [x] Add `WidgetDesk.Sdk` or an equivalent SDK contract assembly.
- [x] Define a native package entrypoint contract.
- [x] Define a package registration context for renderer/provider/action registration.
- [x] Define a renderer factory contract that does not expose `ConfigStore`, `ManagerBridge`, or raw WPF windows.
- [x] Define SDK version metadata and mismatch diagnostic shape.
- [x] Add an in-repo sample or test package that compiles against the SDK contract.
- [x] Docs state native packages are trusted code, not a sandbox.

## Suggested implementation notes

- Prefer the smallest usable contract over exposing existing app classes wholesale.
- Do not support public third-party loading yet.
- Avoid committing generated package build output.

## Blocked by

Issue 17.

## 19. Load Trusted Native Package DLLs

## What to build

Load package-local `native/*.dll` assemblies for trusted packages and let them register capabilities through the SDK context.

## Acceptance criteria

- [x] Add `NativePackageLoader`.
- [x] Use `AssemblyLoadContext` for package assembly loading.
- [x] Discover an entrypoint type implementing `INativeWidgetPackage`.
- [x] Native package entrypoints can register renderer factories.
- [x] Diagnostics cover missing DLL, missing entrypoint, version mismatch, load exception, duplicate registration, and success.
- [x] Failed native loading does not crash startup.
- [x] Developer diagnostics expose native package load results.
- [x] Untrusted or unknown native packages are disabled or restricted until trust policy exists.
- [x] Native data provider registration is bridged into `DataHub` providers.

## Suggested implementation notes

- Keep same-process loading explicitly trusted.
- Package unload can be deferred if it would complicate the first vertical slice.
- Do not implement marketplace, package signing, or remote package install in this issue.
- SDK data provider registration now adds an `IDataProvider` to `PluginHost.DataProviders`. SDK v1 only declares provider metadata, so reads return `NativeProviderReadNotImplemented` until a read callback contract is added.

## Blocked by

Issue 18.

## 20. Package Trust, Compatibility, And Publish Behavior

## What to build

Make native package loading operationally safe enough for controlled local use.

## Acceptance criteria

- [x] Add an explicit trust policy for native packages.
- [x] Packages without native trust are not loaded by default.
- [x] Protected built-in packages can load trusted built-in native implementations.
- [x] Package metadata records SDK version and minimum WidgetDesk version.
- [x] `scripts/publish-mvp.ps1` and first-run seeding preserve package `native/**` files.
- [x] Docs explain installing, disabling, rolling back, and diagnosing native packages.
- [x] Existing smoke commands and tests still pass.

## Suggested implementation notes

- Trust policy can be local and conservative for the first pass.
- Package signing and marketplace policy remain later work.
- Keep user-writable package state outside the publish directory.
- Native loading currently requires `protected: true` plus `nativeTrust: "trusted"`.

## Blocked by

Issue 19.
