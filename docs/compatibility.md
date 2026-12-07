# 兼容性说明

最低系统版本：**macOS 14 Sonoma**。产物是通用二进制（arm64 + x86_64）。

## 不兼容接口与降级做法

以 deployment target 14.0 编译，编译器报出的不可用接口只有 **Translation 框架一族**；其余全部接口（含 SwiftUI 新版 Map、`MenuBarExtra`、`SMAppService`、双参数 `onChange` 等）在 macOS 14 均可用，无需改动。

| 接口 | 引入版本 | 替代做法 | 旧系统上的行为差异 |
| --- | --- | --- | --- |
| Translation 框架整体（`import Translation`） | macOS 15 | `#if canImport(Translation)` + `if #available(macOS 15, *)` | macOS 14：无法机器翻译展签。设置里展签语言菜单只保留"原文"和"简体中文"两个真实可用选项，并说明原因；名画全集自带的中文标题是目录数据（Wikidata），不是翻译，仍然正常显示 |
| `LanguageAvailability` | macOS 15 | 同上 | 同上 |
| `.translationTask`（SwiftUI） | macOS 15 | 同上 | macOS 14：视图原样返回，不挂翻译任务 |
| `TranslationSession(installedSource:target:)` | macOS 26 | macOS 15–25 没有直接创建 session 的方法；session 只存在于 `.translationTask` 的闭包里。`Translator.translate` 把待译字符串暂存（stash），返回 `.needsSession`；`.translationTask` 挂在主窗口和菜单栏面板这类真正在窗口里的视图上；菜单栏图标本身不是窗口视图，不能承载任务。闭包内用拿到的 session 把暂存字符串译入缓存（`drain`），只有这次翻译确实完成后才重渲染壁纸 | macOS 15–25：展签翻译是**两阶段**的——第一次设壁纸先用原文，闭包完成后再重渲染成译文；macOS 26+ 则在 `translate` 内同步完成。功能等价，时序不同 |
| `TranslationSession.Configuration` | macOS 15 | `AppModel.translationConfig` 改用自有类型 `Translator.Request`（语言对 + 代号），在 `MainView` 的 `translationHook` 里（`if #available(macOS 15, *)` 内）转换成 `TranslationSession.Configuration` | 模型层不再依赖 macOS 15+ 类型，macOS 14 可编译运行。Configuration 本身只含语言对；同一语言对的新一轮请求靠宿重视的 `.id`（含代号）触发，不会因 Configuration 相等而漏触发 |

翻译路径由 `Translator.path` 统一决定；验证时可用 `ENWALLPAPER_TRANSLATION_PATH=macos14` 或 `macos15` 在 macOS 26 上强制对应行为。

语言包未安装时三个系统层级的行为一致：返回 `.needsDownload`，可见界面触发 `.translationTask`，系统弹出"下载翻译语言"对话框；下载完成后闭包把暂存内容译入缓存并重渲染。如果请求发生在窗口关闭时，`translationConfig` 会保留到主窗口或菜单栏面板下一次出现。

## 再降到 macOS 13 还要做什么（估算，不实现）

把 deployment target 临时改成 13.0 编译，编译器报出的错误集中在 `CountryMapView.swift` 的 SwiftUI 新版地图 API：

- `Map(initialPosition:bounds:interactionModes:scope:content:)`
- `Annotation`、`mapStyle`、`mapControls`、`MapZoomStepper`、`MapCompass`

这些都是 macOS 14 引入的。要支持 macOS 13 需二选一：用旧 API `Map(coordinateRegion:annotationItems:annotationContent:)` 重写浏览页的"地图"标签（样式控制会缩水，例如无法禁用地图控件的配色），或在 macOS 13 上隐藏"地图"标签。其余代码（含已降级的翻译路径）在 13 上无需再改。
