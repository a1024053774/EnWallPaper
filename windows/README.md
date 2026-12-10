# EnWallPaper for Windows

## English

### System requirements

- Windows 10 version 1809 (build 17763) or newer, or Windows 11
- 64-bit x64 PC
- No separate .NET runtime is required; the zip is self-contained

### Install and run

1. Download `EnWallPaper-windows-x64.zip` from the CI artifacts or a release package supplied by the owner.
2. Extract it to a folder you control, for example `%LOCALAPPDATA%\Programs\EnWallPaper`.
3. Run `EnWallPaper.App.exe`. The app starts in the system tray; use the tray icon for the quick panel, or open the main window for Browse, History, Exhibition and Settings.
4. `wallart.exe` is the optional command-line tool for adding, listing and removing user catalog works.

The build is unsigned. SmartScreen or another Windows security prompt may ask for confirmation on first run. The app writes settings and history under `%APPDATA%\EnWallPaper`, and caches under `%LOCALAPPDATA%\EnWallPaper`.

### Known limitations in this port

- Labels are not machine-translated offline. Works that already have Chinese metadata show it; other labels remain in the source language.
- The macOS map view is not present.
- National Geographic archive collection is not present.
- There is no signed installer, code signature or Store package yet; use the portable x64 zip.
- Very high-resolution scans are limited by decoder memory and the same 300-megapixel guard used by the catalog loader.

## 中文

### 系统要求

- Windows 10 1809（17763）或更新版本，或 Windows 11
- x64 64 位电脑
- 不需要另外安装 .NET 运行时；zip 已自包含

### 安装和运行

1. 从 CI 构建产物或主人发布的安装包下载 `EnWallPaper-windows-x64.zip`。
2. 解压到有权限的目录，例如 `%LOCALAPPDATA%\Programs\EnWallPaper`。
3. 运行 `EnWallPaper.App.exe`。应用会进入系统托盘；托盘图标打开快捷面板，主窗口里有浏览、历史、展厅和设置。
4. `wallart.exe` 是可选命令行工具，用来添加、列出和移除用户目录里的作品。

当前构建没有代码签名，首次运行时 SmartScreen 或 Windows 安全提示可能要求确认。设置和历史写在 `%APPDATA%\EnWallPaper`，缓存写在 `%LOCALAPPDATA%\EnWallPaper`。

### 当前 Windows 版的已知限制

- 展签不做系统离线机器翻译；目录自带中文元数据的作品会显示中文，其余展签保留原文。
- 没有 macOS 版的地图视图。
- 没有国家地理往期收集。
- 还没有签名安装包、代码签名或商店包；请使用 portable x64 zip。
- 超大扫描件受解码内存和目录加载器 300 百万像素上限限制。
