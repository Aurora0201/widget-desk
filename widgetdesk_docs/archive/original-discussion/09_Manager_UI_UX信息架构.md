# WidgetDesk Manager UI/UX 信息架构设计

> 文档状态：初稿  
> 适用范围：WidgetDesk 管理器 UI/UX、组件包管理、组件库、桌面组件实例管理  
> 技术背景：.NET 10 + WPF + WebView2 多窗口 Widget Runtime  
> 目标：将当前偏调试型的 `ManagerWindow` 升级为面向用户的产品化管理中心。

---

## 1. 背景与问题

当前 `ManagerWindow` 已经能够支撑 MVP 调试和运行时验证，主要功能包括：

- 切换编辑模式；
- 重载布局；
- 切换主题；
- 打开配置目录；
- 添加 widget；
- 查看 widget 实例表格；
- 编辑实例坐标、尺寸、交互模式、锁定状态；
- 编辑 settings JSON；
- 删除 widget；
- 查看运行时状态。

但是当前页面暴露的是运行时和开发者概念，例如：

```text
core.clock
core.weather
wpf
webview2
instanceId
bounds
settings JSON
Runtime 状态
```

这些概念适合开发调试，但不适合最终用户。正式管理器应该围绕用户能理解的产品概念设计，例如：

```text
组件包
分组
组件
桌面组件
主题
设置
```

因此，管理器 UI/UX 的核心调整方向不是单纯美化界面，而是重新建立信息架构。

---

## 2. 核心结论

WidgetDesk Manager 应该从当前的 **Runtime Debug Panel** 升级为：

> **组件包 + 组件库 + 桌面组件实例 + 主题设置 + 开发者诊断** 的产品化管理中心。

管理器默认界面应该展示用户概念，而不是底层运行时字段。

底层字段不应删除，但应该收敛到高级信息或开发者诊断页。

---

## 3. 核心概念模型

管理器应明确区分以下四个概念：

```text
Package / 组件包
  ↓
Group / 分组
  ↓
Widget / 组件定义
  ↓
Widget Instance / 桌面组件实例
```

这四层概念分别承担不同职责。

---

## 4. Package：组件包

### 4.1 定义

**Package 是分发和安装单位。**

一个 Package 代表一整套被安装到 WidgetDesk 中的资源。它可以包含：

- widget 定义；
- Web widget 资源；
- 主题；
- 图标；
- 预览图；
- 数据源；
- 动作；
- 默认布局；
- 文档说明。

### 4.2 示例

系统内置组件应属于默认包：

```text
WidgetDesk Core
```

在中文 UI 中可以显示为：

```text
系统组件
```

后期导入其他皮肤或组件套件时，也应作为独立组件包出现，例如：

```text
macOS Glass Suite
Minimal System Monitor
Developer Dashboard Pack
```

### 4.3 Package 的操作

Package 级别适合承载这些操作：

- 导入；
- 删除；
- 启用；
- 禁用；
- 查看详情；
- 查看包含的组件；
- 查看包含的主题；
- 查看权限需求；
- 查看作者和版本。

### 4.4 Package 不应该承载的操作

Package 不应该直接表示某个桌面上的具体小组件。具体桌面上的小组件属于 Widget Instance。

---

## 5. Group：分组

### 5.1 定义

**Group 是组件包内部的展示分类。**

一个组件包可能包含多个组件，因此需要分组来组织和展示。

### 5.2 默认系统组件分组建议

系统默认包可以分为：

```text
系统组件
  ├─ 时间与日期
  │   ├─ 时钟
  │   └─ 日历
  │
  ├─ 系统状态
  │   └─ 性能监控
  │
  ├─ 信息服务
  │   └─ 天气
  │
  └─ 快捷操作
      └─ 快捷启动器
```

### 5.3 Group 的作用

Group 主要用于：

- 组件库分类展示；
- 组件包详情页内容组织；
- 搜索与筛选；
- 帮助用户理解组件用途。

---

## 6. Widget：组件定义

### 6.1 定义

**Widget 是用户可以添加到桌面的组件类型。**

例如：

```text
时钟
日历
天气
性能监控
快捷启动器
```

它对应底层的 `WidgetDefinition`，但 UI 上不应显示为 `WidgetDefinition`，而应显示为“组件”。

### 6.2 Widget 应包含的信息

面向用户的 Widget 信息应包括：

- 名称；
- 描述；
- 预览图；
- 所属组件包；
- 所属分组；
- 推荐尺寸；
- 支持尺寸；
- 是否可交互；
- 权限需求；
- 默认主题；
- 添加按钮。

面向开发者的高级信息可以包括：

- `widgetType`；
- `renderer`；
- `requiredDataKeys`；
- `permissions`；
- settings schema；
- manifest 原始内容。

### 6.3 Widget 的操作

Widget 级别适合承载这些操作：

- 添加到桌面；
- 查看预览；
- 查看说明；
- 查看权限；
- 查看高级信息。

---

## 7. Widget Instance：桌面组件实例

### 7.1 定义

**Widget Instance 是已经放置在桌面上的某一个具体组件副本。**

例如，用户可以添加两个时钟：

```text
时钟 - 本地时间
时钟 - 东京时间
```

它们都来自同一个 Widget 定义，但拥有不同的位置、尺寸、主题和设置。

### 7.2 Instance 应包含的信息

实例级信息包括：

- 实例名称；
- 来源组件；
- 位置；
- 尺寸；
- 是否启用；
- 是否锁定；
- 是否点击穿透；
- 当前主题；
- 组件业务设置；
- 运行状态；
- 错误状态。

底层对应：

```text
WidgetInstance
layout.json 中的实例项
widgets/*.json 中的 settings
```

### 7.3 Instance 的操作

Instance 级别适合承载这些操作：

- 显示 / 隐藏；
- 定位；
- 锁定 / 解锁；
- 删除；
- 修改位置；
- 修改尺寸；
- 修改交互方式；
- 修改业务设置；
- 修改实例主题；
- 查看高级信息。

---

## 8. 四层概念的职责边界

| 层级 | 中文名称 | 主要问题 | 典型操作 |
|---|---|---|---|
| Package | 组件包 | 我安装了哪些组件套件？ | 导入、禁用、删除、查看内容 |
| Group | 分组 | 这个包里的组件如何分类？ | 浏览、筛选 |
| Widget | 组件 | 我可以添加什么？ | 添加到桌面、预览、查看权限 |
| Widget Instance | 桌面组件 | 桌面上已经放了什么？ | 移动、锁定、配置、删除 |

应避免混淆：

```text
导入 / 删除 / 禁用：操作 Package
添加到桌面：操作 Widget
拖拽 / 锁定 / 配置：操作 Widget Instance
```

---

## 9. 与现有技术模型的映射

当前技术模型可以映射为新的 UI/UX 模型：

| 当前技术概念 | UI/UX 概念 |
|---|---|
| `PluginHost` | 组件包管理 |
| `WidgetDefinition` | 组件库中的组件 |
| `WidgetInstance` | 桌面组件 |
| `Renderer` | 高级信息 / 内部实现 |
| `DataProvider` | 数据来源 / 权限信息 |
| `Action` | 组件可执行操作 |
| `layout.json` | 桌面布局 |
| `widgets/*.json` | 组件设置 |
| `ThemeEngine` | 主题页 |
| `ManagerWindow` | 管理中心 |

这意味着当前架构不需要推翻，只需要在 Manager UI 上补一层产品化抽象。

---

## 10. 推荐 Manager 信息架构

建议 Manager 主导航包含：

```text
概览
桌面组件
组件库
组件包
主题
设置
开发者
```

---

## 11. 概览页

### 11.1 目的

概览页用于快速查看当前系统状态和常用操作。

### 11.2 推荐内容

```text
当前状态
  编辑模式：开 / 关
  当前主题：macOS Glass
  已添加组件：5
  Web 组件：2
  数据状态：正常

快捷操作
  进入编辑模式
  添加组件
  打开配置目录
  重载布局
```

### 11.3 不建议显示

概览页不应显示：

- `core.clock`；
- `webview2`；
- 实例 ID；
- settings JSON；
- DataHub 内部状态。

这些信息应放在开发者页。

---

## 12. 桌面组件页

### 12.1 目的

桌面组件页用于管理已经放到桌面上的组件实例。

### 12.2 推荐展示形式

应优先使用用户友好的列表或卡片，而不是开发者表格。

示例：

```text
桌面组件

[时钟]
系统组件 / 时间与日期
位置：80, 80    尺寸：中
状态：显示中    交互：点击穿透
[配置] [定位] [锁定] [删除]

[天气]
系统组件 / 信息服务
位置：80, 240   尺寸：中
状态：显示中    交互：可点击
[配置] [定位] [锁定] [删除]
```

### 12.3 默认显示字段

默认应显示：

- 组件名称；
- 所属包；
- 所属分组；
- 显示状态；
- 锁定状态；
- 交互方式；
- 简化位置和尺寸；
- 快捷操作按钮。

### 12.4 高级字段

高级信息中再显示：

- instanceId；
- widgetType；
- renderer；
- bounds 原始值；
- settings JSON。

---

## 13. 组件库页

### 13.1 目的

组件库页是添加组件的主要入口。

用户不应该通过选择 `widgetType` 和 `renderer` 来添加组件，而应该从组件库中浏览和添加。

### 13.2 推荐结构

组件库应按 Package 和 Group 展示：

```text
组件库

系统组件
  时间与日期
    [时钟] [日历]

  系统状态
    [性能监控]

  信息服务
    [天气]

  快捷操作
    [快捷启动器]

macOS Glass Suite
  时间与日期
    [Glass Clock] [Glass Calendar]

  信息服务
    [Glass Weather]
```

### 13.3 组件卡片内容

每个组件卡片建议包含：

- 预览图；
- 组件名称；
- 简短描述；
- 推荐尺寸；
- 是否需要权限；
- 添加按钮。

示例：

```text
┌────────────────────┐
│      天气预览       │
│                    │
│ 天气                │
│ 当前天气和三日预报   │
│ [添加到桌面]         │
└────────────────────┘
```

### 13.4 Renderer 不应默认暴露

例如天气组件内部使用 WebView2，但组件库默认只需要显示“天气”。

`renderer = webview2` 可以放在高级信息中。

---

## 14. 组件包页

### 14.1 目的

组件包页用于管理已安装的组件套件。

### 14.2 推荐展示形式

```text
组件包

系统组件
作者：WidgetDesk
版本：0.1.0
包含：5 个组件，2 个主题，5 个数据源
状态：启用
[查看内容]

macOS Glass Suite
作者：User
版本：1.0.0
包含：8 个组件，1 个主题
状态：启用
[查看内容] [禁用] [删除]
```

### 14.3 包详情页

点进一个 Package 后，应显示：

```text
macOS Glass Suite

组件
  Glass Clock
  Glass Weather
  Glass Calendar

主题
  macOS Glass Dark
  macOS Glass Light

权限
  data.time.read
  data.weather.read
```

---

## 15. 单个桌面组件配置面板

选中一个桌面组件后，右侧属性面板应按用户逻辑分组。

示例：

```text
天气

基础
  显示：开
  锁定位置：关
  交互方式：可点击 / 点击穿透

布局
  位置 X
  位置 Y
  宽度
  高度
  尺寸预设：小 / 中 / 大

内容
  位置：自动 / 手动
  单位：摄氏度 / 华氏度
  显示预报：开

外观
  使用全局主题
  单独主题
  透明度
  圆角
  字体大小

高级
  组件类型：core.weather
  渲染器：webview2
  实例 ID：weather-main
  Settings JSON
```

---

## 16. 主题页

主题页负责外观选择，而不是具体组件设置。

推荐内容：

```text
当前主题
  macOS Glass

模式
  跟随系统 / 浅色 / 深色

主题列表
  macOS Glass
  Minimal Solid

基础外观
  玻璃效果：开 / 关
  动画：开 / 关
  全局圆角
  全局透明度
```

主题页应使用 ThemeEngine 的 token，而不是直接修改每个组件内部 UI。

---

## 17. 设置页

设置页负责全局行为。

推荐内容：

```text
启动
  开机自启
  启动后最小化
  显示托盘图标

窗口行为
  默认点击穿透策略
  编辑模式快捷键
  锁定时是否点击穿透

布局
  启用网格吸附
  网格大小
  吸附阈值

WebView2
  最大 Web 组件数量
  启用开发者工具
  禁止外部导航

数据
  低功耗模式
  性能数据刷新间隔
  天气刷新间隔
```

---

## 18. 开发者页

开发者页用于保留当前 ManagerWindow 的调试能力。

推荐内容：

- 当前运行中 widget 列表；
- widgetType；
- renderer；
- instanceId；
- bounds；
- 原始 settings JSON；
- layout JSON；
- DataHub 订阅状态；
- WebBridge 日志；
- PluginHost registry；
- 主题 tokens；
- 错误日志。

原则：

> 开发者能力不删除，但默认不打扰普通用户。

---

## 19. Package Manifest 建议

为了支撑组件包和组件库 UI，需要扩展 Package 级 manifest。

示例：

```json
{
  "id": "core.widgets",
  "name": "系统组件",
  "displayName": "系统组件",
  "version": "0.1.0",
  "author": "WidgetDesk",
  "description": "WidgetDesk 内置基础组件包。",
  "type": "package",
  "groups": [
    {
      "id": "time",
      "name": "时间与日期",
      "icon": "clock"
    },
    {
      "id": "system",
      "name": "系统状态",
      "icon": "activity"
    },
    {
      "id": "info",
      "name": "信息服务",
      "icon": "cloud"
    },
    {
      "id": "actions",
      "name": "快捷操作",
      "icon": "rocket"
    }
  ],
  "widgets": [
    {
      "id": "core.clock",
      "name": "时钟",
      "group": "time",
      "description": "显示当前时间和日期。",
      "preview": "previews/clock.png"
    }
  ]
}
```

---

## 20. WidgetDefinition UI 字段建议

现有 WidgetDefinition 应补充产品展示字段。

建议字段：

```json
{
  "id": "core.weather",
  "name": "天气",
  "group": "info",
  "package": "core.widgets",
  "description": "显示当前天气和天气预报。",
  "preview": "previews/weather.png",
  "badges": ["可交互"],
  "defaultSizeName": "中",
  "recommended": true,
  "advanced": {
    "renderer": "webview2"
  }
}
```

注意：

- `renderer` 仍然存在；
- 但不应作为默认 UI 的主要展示字段；
- 只在高级信息中显示。

---

## 21. 当前 ManagerWindow 改造优先级

### Phase 1：先改信息架构

保留现有功能，但改为多页或 Tab：

```text
桌面组件
组件库
主题
开发者
```

将当前表格、JSON 编辑器和运行时状态移动到开发者页或高级区。

### Phase 2：组件库卡片化

新增组件库页：

```text
系统组件
  时间与日期
    时钟
    日历
  系统状态
    性能监控
  信息服务
    天气
  快捷操作
    快捷启动器
```

用户通过卡片添加组件。

### Phase 3：桌面组件页产品化

将当前 DataGrid 改成用户友好的组件实例列表。

默认显示：

```text
时钟
天气
性能监控
```

而不是：

```text
core.clock
core.weather
webview2
```

### Phase 4：组件包管理

让 PluginHost 暴露 PackageCatalog，用于展示：

```text
系统组件
本地 Web Widget 包
后期导入包
```

### Phase 5：视觉风格统一

Manager 自身也应使用 ThemeEngine 的 token，逐步向 WidgetDesk 的整体视觉风格靠拢。

---

## 22. UI/UX 原则

### 原则 1：默认展示用户概念

默认显示：

```text
时钟
天气
系统组件
显示中
已锁定
点击穿透
```

不要默认显示：

```text
core.clock
weather-main
Passive
Interactive
webview2
```

### 原则 2：添加组件从组件库开始

错误体验：

```text
选择 widgetType: core.weather
选择 renderer: webview2
点击 Add
```

正确体验：

```text
组件库
  ↓
系统组件
  ↓
天气
  ↓
添加到桌面
```

### 原则 3：包、组件、实例职责分离

```text
包：安装和管理单位
组件：可以添加到桌面的类型
实例：已经放在桌面上的具体对象
```

### 原则 4：高级信息不删除，但默认隐藏

当前 ManagerWindow 中的大部分字段仍然有价值，但应放在：

```text
高级信息
开发者页
诊断页
```

### 原则 5：Manager 是产品管理中心，不是单纯调试器

管理器应服务普通用户的主要任务：

```text
我有什么组件？
我能添加什么？
我已经放了什么？
我如何调整它？
我如何换主题？
我如何导入新包？
```

---

## 23. 最终推荐路径

管理器的用户路径应是：

```text
组件包
  ↓
组件库
  ↓
添加组件
  ↓
桌面组件
  ↓
配置实例
```

而不是：

```text
widgetType
renderer
instanceId
bounds
settings JSON
```

---

## 24. 与架构文档的关系

本文档应作为架构文档集中关于 UI/UX 与 Manager 信息架构的补充文档，建议编号为：

```text
09_Manager_UI_UX信息架构.md
```

它依赖前置文档中的这些核心架构：

- WidgetWindow；
- WidgetRuntime；
- PluginHost；
- ConfigStore；
- ThemeEngine；
- DataHub；
- Renderer。

但本文档关注的是这些技术能力如何被组织成用户可以理解和操作的产品界面。

---

## 25. 一句话总结

> WidgetDesk Manager 应该从暴露 `widgetType / renderer / instanceId / settings JSON` 的运行时调试器，升级为围绕 `组件包 / 分组 / 组件 / 桌面组件实例` 组织的产品化管理中心；底层技术字段保留，但应移动到高级或开发者诊断区域。
