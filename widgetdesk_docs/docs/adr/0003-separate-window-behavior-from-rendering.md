# Separate Window Behavior From Rendering

WidgetWindow owns desktop behavior while Renderer owns visual content. This keeps window mechanics such as drag, click-through, and z-order out of business UI code, and lets WPF and WebView2 renderers share the same window shell.
