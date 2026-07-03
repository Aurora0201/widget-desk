# Render Manager UI With React In WebView2

The Manager should use a React UI hosted in WebView2 because package browsing, theme management, settings, and diagnostics need richer layout and faster UI iteration than hand-authored WPF control trees provide. WPF remains the native shell and runtime owner; React talks to C# through a controlled ManagerBridge, so this does not turn WidgetDesk's widget runtime or desktop windowing model into an Electron-style browser runtime.
