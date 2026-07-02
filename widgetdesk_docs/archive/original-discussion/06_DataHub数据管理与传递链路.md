# 06. DataHub 数据管理与传递链路

## 1. 文档目标

本文档描述 WidgetDesk 的数据管理逻辑，包括：

```text
DataHub 定位
DataProvider 模型
数据订阅与刷新
缓存与节流
WPF Renderer 数据链路
WebView2 Renderer 数据链路
错误处理和权限边界
```

DataHub 是 WidgetDesk 的统一数据运行时。

## 2. 核心原则

所有 widget 都不直接访问系统能力和外部数据源。

```text
错误方式：
  Clock 自己开 Timer
  Weather 自己请求 API
  Performance 自己读 CPU
  Web Widget 自己 fetch 外部数据

正确方式：
  Widget 订阅 DataHub
  DataHub 调用 Provider
  Provider 统一采集和缓存
```

## 3. DataHub 的职责

DataHub 负责：

```text
- 注册 DataProvider
- 管理数据 key
- 处理订阅
- 合并重复订阅
- 控制刷新频率
- 缓存最新数据
- 推送数据变化
- 包装错误状态
- 为 WebBridge 提供受控数据接口
```

DataHub 不负责：

```text
- 执行动作
- 打开应用
- 修改主题
- 修改布局
```

这些属于 ActionService 或其他模块。

## 4. 数据命名规范

Data key 使用命名空间格式：

```text
time.now
time.date
calendar.month
calendar.events
weather.current
weather.forecast.daily
system.performance
system.cpu
system.memory
system.network
system.disk
system.battery
launcher.apps
launcher.favorites
media.current
```

命名原则：

```text
领域.资源.子资源
```

## 5. DataProvider

Provider 是实际数据源。

首批 Provider：

```text
TimeProvider
CalendarProvider
WeatherProvider
PerformanceProvider
LauncherProvider
```

每个 Provider 负责一个或多个 data key。

### 5.1 TimeProvider

```text
key:
  time.now
  time.date

refresh:
  1s 或 1min
```

### 5.2 WeatherProvider

```text
key:
  weather.current
  weather.forecast.daily

refresh:
  30min

notes:
  具体天气服务可替换，不应写死在 widget 内。
```

### 5.3 PerformanceProvider

```text
key:
  system.performance
  system.cpu
  system.memory
  system.network
  system.disk

refresh:
  1s

notes:
  底层采样应尽量合并，避免多个组件重复采集。
```

### 5.4 LauncherProvider

```text
key:
  launcher.apps
  launcher.favorites

refresh:
  manual / event-driven
```

## 6. DataSnapshot

Provider 输出不应是裸数据，而应是统一快照。

```text
DataSnapshot
  ├─ key
  ├─ value
  ├─ timestamp
  ├─ freshness
  ├─ source
  └─ error
```

`freshness` 用于描述：

```text
Fresh：新数据
Stale：旧缓存
Loading：加载中
Error：发生错误
```

这样 UI 可以正确处理加载、错误和旧缓存状态。

## 7. 订阅模型

Widget 通过 DataHub 订阅数据。

```text
Renderer / ViewModel
  ↓
DataHub.Subscribe(key, parameters)
  ↓
SubscriptionGroup
  ↓
Provider watcher
```

DataHub 应合并相同 key + 相同参数的订阅。

例如：

```text
weather.current?location=Tokyo
weather.current?location=Tokyo
```

应该只请求一次天气数据，然后广播给多个订阅者。

但：

```text
weather.current?location=Tokyo
weather.current?location=Shanghai
```

这是两个不同订阅组。

## 8. 刷新调度

DataHub 不允许每个 widget 自己创建刷新 timer。

刷新由 RefreshScheduler 管理。

推荐默认刷新策略：

| 数据 | 刷新策略 |
|---|---|
| time.now | 1s 或 1min |
| system.performance | 1s |
| weather.current | 30min |
| calendar.month | daily / manual |
| launcher.apps | manual / event-driven |

后期可支持低功耗模式：

```text
性能监控 1s → 3s
时间秒级 → 分钟级
天气 30min → 60min
动画降低频率
```

## 9. 缓存策略

DataHub 至少应有内存缓存。

```text
MemoryCache:
  time.now
  system.cpu
  system.memory
  weather.current latest

DiskCache，后期:
  weather
  launcher icons
  calendar events
```

缓存作用：

```text
- 新 widget 创建后立即显示旧数据
- 网络失败时显示 stale 数据
- 避免重复请求
- WebView2 重载后快速恢复
```

MVP 只需要 MemoryCache。

## 10. WPF Renderer 数据链路

```text
DataProvider
  ↓
DataHub
  ↓
WPF ViewModel
  ↓
Observable Property
  ↓
WPF Binding
  ↓
WPF View
```

示例：

```text
TimeProvider → DataHub → ClockViewModel → TimeText → ClockView
```

WPF ViewModel 负责订阅和释放订阅。

## 11. WebView2 Renderer 数据链路

```text
Web Widget JS
  ↓
@widgetdesk/sdk subscribe
  ↓
WebBridge
  ↓
DataHub
  ↓
Provider
  ↓
DataSnapshot
  ↓
WebBridge post event
  ↓
JS callback
  ↓
Web UI 更新
```

Web 侧示例：

```js
widget.subscribe("weather.current", { location: "Tokyo" }, snapshot => {
  renderWeather(snapshot.value)
})
```

对应消息：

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

## 12. 权限模型

DataHub 权限命名：

```text
data.time.read
data.weather.read
data.calendar.read
data.system.cpu.read
data.system.memory.read
data.launcher.apps.read
```

Web Widget 订阅数据前必须经过权限检查。

内置 WPF 组件第一版可视为 trusted，但仍建议保留权限字段。

## 13. 错误处理

Provider 失败时，不应直接抛给 UI。

应返回：

```text
DataSnapshot.Error
```

错误类型示例：

```text
NetworkUnavailable
ProviderTimeout
PermissionDenied
InvalidParameters
ProviderUnavailable
```

UI 处理策略：

```text
展示模式：尽量静默、显示旧缓存或小错误标记
编辑模式：显示详细错误
Web Widget：收到 error response 或 error snapshot
```

## 14. ActionService 与 DataHub 的边界

DataHub 只负责读数据。

动作执行属于 ActionService。

例如：

```text
读取应用列表：DataHub → launcher.apps
打开应用：ActionService → launcher.open
```

Web 侧：

```js
widget.subscribe("launcher.apps", callback)
widget.invoke("launcher.open", { appId: "vscode" })
```

这可以保持读操作和副作用操作的边界清晰。

## 15. DataHub 和配置热重载

当 app.toml 中刷新频率变化：

```text
ConfigStore 检测变化
  ↓
DataHub 更新 RefreshPolicy
  ↓
相关 SubscriptionGroup 重启或调整 timer
```

当 WeatherProvider 配置变化：

```text
ProviderConfigChanged
  ↓
WeatherProvider Reload
  ↓
DataHub 刷新 weather.current
  ↓
Widget 更新
```

## 16. Provider 生命周期

Provider 不应永久运行。

```text
第一个订阅者出现
  ↓
启动 watcher

最后一个订阅者取消
  ↓
延迟停止 watcher
```

建议延迟停止，避免 widget 重载导致频繁启动/停止。

## 17. MVP DataHub 范围

MVP 只需要：

```text
- ProviderRegistry
- DataHub.Subscribe
- DataHub.GetLatest
- MemoryCache
- Interval refresh
- DataSnapshot
- TimeProvider
- MockPerformanceProvider
- MockWeatherProvider
- WebBridge data.subscribe
```

暂不做：

```text
- 磁盘缓存
- 多 Provider fallback
- 复杂节流策略
- 插件 Provider
- 可见性检测降频
- 跨进程数据总线
```

## 18. 核心原则总结

```text
1. Widget 不直接采集数据。
2. Web Widget 不直接请求系统或敏感数据。
3. DataHub 合并重复订阅。
4. 高频数据必须由 DataHub 统一节流。
5. Provider 失败通过 DataSnapshot.Error 表达。
6. DataHub 只负责读数据，ActionService 负责副作用。
7. MVP 先打通统一数据链路，再扩展缓存和插件。
```
