# Package Manifests Own Built-In Widget Metadata

The five built-in system widgets must be represented as a protected local package, not only as C# `RegisterWidget` calls.

Current implementation note: as of commit `54733e2`, `src/WidgetDesk.App/defaults/packages/widgetdesk-core/` is the built-in package source of truth. `PluginHost.RegisterBuiltIns` loads `PackageCatalog` and registers package manifest definitions when `widgetdesk-core` is present. The older C# hardcoded widget definitions remain only as a compatibility fallback.

Decision:

- Built-in widget metadata belongs in a package folder such as `packages/widgetdesk-core`.
- The package owns `package.json`, `widgets/*.json`, `themes/*.json`, assets, previews, categories, default theme, widget default themes, size presets, permissions, and user-facing descriptions.
- C# remains responsible for trusted implementations: WPF renderers, built-in data providers, action handlers, WebView2 renderer plumbing, and runtime integration.
- The Manager reads package structure from `PackageCatalog`; it must not infer packages from display strings or hardcoded `System Widgets` switches.
- Avoid naming the built-in package `default`; use `widgetdesk-core` or `system` because `default` conflicts with default layout, default theme, and default settings.

Target local shape:

```text
%AppData%/WidgetDesk/
  packages/
    widgetdesk-core/
      package.json
      widgets/
        clock.json
        performance.json
        launcher.json
        weather.json
        calendar.json
      themes/
        macos-glass.json
        minimal-solid.json
      web/
        weather-card/
          index.html
```

Consequences:

- The built-in package behaves like the first installed package, similar to a Rainmeter skin suite.
- Package themes only apply to widgets from their owning package.
- `layout.json` stores user-created instances and their selected package theme; it does not define widget types.
- Migration should preserve existing `core.*` widget type ids so current user layouts keep loading.
- Package import, marketplace behavior, and untrusted native plugin loading remain out of MVP scope.

Related lock decision:

- Widget lock state is per instance: `WidgetInstance.locked`.
- There is no persistent global layout lock.
- A future "lock all widgets" command is a batch operation over every instance's `locked` field, not a separate global state.
