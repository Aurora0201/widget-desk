# Register Built-In Widgets Through PluginHost

Built-in widgets register through PluginHost instead of being hardcoded into WidgetRuntime. The first version is not a marketplace, but this keeps the internal architecture extensible before third-party loading is introduced.

Status: superseded by ADR 0019.

This decision remains valid only for implementation ownership: trusted C# renderers, data providers, and action handlers can still be registered through PluginHost. Product metadata for built-in widgets should move to package manifests so the built-in package follows the same package model as imported packages.
