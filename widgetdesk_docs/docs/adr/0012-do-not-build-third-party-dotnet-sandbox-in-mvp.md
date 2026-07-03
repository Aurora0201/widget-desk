# Do Not Build Third-Party .NET Sandbox In MVP

The MVP does not support sandboxed third-party .NET plugins. Same-process .NET plugins are trusted code, so WidgetDesk should first prove built-in plugin registration and Web Widget packages before exploring native plugin isolation.

Update: ADR 0020 keeps Native Widget Packages as a valid long-term extension path. This ADR only rejects building a third-party native sandbox in MVP. Native packages should use compiled assemblies and a stable WidgetDesk SDK when that path is implemented.
