# Do Not Build Third-Party .NET Sandbox In MVP

The MVP does not support sandboxed third-party .NET plugins. Same-process .NET plugins are trusted code, so WidgetDesk should first prove built-in plugin registration and Web Widget packages before exploring native plugin isolation.
