# WebView2 Is Not The Application Runtime

WebView2 is only a renderer inside a widget window. It must not own global lifecycle, desktop window behavior, layout persistence, direct system access, or the main app architecture, because that would recreate the complexity of an Electron or Tauri-style shell.

This does not prevent the Manager from using WebView2 to host a first-party React UI. In that case WPF still owns the native Manager window and C# runtime services, while React talks to them through ManagerBridge.
