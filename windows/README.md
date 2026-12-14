# EnWallPaper for Windows

## English

**[Section Studio](../skills/enwallpaper-section/SKILL.md)** · In Extensions → Feature plugins, copy the prompt and give an AI with local file access the paths to your pictures. Sections live in `%APPDATA%\EnWallPaper\Extensions\Sections`. Quit from the tray and reopen to see them in Sources. Use gallery framing, recommended walls and automatic lighting to see your day and night designs.

**[Optional Taylor Swift gallery](https://a1024053774.github.io/EnWallPaper/extensions.html)** · Open Extensions → Download and install → Browse albums. The pack is never downloaded automatically. The catalogue and 17 original walls live under `%APPDATA%\EnWallPaper\Extensions\TaylorSwift`, outside the portable app directory. Browse can switch between original and re-recorded albums. Each album can have one photo folder. Unlinking preserves your files. Album covers and photoshoot images load online.

This unofficial fan project is unaffiliated with the artist and record labels. Photos and covers belong to their respective owners. See [credits and terms](https://a1024053774.github.io/EnWallPaper/extensions.html#install) before use.

Select Gallery Matte and a wall finish. Try the ten day and night scenes, extend the edges of your own photographs or pair silk damask and travertine with the gallery lights.

### System requirements

- Windows 10 version 1809 (build 17763) or newer, or Windows 11
- 64-bit x64 PC
- No separate .NET runtime is required; the zip is self-contained

### Install and run

1. Download [EnWallPaper 0.2.5 for Windows x64](https://github.com/a1024053774/EnWallPaper/releases/download/windows-v0.2.5/EnWallPaper-windows-x64.zip).
2. Extract it to a dedicated, empty folder you control, for example `%LOCALAPPDATA%\Programs\EnWallPaper`.
3. Run `EnWallPaper.App.exe`. The app starts in the system tray; use the tray icon for the quick panel, or open the main window for Browse, History, Extensions and Settings. Browse can switch between the page and gallery views.
4. `wallart.exe` is the optional command-line tool for adding, listing and removing user catalog works.

The build is unsigned. SmartScreen or another Windows security prompt may ask for confirmation on first run. The app writes settings and history under `%APPDATA%\EnWallPaper`, and caches under `%LOCALAPPDATA%\EnWallPaper`.

Application-owned images and catalogues are grouped under `Assets` in the portable directory. The remaining `en-us` and `zh-CN` folders are not app data: Windows App SDK requires those native MUI resource folders beside `Microsoft.ui.xaml.dll`, and moving them makes the unpackaged app fail to start. They are limited to the two interface languages the app ships.


### Updates

If you are on the 0.1.3 test build, quit it and extract 0.2.4 into a new empty folder. The fixed update helper ships with 0.1.4 and later.

Open **Settings → Updates** to control updates. Automatic checking and downloading is enabled by default; automatic restart-and-install is a separate switch and is off by default. **Check for updates** is always available manually, even when automatic updates are disabled.

Windows cannot replace a running self-contained executable in place, so there is no true hot update. The app downloads the update in the background, verifies its size and GitHub SHA-256 digest when available, extracts one staged copy under `%LOCALAPPDATA%\EnWallPaper\updates`, then exits and restarts while a small helper copies the files. Install the app in a user-writable folder; a protected folder such as `Program Files` can make the copy fail. Keep personal files outside the installation folder. The updater replaces the entire directory. Builds after 0.1.4 retain a sibling `.backup-*` folder if the new package omits any old paths.

The keyless feed is GitHub Releases. A Windows update release must be a stable (non-draft, non-prerelease) release with an asset named exactly `EnWallPaper-windows-x64.zip`, and the app version in `EnWallPaper.App.csproj` must be increased for that release. The supported publishing path is to push a tag such as `windows-v0.2.5`; the Windows workflow builds the zip and creates the stable release with the correctly named asset. The numeric version is compared. Because macOS releases share this repository, the checker scans recent releases for the Windows asset instead of assuming the newest release is for Windows.

Use the masthead to switch sections. In Extensions → Section studio, expand AI prompt examples and copy one with the Skill URL and local folder. In Browse, Map filters works by country or painter. Opening National Geographic starts a batch of up to 40 archive pages. Pause or resume in Settings. The offline pack includes collected thumbnails.

### Known limitations in this port

- Labels are not machine-translated offline. Works that already have Chinese metadata show it; other labels remain in the source language.
- The offline atlas uses a European inset and cross-region links. It does not use MapKit.
- There is no signed installer, code signature or Store package yet; use the portable x64 zip.
- Very high-resolution scans are limited by decoder memory and the same 300-megapixel guard used by the catalog loader.

## 中文

**[栏目编辑室](../skills/enwallpaper-section/SKILL.md)**　在「扩展 → 功能插件」复制指令，把指令与图片路径交给能操作本机文件的 AI。栏目保存在 `%APPDATA%\EnWallPaper\Extensions\Sections`。从托盘退出并重开后，在来源菜单中选取栏目，使用画廊装裱、按作品推荐和自动打光查看日夜布景。

**[Taylor Swift 专辑影廊](https://a1024053774.github.io/EnWallPaper/extensions.html)**　选择「扩展 → 下载并安装 → 浏览专辑」。默认不下载。16 张专辑的图录和 17 面原创展墙保存在便携目录外的 `%APPDATA%\EnWallPaper\Extensions\TaylorSwift`，升级时保留。原版与重录版分别布展，每张专辑可单独关联一个补图文件夹，解除关联保留原文件。点击当前专辑名即可换辑。16 张封面及 126 张写真、唱片内页与单曲封套按需在线读取。旧图包不会自动更新，先备份目录，再按[手动安装说明](https://a1024053774.github.io/EnWallPaper/extensions.html#install)更新并重启。

素材来源于网络，版权归原权利人所有。非官方粉丝作品，与艺人及唱片公司无关联。请阅读[来源与免责声明](https://a1024053774.github.io/EnWallPaper/extensions.html#install)。

在画廊装裱下选择墙面效果。十幅名画各有日夜搭配。选「晕染」延伸其他照片的边缘，或试试织锦花墙和拱廊石壁。

### 系统要求

- Windows 10 1809（17763）或更新版本，或 Windows 11
- x64 64 位电脑
- 不需要另外安装 .NET 运行时；zip 已自包含

### 安装和运行

可从画报报头切换栏目，在「扩展 → 栏目编辑室」展开并复制布展提示词。浏览页可按地图选画。打开国家地理后，每批最多收集 40 页往期，在设置里可暂停、续收或下载离线缩略图。

1. 下载 [Windows 0.2.5 x64 便携版](https://github.com/a1024053774/EnWallPaper/releases/download/windows-v0.2.5/EnWallPaper-windows-x64.zip)。
2. 解压到单独的、可写的空目录，例如 `%LOCALAPPDATA%\Programs\EnWallPaper`。
3. 运行 `EnWallPaper.App.exe`。应用会进入系统托盘；托盘图标打开快捷面板，主窗口里有浏览、历史、扩展和设置。浏览页可切换版面与展厅视图。
4. `wallart.exe` 是可选命令行工具，用来添加、列出和移除用户目录里的作品。

当前构建没有代码签名，首次运行时 SmartScreen 或 Windows 安全提示可能要求确认。设置和历史写在 `%APPDATA%\EnWallPaper`，缓存写在 `%LOCALAPPDATA%\EnWallPaper`。

应用自己的图片和目录数据统一放在便携目录的 `Assets` 下。剩下的 `en-us`、`zh-CN` 不是应用数据，而是 Windows App SDK 的原生 MUI 语言资源；按 Windows 的加载规则它们必须留在 `Microsoft.ui.xaml.dll` 旁，移走后未打包应用无法启动。现已裁剪到应用实际提供的两种界面语言。


### 更新

0.1.3 测试版用户请先退出应用，再手动将 0.2.4 解压到新的空目录。0.1.4 起已包含修复后的更新助手。

在 **设置 → 更新** 里控制更新。默认自动检查并下载更新；“准备好后自动重启安装”是独立开关，默认关闭。即使关闭自动更新，也随时可以手动点 **检查更新**。

Windows 不能原地替换正在运行的自包含程序，所以没有真正的热更新。应用会在后台下载更新，尽可能校验大小和 GitHub SHA-256 摘要，在 `%LOCALAPPDATA%\EnWallPaper\updates` 下只保留一份解压好的待安装副本，然后退出并由一个小助手复制文件、重新启动。请把应用安装到用户可写目录；放在 `Program Files` 这类受保护目录可能导致复制失败。更新时会替换整个安装目录，请勿混放个人文件。0.1.4 之后的构建在新包缺少旧目录中的路径时，会在同级保留 `.backup-*` 备份。

更新源是不需要账号或密钥的 GitHub Releases。发布 Windows 更新时，必须建稳定版（非 draft、非 prerelease）Release，附带名称正好是 `EnWallPaper-windows-x64.zip` 的资产，并在 `EnWallPaper.App.csproj` 里提高应用版本号。支持的发布方式是推送 `windows-v0.2.5` 这样的标签；Windows 工作流会构建 zip 并创建名称正确的稳定 Release。比较标签中的数字版本。因为 macOS 和 Windows 共用这个仓库，检查器会在最近 Release 里寻找 Windows 资产，而不是直接假设最新 Release 是 Windows 版。

### 当前 Windows 版的已知限制

- 展签不做系统离线机器翻译。目录自带中文元数据的作品会显示中文，其余展签保留原文。
- 离线地图使用欧洲示意图和跨区索引，不提供 MapKit 的连续缩放。
- 还没有签名安装包、代码签名或商店包；请使用 portable x64 zip。
- 超大扫描件受解码内存和目录加载器 300 百万像素上限限制。
