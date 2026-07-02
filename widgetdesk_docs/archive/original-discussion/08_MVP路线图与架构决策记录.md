# 08. MVP 路线图与架构决策记录

## 1. 文档目标

本文档用于指导 WidgetDesk 的开发阶段划分，并记录当前已经确定的关键架构决策。

目标是避免项目一开始过度设计，同时保证每一步都能向最终架构演进。

## 2. 总体开发原则

```text
先验证窗口系统，再做组件系统。
先做 WPF Renderer，再接 WebView2 Renderer。
先做内置插件化，再开放插件。
先做内存数据链路，再做复杂缓存和权限。
先做基础主题，再做高级材质。
```

最重要的 MVP 闭环是：

```text
启动程序
  ↓
读取 layout.json
  ↓
创建多个真实 WidgetWindow
  ↓
挂载 Renderer
  ↓
订阅 DataHub
  ↓
应用主题
  ↓
支持拖拽、穿透、保存布局
```

## 3. MVP-0：窗口技术验证

### 目标

验证真实多窗口路线是否可行。

### 功能

```text
- 创建多个透明 WPF Window
- 无边框
- 不显示任务栏
- 可拖拽
- 可切换编辑/展示模式
- 展示模式支持点击穿透
- 位置保存到 layout.json
- 再次启动恢复位置
```

### 暂不做

```text
- WebView2
- 真实天气
- 插件系统
- 完整主题系统
- 复杂设置界面
```

### 验收标准

```text
- 同时显示 3~5 个 widget 窗口
- 拖动后能保存位置
- 点击穿透可用
- 编辑模式可重新选中窗口
- 空闲 CPU 接近 0
```

## 4. MVP-1：WidgetRuntime + WPF Renderer

### 目标

建立 WidgetDefinition → WidgetInstance → WidgetWindow → Renderer 的核心链路。

### 功能

```text
- WidgetDefinition
- WidgetInstance
- WidgetRuntime
- RendererRegistry
- WPF Renderer
- Clock Widget
- Mock Performance Widget
- TimeProvider
- DataHub 基础订阅
```

### 验收标准

```text
layout.json 中配置 clock-main
  ↓
启动后创建 ClockWidgetWindow
  ↓
ClockRenderer 订阅 time.now
  ↓
时钟自动刷新
```

## 5. MVP-2：WebView2 Renderer + WebBridge

### 目标

验证 WebView2 作为可选 Renderer 的模式。

### 功能

```text
- WebView2WidgetRenderer
- WebWidgetHost
- WebWidgetSession
- WebBridge JSON 消息协议
- data.subscribe mock
- theme.changed mock
- settings.get mock
- weather web widget 占位页面
```

### 验收标准

```text
layout.json 中配置 weather-main renderer=webview2
  ↓
WidgetWindow 创建
  ↓
WebView2 加载本地 index.html
  ↓
JS ready
  ↓
.NET 推送 mock weather 数据
  ↓
页面显示天气卡片
```

## 6. MVP-3：ThemeEngine

### 目标

实现统一主题系统，保证 WPF 和 WebView2 视觉一致。

### 功能

```text
- theme.json 加载
- Design Tokens
- ResolvedTheme
- WPF ResourceDictionary 输出
- Web CSS Variables 输出
- macOS glass light/dark
- minimal solid
- 主题热重载
```

### 验收标准

```text
修改 theme.json
  ↓
WPF Clock 样式更新
  ↓
WebView2 Weather CSS Variables 更新
  ↓
WidgetWindow 外壳样式更新
```

## 7. MVP-4：内置组件闭环

### 目标

完成第一批真实可用组件。

### 组件

```text
时钟：WPF
性能监控：WPF
快捷启动器：WPF
天气：WebView2
日历：WebView2 或 WPF，优先 WebView2
```

### 功能

```text
- ClockWidget
- PerformanceWidget
- LauncherWidget
- WeatherWidget
- CalendarWidget
- 组件 settings 文件
- 基础设置面板或右键菜单
```

### 验收标准

用户能用它作为日常桌面组件工具。

## 8. MVP-5：配置与热重载完善

### 目标

让配置体系可长期维护。

### 功能

```text
- app.toml
- layout.json
- widgets/*.json
- plugins.json 基础结构
- 配置校验
- 配置热重载
- 布局保存防抖
- 原子写入
- 配置备份
```

### 验收标准

```text
手动修改 layout.json → 局部更新窗口
手动修改 widget settings → 组件更新
拖动窗口 → layout.json 防抖保存
配置错误 → 不崩溃，保留旧状态
```

## 9. v0.2：内部插件化

### 目标

把内置能力全面转为插件注册模式。

### 功能

```text
- BuiltinWidgetsPlugin
- WidgetRegistry
- DataProviderRegistry
- ActionRegistry
- ThemeRegistry
- RendererRegistry
```

### 不做

```text
- 第三方 .NET 插件加载
- 插件市场
- 插件签名
```

## 10. v0.3：Web Widget 包

### 目标

支持通过 manifest 加载本地 Web Widget。

### 功能

```text
- widgets/*/widget.json
- Web Widget manifest 校验
- Web Widget SDK 初版
- WebBridge 权限检查
- Web Widget 热重载
```

## 11. v0.4：Provider 与 Action 扩展

### 目标

让数据源和动作系统更可扩展。

### 功能

```text
- WeatherProvider 可替换
- LauncherProvider 完善
- ActionService 完善
- action 权限模型
- provider 配置热重载
```

## 12. v0.5：外部插件实验

### 目标

探索 trusted .NET 插件。

### 功能

```text
- plugins/*/plugin.json
- 外部 DLL 加载实验
- 插件启用/禁用
- 插件错误状态
```

### 风险

同进程 .NET 插件不是安全沙箱，只能加载可信来源。

## 13. v1.0：稳定版本目标

v1.0 应该具备：

```text
- 稳定多窗口运行时
- 5 个以上高质量内置组件
- 主题系统稳定
- Web Widget 插件稳定
- 配置热重载稳定
- 托盘和设置界面可用
- 基础插件文档
```

## 14. 架构决策记录 ADR

### ADR-001：采用 .NET 10 作为基础运行时

原因：新项目应基于当前长期支持运行时，便于长期维护。

### ADR-002：采用 WPF 作为主窗口框架

原因：项目核心是 Windows 原生多窗口管理。WPF 对多窗口、透明窗口、数据绑定和 Win32 Interop 更直接。

### ADR-003：每个 widget 是真实 WPF Window

原因：点击穿透、置顶/置底、锁定、窗口生命周期都需要逐窗口控制。

### ADR-004：采用 WPF + WebView2 混合渲染

原因：WPF 提供原生控制力，WebView2 提供漂亮 UI 和前端生态。

### ADR-005：WebView2 只是 Renderer，不是主应用运行时

原因：避免重回 Tauri/Electron 多窗口状态同步复杂问题。

### ADR-006：窗口行为和组件内容分离

`WidgetWindow` 负责窗口行为，`Renderer` 负责显示内容。

### ADR-007：所有数据必须通过 DataHub

原因：避免重复采集、刷新混乱和权限失控。

### ADR-008：DataHub 只负责读数据，ActionService 负责副作用

原因：读数据和执行动作的权限、错误处理、生命周期不同。

### ADR-009：主题系统采用 Design Tokens

原因：需要同时驱动 WPF ResourceDictionary 和 Web CSS Variables。

### ADR-010：配置按职责拆分

原因：避免单一 config.json 过大，便于热重载、调试和版本迁移。

### ADR-011：内置组件也按插件模型注册

原因：保持内部架构可扩展，避免硬编码组件类型。

### ADR-012：第一版不强依赖 WorkerW 桌面绑定

原因：WorkerW / Progman 兼容性复杂，不应阻塞核心窗口 Runtime。

### ADR-013：第一版不做第三方 .NET 插件沙箱

原因：同进程 .NET 插件无法提供强隔离。先做 Web Widget 和内部插件化。

### ADR-014：点击穿透第一版只做窗口级

原因：局部穿透尤其涉及 WebView2 命中测试，复杂度较高，后期再做。

### ADR-015：Web Widget 必须通过 WebBridge 调用能力

原因：限制 Web 组件直接访问系统资源，保持受控边界。

## 15. 后期风险清单

### 15.1 WPF 透明窗口性能

大量 `AllowsTransparency=True` 窗口可能带来性能问题。需要在 MVP-0 阶段验证。

### 15.2 WebView2 资源占用

每个 WebView2 widget 都有额外开销。需要限制数量并优先使用 WPF 实现高频组件。

### 15.3 桌面层兼容

真正 WorkerW 绑定可能受 Windows 版本、Explorer 重启、虚拟桌面影响。后期实验。

### 15.4 插件安全

同进程 .NET 插件不是安全沙箱。第三方原生插件必须标记为 trusted，长期可考虑独立进程。

### 15.5 配置热重载循环

程序内部写入配置会触发 FileWatcher，需要防抖和去重。

## 16. 推荐第一周开发任务

```text
Day 1-2：创建 .NET 10 WPF 项目，验证多透明窗口
Day 3：实现 WidgetWindow 基类和 WindowManager 雏形
Day 4：实现 layout.json 加载与位置保存
Day 5：实现编辑模式 / 展示模式 / 点击穿透
Day 6：实现 WPF Clock Renderer + TimeProvider
Day 7：整理 MVP-0 原型，记录性能和限制
```

## 17. 推荐第一阶段完成标志

当以下能力跑通后，架构可以进入下一阶段：

```text
- 多个真实 WidgetWindow 稳定显示
- 拖拽和保存位置可用
- 点击穿透可用
- WPF Renderer 可订阅 DataHub
- WebView2 Renderer 能加载本地页面
- 主题 token 能同时进入 WPF 和 Web
```
