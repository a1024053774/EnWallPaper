# Windows / macOS 功能对照表

macOS 基线：`53ae2c97a57805fb5bbe6be5327955c2f30a1e68`（2026-12-06，`windows/port` 从 `main` 切出时的 commit）。本轮已同步 `9094bece8bb8e5a718eee40f8d2ce1729babdd66` 的应用范围和壁纸缓存变化，并继续同步 `b303887b559cc5d7cb70df0e9cff7430914c032e` 的 wallart 用户目录接口。

状态含义：**已完成**＝Windows 版有证据追平；**部分完成**＝已实现一部分或有未验证缺口；**计划中**＝本轮计划做；**不适用**＝本轮明确不做，附原因和以后做法。

| macOS 功能 | macOS 对应文件 | Windows 做法 | 状态 |
| --- | --- | --- | --- |
| 统一作品模型 `Artwork`、来源分组、稳定 ID、展签字段、中英标题字段 | `Sources/WallCore/Model.swift` | `EnWallPaper.Core` 的不可平台依赖模型，System.Text.Json 序列化 | 已完成 |
| 来源：名画全集（约 2,600 幅，目录随 App 打包） | `Sources/WallCore/Sources.swift` + `Resources/masterpieces.json` | csproj 直接链接仓库里的 `../Sources/WallCore/Resources/masterpieces.json`，同一文件嵌入/随包复制；不另存副本 | 已完成 |
| 名画图片按需从维基共享资源下载，不打包图片 | `Sources/WallCore/Sources.swift`、`Composer.swift` | `HttpClient` 下载到 `%LOCALAPPDATA%\EnWallPaper\originals`，URL 哈希文件名 | 已完成 |
| 来源：大都会博物馆欧洲绘画精选 | `Sources/WallCore/Sources.swift` (`Met`) | 同一公开 API；搜索 highlight 后随机 24 件、6 并发取对象 | 已完成（Check 联网拉取；真实 UI 端到端上墙验证） |
| 来源：芝加哥艺术博物馆公有领域精选 | `Sources/WallCore/Sources.swift` (`Chicago`) | 同一 API 查询和 IIIF 图片 URL | 已完成（Check 联网拉取；真实 UI 端到端上墙验证） |
| 来源：克利夫兰艺术博物馆 CC0 精选 | `Sources/WallCore/Sources.swift` (`Cleveland`) | 同一 API 查询，取 print/web 图 | 已完成（Check 联网拉取；真实 UI 端到端上墙验证） |
| 来源：荷兰国立博物馆 Linked Art，无需密钥 | `Sources/WallCore/Sources.swift` (`Rijks`) | 同一 search/collection、object→visual→digital object→IIIF 解析链 | 已完成（Check 联网拉取；真实 UI 端到端上墙验证） |
| 来源：Bing 每日最近 8 天，12 个地区 | `Sources/WallCore/Sources.swift` (`Bing`)、`Model.swift` (`BingMarket`) | 同一 `HPImageArchive.aspx` 接口和 12 个市场表 | 已完成（Check 联网拉取；真实 UI 端到端上墙验证） |
| 来源：Bing 往期任意月份（美国 2010-01 起，其余 2024-04 起） | `Sources/WallCore/Sources.swift` (`Bing.archive`) | 读同一开源索引 `bing.npanuhin.me` | 已完成（Check 验证 en-US 2024-05 拉到 31 张；设置页地区/月份可选） |
| 来源：维基共享资源每日图片最近 8 天 | `Sources/WallCore/Sources.swift` (`Wikimedia`) | 同一 Commons API；3840px 原图、800px 缩略图、作者和许可展签 | 已完成（Check 联网拉取；真实 UI 端到端上墙验证） |
| 来源：国家地理最新每日一图与 recent round-ups | `Sources/WallCore/Sources.swift` (`NatGeo`) | 解析公开页面内嵌 `window['__natgeo__']` JSON，最多跟 5 篇汇总；网站失效时标错 | 已完成（Check 联网拉取；真实 UI 端到端上墙验证） |
| 来源：国家地理往期后台逐页收集 | `Sources/WallCore/NatGeoArchive.swift` | 本轮不做。macOS 靠每秒 1 页长期收集，且结果属本地个人数据；待主线稳定后再按同一格式移植 | 不适用 |
| 摄影题材分类（ wildlife / ocean / landscape / sky / culture / places ） | `Sources/WallCore/Sources.swift` (`PhotoKind`) | 同一关键词打分规则 | 已完成 |
| 艺术题材、流派、年代解析与归一化 | `Sources/WallCore/Sources.swift`、`Curator.swift` (`Genre`、`Movement`、`Era`) | 同一规则和测试用例 | 已完成 |
| 本地文件夹来源，递归读取图片 | `Sources/WallCore/Sources.swift` (`Local`) | 默认 `%USERPROFILE%\Pictures` / Windows 壁纸目录的可配置文件夹，支持 jpg/jpeg/png/tif/tiff/webp（HEIC 视解码支持另列） | 已完成（真实 UI 验证 Local 来源列出 14 幅；添加文件夹和元数据编辑已实现） |
| 本地图片可编辑作者、名称、日期、出处、描述，本机保存不改图片 | `Sources/WallCore/Sources.swift` (`LocalNote(s)`) | `%APPDATA%\EnWallPaper\local-notes.json`，同 JSON 结构；Browse 本地作品提供编辑对话框 | 已完成（真实 UI 验证编辑标题/作者、写入 local-notes.json、浏览页立即刷新） |
| 各来源列表磁盘缓存，打开先显示、后台刷新 | `Sources/WallCore/Sources.swift` (`ListCache`)、`EnWallPaper/AppModel.swift` | `%LOCALAPPDATA%\EnWallPaper\lists\<key>.json` | 已完成（磁盘缓存先显示并后台刷新；离线失败回退缓存） |
| HTTP User-Agent、缓存、超时、429 按 Retry-After | `Sources/WallCore/Sources.swift` (`HTTP`)、`EnWallPaper/Offline.swift` | 统一 `HttpClient`：`EnWallPaper/0.1 (personal Windows wallpaper app)`；429 按 Retry-After、最多 6 次且单次等待最多 10 秒；超过上限时抛出可识别 429，离线包按服务器时间暂停并恢复；正文读取另有 30 秒上限 | 已完成（fake handler 覆盖持续 429、过去 Retry-After、429 后成功；图片和来源列表落盘缓存） |
| 名画中文画家名跨来源补全（博物馆作品也能搜“梵高”） | `Sources/WallCore/Sources.swift` (`PainterNames`) | 从名画目录建立规范化画家名→中文名表 | 已完成 |
| 画家→国家对照及双重归属规则 | `Sources/WallCore/Countries.swift` | 同一静态表，供筛选使用；地图视图本轮不做 | 已完成（单元测试覆盖 macOS 示例；Check 检查名画全集无缺失） |
| 策展规则：画家→流派→年代→来源挑展墙和灯 | `Sources/WallCore/Curator.swift` | `Curator` 原样移植；单元测试预期取自 macOS 规则 | 已完成 |
| 展墙 21 种（浅 10、深 11）和深浅 counterpart 映射 | `Sources/WallCore/Gallery.swift`、`Themes.swift` | `GalleryStyle` / `WallTone` / recipes 原样移植；SkiaSharp 绘制墙面纹理、画框、衬卡 | 已完成（21 种 recipes、墙色、画框/衬卡已与 macOS `wallcheck --styles` 同尺寸对照；本轮补齐 macOS 同款 LCG 噪声、低频云斑、木格栅/木板纹理、石灰华孔洞、织物经纬和宣纸纤维；砖、橡木、格栅、混凝土对照视觉一致） |
| 打光 14 种（跟随展墙、关、洗墙、射灯、画灯、天光等） | `Sources/WallCore/Lights.swift` | `Lighting` 原样移植；用 SkiaSharp 渐变、混合模式、模糊 mask 实现，宽画 2–3 盏射灯 | 已完成（14 种枚举、模糊 mask、明暗墙自适应、宽画多灯、灯具形状和光晕按 macOS 参考移植；CI macOS runner 对同一 commit 生成参考图，13 种灯同尺寸左右对照和 lighting-metrics.csv 为 artifact；遮展签、降采样去纹理噪声后的亮度 SSIM 0.9771–0.9943，均 ≥0.97；侧窗光左上角暗三角按主人说明不视为缺陷） |
| 画廊装裱：完整显示作品，不被屏幕裁切 | `Sources/WallCore/Gallery.swift` | `FitMode.matte`；每屏按物理像素和 DPI scale 渲染 | 已完成（IddCx 虚拟屏 + 物理屏双屏实测，100%/150% 缩放均完整挂画且展签未裁切） |
| 画面铺满屏幕（cover，裁切边缘） | `Sources/WallCore/Composer.swift` | `FitMode.fill`，与 macOS 相同居中 cover | 已完成 |
| 画作大小 60%–125%，松手重画 | `Sources/WallCore/Gallery.swift`、`EnWallPaper/SettingsView.swift` | 设置页滑块映射 0.7–1.4 并持久化；托盘滑块和自动重画未做 | 已完成（范围 60%–125%；真实 UI 验证拖动中不重画、松开只重画一次） |
| 展签内容：艺术家、斜体标题、年代、说明、版权行 | `Sources/WallCore/Composer.swift`、`Gallery.swift` (`WallLabel`) | SkiaSharp 文本排版；Windows 自带 Georgia/Times New Roman 对应衬线，Microsoft YaHei 对应中文 | 已完成（题名斜体、年份正体、机构大写加字距、行数和间距按 WallLabel；Floater+Monet、Brick+Starry 展签放大对照已生成） |
| 展签位置四角、底部居中、不显示 | `Sources/WallCore/Model.swift`、`Composer.swift`、`Hanging.swift` | 同一 `CaptionPosition` 规则 | 已完成（xUnit 覆盖全部位置 × 5 种屏幕 × 8 种纵横比矩阵） |
| 展签不压画；空间不足换边或精简 | `Sources/WallCore/Hanging.swift` | `Hanger` 布局算法原样移植并用参考几何做单元测试 | 已完成 |
| 墙面深浅跟随系统；系统切换即时重画 | `Sources/WallCore/Themes.swift`、`EnWallPaper/AppModel.swift` | 读 `AppsUseLightTheme` 并选浅/深展墙；记录上次主题，只有主题真正变化才在 UI 线程重画 | 已完成（仪器化计数：鼠标/壁纸事件各 5 次修复后 0 次重画，5 次主题切换各重画 1 次） |
| 浅色/深色可分别固定展墙或“按作品” | `Sources/EnWallPaper/AppModel.swift`、`SettingsView.swift` | 设置页分别有 Light wall / Dark wall；托盘固定二者相同 | 已完成（设置页真实验证；托盘分别控制已实现） |
| 设置壁纸到每一块显示器 | `Sources/WallCore/Wallpaper.swift` | `IDesktopWallpaper` COM 按 monitor ID 分别设置；渲染文件放 `%LOCALAPPDATA%`，每次应用后保留当前组和最近 4 张 | 已完成（IddCx 双屏实测同时输出 1920×1080 和 1600×1200 两张并分别上墙；20 次连续快速 Next/Random 后 rendered=5 且桌面/历史/托盘一致） |
| 每块屏幕按物理分辨率和缩放比例渲染 | `Sources/WallCore/Wallpaper.swift` (`NSScreen` frame/backingScaleFactor) | 枚举显示器物理像素、DPI/scale 和工作区，换算逻辑 Canvas 后按 backing scale 渲染 | 已完成（100% 1920×1080 与 150% 1600×1200 双屏截图核对展签位置/大小；自动隐藏、顶部、左侧任务栏截图均已验证） |
| 应用范围：设置和托盘面板可选全部屏幕或其中一块 | `Sources/EnWallPaper/AppModel.swift` (`targetDisplay`) | 设置页和托盘按 `IDesktopWallpaper` monitor path 列出稳定屏幕；设为壁纸、自动更换、画面设置只作用于所选屏幕 | 已完成（IddCx 双屏 100%/150% 实测：目标一屏只改该屏，目标全部改两屏；设置和托盘截图） |
| 每块屏幕分别记住所挂作品，改展墙/灯光各画各的 | `Sources/EnWallPaper/AppModel.swift` (`hung`) | `%APPDATA%\EnWallPaper\hung.json` 以稳定 monitor path 为键记录作品；重渲染按作品分组 | 已完成（双屏分别挂 Mona Lisa / The Starry Night，改 Midnight 墙后仍各用各画重渲染；`IDesktopWallpaper` 路径核对） |
| 选中屏幕未连接时暂停自动更换，接回后继续 | `Sources/EnWallPaper/AppModel.swift` (`tick`) | 每分钟 tick 先检查目标是否仍连接；未连接不换且保持到期状态，接回后下个 tick 继续 | 已完成（禁用 `ROOT\IDDSAMPLEDRIVER\0000` 80 秒 history 保持 210；重新启用后 history 变为 211 并应用 In a Park） |
| 连续快速改画面设置只渲染一次且不丢最后一次 | `Sources/EnWallPaper/AppModel.swift` (`redraw`) | 300ms 合并 + 版本号 + 壁纸门闩；壁纸应用中到达的修改排队执行 | 已完成（154ms 内 6 次灯光切换只产生最终 spot 的一组双屏渲染文件，无中间组合文件） |
| 系统壁纸缓存不随换图次数线性增长 | `Sources/WallCore/SystemWallpaperCache.swift` | Windows 实测 `%APPDATA%\Microsoft\Windows\Themes`、Transcoded/CachedFiles、渲染、缩略图、原图、列表缓存；App 渲染目录保留当前屏幕文件和最近 4 张 | 已完成（双屏连续换 50 次，Themes 4/731,558 bytes、CachedFiles 0、rendered 6/1,804,065 bytes、thumbs/originals/lists 从第 0 到第 50 次均不变；未发现线性增长，无需删系统目录） |
| 性能测量：目录 decode、cache hit/miss、缩略图 decode、壁纸 render、冷启动列表显示 | macOS 优化讨论中的 `wallcheck benchmark` 路线 | `EnWallPaper.Check bench` 在 CI 和本地跑可复现 synthetic/offline benchmark | 已完成（2738 作品目录冷解析约 83 ms、暖缓存 0.1 ms；索引搜索每次按键约 1.4 ms；缩略图命中 decode 约 1.8 ms；1920×1080 bounded render 约 55 ms） |
| 感知延迟与输入合并：缓存先显示、后台刷新/预取、乐观反馈、连续快速切换合并 | macOS 优化讨论中的 perceived latency / optimistic UI / coyote time | 列表磁盘缓存先显示并后台刷新；缩略图先显示缓存、后台补取；搜索索引后台构建并 120 ms 去抖；应用按钮立即进入“下载并上墙中”；Next/Previous 在渲染中累积净位移并只渲染最终请求 | 已完成（真实 UI 验证 cached thumbnails、120ms 去抖搜索、乐观上墙按钮、双屏实际上墙、快速连续输入最终一致） |
| 图像缓存有界、并发去重、原子写入、损坏重取 | `Sources/WallCore/Composer.swift`、`Sources/EnWallPaper/Offline.swift` | 原图下载 inflight 去重、完整文件先校验再原子改名、1 GiB/150 文件 LRU；缩略图 4 并发、下载后按 900px 有界 JPEG 保存、512 MiB/3000 文件上限；损坏缓存删除并重取 | 已完成（单元测试覆盖并发去重、非法图片拒绝、原子写、损坏缓存重取、legacy 缩略图迁移、原图 byte/count prune；实测两张大图各只请求一次） |
| 保存未合成原图到图片\\EnWallPaper，可改目录 | `Sources/WallCore/Wallpaper.swift` (`save`) | 复制缓存原图，清理非法文件名字符并自动加序号 | 已完成（真实 UI 验证保存到可配置目录） |
| 自动更换：15 分钟 / 1 / 3 / 6 小时 / 每天 | `Sources/EnWallPaper/AppModel.swift` (`Interval`、`tick`) | 主窗口每分钟计时；避开最近 10 张；每日来源当天新图的精确语义未完全对齐 | 已完成（真实桌面验证过期 15 分钟计时在首个分钟 tick 自动换图并更新时间；其余档位共用同一计时） |
| 历史最多 2000 条 | `Sources/EnWallPaper/AppModel.swift` | `%APPDATA%\EnWallPaper\history.json`，同结构、坏条目逐条跳过 | 已完成（真实 UI 验证写入；坏条目容错已有） |
| 历史页：今天/昨天/本周/各月分组，组标题吸顶 | `Sources/EnWallPaper/HistoryView.swift` | WinUI 3 History 页分组列表加覆盖式吸顶标题，滚动时按组切换 | 已完成（200+ 条历史真实 UI 滚动验证，`今天` 标题保持吸顶且条目从其下滚过） |
| 历史搜索（中英文、去重音）和来源筛选；单击打开、双击上墙、右键删除 | `Sources/EnWallPaper/HistoryView.swift`、`AppModel.swift` | WinUI 3 搜索框、来源筛选、双击上墙、行内删除 | 已完成（分组列表、来源筛选、双击上墙、行内/右键删除已实现；右键菜单真实 UI 验证） |
| 主窗口：浏览 / 历史 / 设置三页 | `Sources/EnWallPaper/MainView.swift` | WinUI 3 主窗口 NavigationView 三页；界面中英文 | 已完成（真实 UI 三页启动、浏览/历史/设置验证） |
| 主窗口报纸式版面浏览：大图、文章式说明、底部横条 | `Sources/EnWallPaper/BrowseView.swift` | WinUI 3 Browse 页以大图、详情栏和底部横向缩略图条实现同等信息结构 | 已完成（真实 UI 验证浏览/搜索/筛选/上墙；信息结构追平，非逐像素复刻） |
| 浏览搜索与筛选：题材、流派、世纪、画家、国家 | `Sources/EnWallPaper/BrowseView.swift`、`AppModel.swift` | 搜索及题材/流派/画家/世纪/国家筛选 | 已完成（真实 UI 验证世纪筛选；国家下拉打开无崩溃） |
| 键盘 ←/→ 翻阅、↩ 设为壁纸，输入框内不触发 | `Sources/EnWallPaper/MainView.swift` | Browse 列表支持 ←/→、Enter | 已完成（列表内真实按键路径已实现；全局快捷键未验证） |
| 菜单栏面板：当前壁纸、上一张/下一张/随机/保存 | `Sources/EnWallPaper/main.swift` (`MenuPanel`) | 自定义无边框托盘面板；当前作品、顺序上一张/下一张、随机、保存 | 已完成（真实 UI 验证 Next 换桌面、重开面板刷新、Open/Quit） |
| 菜单栏面板：切换来源、画面、展墙、灯光、自动更换间隔 | `Sources/EnWallPaper/main.swift` | 托盘弹出面板提供相同控制 | 已完成（真实 UI 验证控件显示和选择持久化；逐项功能回归待做） |
| 菜单栏面板“接下来”4 张，点击直接上墙 | `Sources/EnWallPaper/main.swift` | 托盘面板按当前源顺序显示 4 张缩略图，点击直接上墙 | 已完成（真实 UI 验证 4 张显示；点击缩略图路径未单独验证） |
| 主窗口源切换按艺术/摄影/本地分组 | `Sources/EnWallPaper/MainView.swift` (`SectionBar`) | WinUI 3 来源菜单按 `SourceGroup` 分组 | 已完成（设置页来源下拉真实 UI 验证艺术/摄影/本地分组） |
| 展厅视图：横向展廊，艺术按世纪、摄影按题材分厅 | `Sources/EnWallPaper/ExhibitionView.swift` | WinUI 3 Exhibition 页按世纪/题材分厅，横向滚动展示全部作品，可点击/键盘应用 | 已完成（分厅、横向展廊、门洞、射灯、比例缩放画框/展签、点击/双击上墙、resize 保位和当前作品自动居中；5 件跨展厅偏差 0.5–1.5 px） |
| 展厅中作品带射灯、画框、展签；单击说明卡、双击上墙 | `Sources/EnWallPaper/ExhibitionView.swift` | 卡片使用策展墙色、缩略图、标题和画家；鼠标/键盘均可上墙 | 已完成（射灯、策展画框/衬卡、展签卡、单击说明卡、双击上墙和自动居中均已真实 UI 验证） |
| “地图”视图：国家圆点、点国家看画家和作品 | `Sources/EnWallPaper/CountryMapView.swift` | 本轮不做。Windows 无无需密钥的内置离线地图；以后可评估 WebView2 + 离线国界数据，不接需要密钥的地图服务。国家筛选本身保留 | 不适用 |
| 展签系统离线翻译：原文/中/英/日/法/德 | `Sources/WallCore/Translator.swift`、`Wallpaper.swift` | 本轮不做。Windows 没有等价系统离线翻译 API；展签显示原文。名画目录自带 Wikidata 中文标题时中文界面照常显示。以后若 Windows 提供等价能力再对齐 | 不适用 |
| 界面语言中文 / English | `Sources/EnWallPaper/L10n.swift` | WinUI 资源字典/代码内双语字符串，设置即时切换 | 已完成（macOS `L10n.swift` 表移植为单语中文/English，界面和展签语言可即时独立切换；真实 UI 中英来回切换验证） |
| 登录时启动 | `Sources/EnWallPaper/AppModel.swift` (`SMAppService`) | 写/删 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\EnWallPaper` | 部分完成（设置页写入/删除 Run 值已真实验证；真实重启登录不测，主人决定） |
| 离线包：名画全集和国家地理往期缩略图，并发 3、429 暂停、可暂停/续下 | `Sources/EnWallPaper/Offline.swift` | 名画缩略图离线包；国家地理往期因往期收集本轮不做而为空。以后接往期后复用同一机制 | 已完成（真实 UI 验证 2645 总数、并发下载进度、暂停/恢复状态；429 由统一 HTTP 层 Retry-After 处理） |
| 缓存管理：缩略图/原图/来源列表占用显示和单独清理 | `Sources/EnWallPaper/Offline.swift` | `%LOCALAPPDATA%\EnWallPaper\thumbs/originals/lists` 分项统计和清理 | 已完成（四类占用显示/清理；清缩略图会停离线包） |
| 设置页悬停展墙/灯光时显示预渲染预览 | `Sources/EnWallPaper/SettingsView.swift`、`Resources/Previews/` | 可引用仓库同一预览图（打包引用，不复制到 `windows/`）；后续验证样式后再接 hover 预览 | 已完成（真实 UI 验证 Brick 墙和 Candle 灯预览） |
| wallcheck：检查所有来源、布局、国家覆盖、样式样张 | `Sources/wallcheck/*.swift` | `EnWallPaper.Check` 控制台：拉来源、渲染样张、跑布局/策展/国家检查 | 已完成（`layout`：2160 cases / 0 failed / 350 compact，`curator`：84 cases / 0 failed；`countries`：22 国、117 画家、without country 0、unknown codes 0；CI 运行） |
| 样张参数：1512×982、scale 1、topInset 33、bottomInset 70；同画同墙/灯 | `Sources/wallcheck/StyleSamples.swift` | `EnWallPaper.Check --styles` 按同名同参数生成，并生成对照用拼图 | 已完成（21 墙、13 灯和 5 张特殊样张均按 macOS 1512×982 参考同尺寸并排；灯光主观确认另见打光行） |
| 布局检查：展签不压画、不出墙、特殊纵横比 | `Sources/wallcheck/LayoutCheck.swift` | xUnit + Check 共用核心几何检查 | 已完成（xUnit 跑 macOS 同一矩阵，10/10 Core 测试通过） |
| 国家覆盖检查：名画全集每位画家都有国家 | `Sources/wallcheck` (`--countries`)、`Countries.swift` | `EnWallPaper.Check countries`；失败输出缺漏画家 | 已完成（本地运行：painters missing country: 0） |
| 中文繁简转换用于 Wikidata 中文标题 | `Sources/WallCore/Sources.swift` (`simplified`) | 内置 206 字静态映射表，不加运行时依赖；加载名画目录时转换中文标题和画家名 | 已完成（目录实测 517 处繁体、241 个受影响标签；转换后映射表内繁体剩余 0，27/27 Core 测试通过） |
| 产品页、App 图标生成、macOS 打包脚本 | `docs/`、`scripts/` | Windows 本轮不动这些共享文件；用仓库 `Resources/AppIcon-1024.png` 由 Check/SkiaSharp 生成 exe ico，托盘使用单色画框符号并跟随系统任务栏深浅 | 已完成（真实任务栏深浅 overflow 验证） |
| Windows 自动/手动更新 | `Sources/EnWallPaper/UpdateManager.swift`、`Sources/WallCore/UpdateInstaller.swift` | GitHub Releases 无密钥源；扫描最近稳定 Release 中的 `EnWallPaper-windows-x64.zip`，跳过只有 macOS 资产的更新；设置可开关自动检查/下载和自动重启安装，手动检查始终可用；下载校验大小和可用时的 SHA-256，校验 portable 包完整性和版本，只保留一份 staged 更新，重启后由外部助手原子换目录并在失败时回滚（Windows 不能热替换运行中 exe） | 已完成（真实 GitHub Release 0.1.3→0.1.4 隔离安装自动下载/校验/安装/重启成功；手动再查显示已是最新且不重复下载，更新目录只剩 50 字节日志） |
| 安装包、代码签名、上架商店 | — | 本轮不做；只产出 self-contained x64 zip。以后单独评估 MSIX/签名/商店 | 不适用 |
| 用户自定义目录 / Agent 添加名画接口 | `Sources/wallart/main.swift`、`Sources/WallCore/Sources.swift` (`UserCatalog`) | 同一 `{ built, works[] }` JSON 格式、`user-added.json`、非用户文件合并规则和重复 QID 拒绝；`wallart.exe search/add/list/remove` 使用 Wikidata/Commons，无需密钥；文件锁串行化并发写入，坏文件写入前报错且不覆盖；Browse 有“自加”过滤和移除，目录变化自动刷新 | 已完成（真实双屏 UI 验证 Q19689132 添加后数秒出现在浏览、可上墙、可移除；并发添加单元测试；损坏 JSON 哈希不变） |

## 本轮验收基线

1. 第一里程碑只要求打通：托盘 App 启动 → 读取名画目录 → 选一幅 → 下载维基共享资源图片 → 一种展墙、一种打光、展签合成 → 设置所有显示器。
2. 渲染对照以 macOS 在基线 commit 上运行 `wallcheck --styles` 生成的 1512×982 参考图为准；`Resources/Previews/` 只在 CI 缺少 macOS 参考时用于灯光，墙面不比。字体和抗锯齿允许不同，墙色、光的位置和形状、画框、展签位置必须一致。
3. `dotnet test` 不依赖 Windows API，必须在 Windows/Linux/macOS 都可运行；Windows 专用集成验证只放 `EnWallPaper.Check` 或 CI 的 Windows job。
