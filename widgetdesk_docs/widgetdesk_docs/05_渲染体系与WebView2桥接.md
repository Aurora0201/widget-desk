# 05. 渲染体系与 WebView2 桥接

## 1. 文档目标

本文档描述 WidgetDesk 的渲染体系，包括：

```text
Renderer 抽象
WPF Renderer
WebView2 Renderer
WebBridge 通信协议
Web Widget SDK
主题与数据如何进入 Renderer
```

核心原则是：

> WPF 负责窗口运行时，WebView2 只是可选渲染器，不能变成另一个 Tauri。

## 2. Renderer 的定位

Renderer 是 WidgetWindow 内部的内容渲染层。

```text
WidgetWindow
  ├─ Shell：窗口行为
  └─ Renderer：组件内容
```

Renderer 不负责：

```text
- 创建真实窗口
- 控制窗口层级
- 控制点击穿透
- 保存布局
- 管理全局生命周期
```

Renderer 负责：

```text
- 创建组件 UI
- 显示数据
- 响应 settings 更新
- 响应主题更新
- 响应编辑模式变化
- 释放 UI 资源
```

## 3. Renderer 类型

当前内置两类 Renderer：

```text
WPF Renderer
WebView2 Renderer
```

### 3.1 WPF Renderer

适合：

```text
- 高频刷新组件
- 性能监控
- 快捷启动器
- 基础时钟
- 系统状态
- 低资源占用组件
```

优势：

```text
- 与 .NET 数据绑定自然融合
- 开销低
- 调试简单
- 与窗口系统一致
```

### 3.2 WebView2 Renderer

适合：

```text
- 天气卡片
- 日历卡片
- 复杂 CSS 布局
- 高表现力动画
- 第三方 Web Widget
```

优势：

```text
- HTML/CSS/JS 开发效率高
- 视觉效果容易做漂亮
- 前端生态可复用
```

限制：

```text
- 不应直接访问系统能力
- 不应直接请求敏感数据
- 不应无限制创建大量 WebView2 实例
- 所有能力必须通过 WebBridge
```

## 4. Renderer 创建链路

```text
WidgetRuntime
  ↓
读取 WidgetInstance.renderer
  ↓
RendererRegistry 查询 renderer factory
  ↓
创建 IWidgetRenderer
  ↓
WidgetWindow.RendererHost 挂载 Renderer View
  ↓
Renderer.InitializeAsync()
```

示例：

```text
core.performance → wpf renderer
core.weather → webview2 renderer
```

## 5. WPF Renderer 数据流

```text
WPF View
  ↓
ViewModel
  ↓
DataHub.Subscribe(key)
  ↓
DataSnapshot
  ↓
Observable Property
  ↓
WPF Binding 更新 UI
```

WPF Renderer 应使用 MVVM。

### 示例

```text
ClockView
  ↓
ClockViewModel
  ↓
订阅 time.now
  ↓
TimeText 更新
  ↓
TextBlock 显示
```

## 6. WebView2 Renderer 结构

WebView2 Renderer 由三部分组成：

```text
WebView2WidgetRenderer
  ↓
WebWidgetHost
  ↓
WebView2 / WebView2CompositionControl
  ↓
本地 index.html
```

建议优先使用 `WebView2CompositionControl`，以便 WPF 编辑覆盖层能正常显示在 WebView2 之上。

## 7. WebView2 Renderer 初始化流程

```text
WidgetWindow 创建
  ↓
WebView2WidgetRenderer 创建 WebWidgetHost
  ↓
初始化 WebView2 环境
  ↓
加载 widget entry HTML
  ↓
建立 WebWidgetSession
  ↓
发送 init 消息
      - instanceId
      - widgetType
      - settings
      - theme tokens
      - editMode
  ↓
JS SDK ready
  ↓
Web Widget 渲染 UI
```

## 8. WebBridge 设计原则

WebView2 页面不能直接访问 .NET 内部对象，也不能直接使用系统能力。

所有通信必须走 WebBridge：

```text
Web Widget JS
  ↓
window.chrome.webview.postMessage
  ↓
WebMessageRouter
  ↓
PermissionService
  ↓
DataHub / ActionService / ThemeEngine / SettingsStore
```

.NET 推送给 JS：

```text
DataHub / ThemeEngine
  ↓
WebWidgetSession
  ↓
PostWebMessageAsJson
  ↓
window.chrome.webview message event
  ↓
Widget JS SDK
```

## 9. WebBridge 消息协议

采用 JSON-RPC 风格。

### 9.1 JS 请求数据订阅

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

### 9.2 .NET 响应

```json
{
  "id": "req-001",
  "type": "response",
  "ok": true,
  "result": {
    "subscribed": true
  }
}
```

### 9.3 .NET 推送数据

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
      "freshness": "fresh",
      "timestamp": "2026-07-02T10:00:00+09:00"
    }
  }
}
```

### 9.4 .NET 推送主题

```json
{
  "type": "event",
  "event": "theme.changed",
  "payload": {
    "tokens": {
      "color.background.card": "rgba(255,255,255,0.32)",
      "radius.card": "24px"
    },
    "cssVariables": {
      "--wd-color-background-card": "rgba(255,255,255,0.32)",
      "--wd-radius-card": "24px"
    }
  }
}
```

## 10. Web Widget SDK

Web Widget 不应该直接使用 WebView2 原始 API。

应提供 `@widgetdesk/sdk`：

```js
import { widget } from "@widgetdesk/sdk"

widget.onReady(async () => {
  const settings = await widget.getSettings()
  const theme = await widget.getTheme()

  widget.subscribe("weather.current", { location: settings.location }, snapshot => {
    renderWeather(snapshot.value)
  })
})

widget.onThemeChanged(theme => {
  widget.applyTheme(theme)
})

widget.onEditModeChanged(isEditMode => {
  document.body.classList.toggle("wd-edit-mode", isEditMode)
})
```

SDK 封装：

```text
postMessage
request/response 映射
事件监听
主题 CSS Variables 应用
错误处理
```

## 11. Web Widget 包结构

```text
widgets/
  weather-card/
    widget.json
    dist/
      index.html
      assets/
        widget.js
        style.css
```

`widget.json` 示例：

```json
{
  "id": "core.weather",
  "name": "Weather",
  "version": "0.1.0",
  "renderer": "webview2",
  "entry": "dist/index.html",
  "defaultSize": {
    "width": 360,
    "height": 220
  },
  "permissions": [
    "data.weather.read"
  ],
  "data": [
    "weather.current"
  ]
}
```

## 12. WebView2 权限边界

Web Widget 默认规则：

```text
- 只能加载本地 widget entry
- 禁止任意外部导航
- 禁止弹出新窗口
- 禁止直接访问本地文件
- 禁止直接执行进程
- 网络请求原则上通过 DataProvider
- 本地动作通过 ActionService
```

权限检查位置：

```text
WebBridge data.subscribe
WebBridge action.execute
ActionService 执行前
DataHub 订阅前
```

## 13. WebView2 数量控制

WebView2 相比 WPF 更重。

建议第一版：

```text
- 默认最多同时启用 3~5 个 WebView2 widget
- 超过数量时给出提示
- 高频数据组件优先使用 WPF
- WebView2 主要用于天气、日历和视觉卡片
```

这不是硬性技术限制，而是早期稳定性策略。

## 14. 主题进入 Renderer

### 14.1 WPF Renderer

```text
ThemeEngine
  ↓
WPF ResourceDictionary
  ↓
DynamicResource
  ↓
WPF View
```

### 14.2 WebView2 Renderer

```text
ThemeEngine
  ↓
WebThemePayload
  ↓
WebBridge theme.changed
  ↓
JS SDK apply CSS Variables
  ↓
Web Widget CSS
```

Web CSS 示例：

```css
.card {
  background: var(--wd-color-background-card);
  border-radius: var(--wd-radius-card);
  box-shadow: var(--wd-shadow-card);
  color: var(--wd-color-text-primary);
}
```

## 15. Renderer 错误处理

Renderer 失败不得导致主程序崩溃。

```text
WPF Renderer 创建失败 → WidgetErrorView
WebView2 初始化失败 → RendererErrorView
HTML 加载失败 → WebWidgetErrorView
JS 报错 → 记录日志，编辑模式显示详情
权限不足 → 返回错误响应给 JS
```

错误响应示例：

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

## 16. MVP Renderer 范围

第一版 Renderer 只需要完成：

```text
WPF Renderer：
  - Clock
  - Performance mock

WebView2 Renderer：
  - 加载本地 weather/index.html
  - init 消息
  - JS ready
  - theme.changed
  - data.changed mock

WebBridge：
  - data.subscribe
  - settings.get
  - theme.get
  - action.execute 占位
```

不要一开始做完整 Web SDK 生态。

## 17. 核心原则总结

```text
1. Renderer 只负责显示，不负责窗口行为。
2. WebView2 只是 Renderer，不是应用运行时。
3. Web Widget 只能通过 WebBridge 调用受控能力。
4. WPF Renderer 用于轻量高频组件。
5. WebView2 Renderer 用于高表现力组件。
6. 主题通过 Design Tokens 同时适配 WPF 和 Web。
7. WebView2 数量需要控制，避免资源失控。
```
