# WidgetDesk 架构文档集

本文档集用于指导 WidgetDesk 的产品设计、系统架构、核心模块实现与长期演进。

WidgetDesk 的目标不是复刻 Rainmeter 的 INI/Skin 体系，也不是把一个 Web 应用包装成桌面程序，而是构建一个 **Windows 原生多窗口桌面组件运行时**：

> 每个 widget 是一个真实 WPF Window；窗口行为由 WPF + Win32 Interop 管理；组件内容可以由 WPF 或 WebView2 渲染；数据、主题、配置、插件和动作由统一运行时集中管理。

## 文档目录

1. [产品定位与边界](./01_产品定位与边界.md)
2. [系统抽象架构](./02_系统抽象架构.md)
3. [生命周期设计](./03_生命周期设计.md)
4. [窗口系统与交互模型](./04_窗口系统与交互模型.md)
5. [渲染体系与 WebView2 桥接](./05_渲染体系与WebView2桥接.md)
6. [DataHub 数据管理与传递链路](./06_DataHub数据管理与传递链路.md)
7. [配置、主题、插件与动作系统](./07_配置主题插件与动作系统.md)
8. [MVP 路线图与架构决策记录](./08_MVP路线图与架构决策记录.md)
9. [Manager UI/UX 信息架构设计](./09_Manager_UI_UX信息架构.md)

## 推荐阅读顺序

如果是第一次阅读，建议按编号顺序阅读。  
如果正在实现功能，建议优先阅读对应模块文档：

- 做窗口行为：阅读 `03`、`04`
- 做 WPF/WebView2 组件：阅读 `05`、`06`
- 做主题：阅读 `07`
- 做配置和热重载：阅读 `07`
- 做插件或扩展：阅读 `02`、`07`
- 做开发计划：阅读 `08`

## 总体架构一句话

WidgetDesk = `.NET 10 + WPF 多窗口 Shell` + `WPF/WebView2 可插拔 Renderer` + `DataHub` + `ThemeEngine` + `ConfigStore` + `PluginHost` + `ActionService`。
