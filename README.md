# EnWallPaper

把艺术画作与每日摄影挂上桌面，配上展墙、灯光和美术馆展签。支持 macOS 和 Windows。

[下载 macOS 0.2.2](https://github.com/a1024053774/EnWallPaper/releases/download/v0.2.2/EnWallPaper-0.2.2.zip) · [下载 Windows 0.2.2 x64 便携版](https://github.com/a1024053774/EnWallPaper/releases/download/windows-v0.2.2/EnWallPaper-windows-x64.zip) · [产品页与演示](https://a1024053774.github.io/EnWallPaper/) · [Windows 功能与限制](windows/README.md)

**0.2.2 · [扩展](https://a1024053774.github.io/EnWallPaper/extensions.html)**　打开应用的「扩展」→「下载并安装」→「浏览专辑」。点当前专辑名切换 16 个展厅。原版与重录版分开展示。试试《1989 (Taylor’s Version)》的海鸥与夜岸，或《Fortnight》的斜窗光。应用默认不下载扩展。也可[单独下载 ZIP](https://github.com/a1024053774/EnWallPaper/releases/download/v0.2.2/Taylor-Swift-Gallery.zip)，参照[手动安装说明](https://a1024053774.github.io/EnWallPaper/extensions.html#install)操作。

**[写真版预览](https://a1024053774.github.io/EnWallPaper/extensions.html)**　从《folklore》的雾林到《1989 (Taylor’s Version)》的海岸，用照片下方的箭头翻看内页。预览含 16 张封面、126 张内页和 17 面原创展墙，写真图录来自 [Taylor Swift Switzerland](https://taylorswiftswitzerland.ch/)。0.2.2 的下载仍为含演出照的原版图包。可运行 `python3 scripts/build-album-pack.py` 从当前源码生成写真版 ZIP。

**画廊装裱**　选择「画廊装裱 → 墙面效果」。按作品推荐时，十幅名画各有日夜展墙。试试莫奈《睡莲》的水面、罂粟花田的树线和梵高夜间咖啡座的街灯。选「晕染」也可以让其他照片的边缘延展到墙上。

「织锦花墙」取材于[加德纳博物馆拉斐尔厅](https://www.gardnermuseum.org/experience/rooms/raphael-room)，自动搭配暖色画灯。「拱廊石壁」借鉴[金贝尔美术馆](https://kimbellart.org/content/kahn-building-detail)的石灰华与反射天光。仍可手动选择原墙面、斜射天窗等组合。

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/readme/hero-dark.jpg">
  <img src="docs/assets/readme/hero-light.jpg" width="1600" alt="画廊装裱桌面：梵高《星夜》挂在展墙上，旁边有一张作品介绍">
</picture>


## 来源

| 分组 | 来源 | 说明 |
| --- | --- | --- |
| 艺术 | 名画全集 | 117 位画家的 2,738 幅代表作，目录随 App 打包（见下文） |
| 艺术 | 大都会、芝加哥、克利夫兰、荷兰国立博物馆 | 各馆开放 API，无需密钥 |
| 摄影 | Taylor Swift（可选扩展） | 在专辑菜单选择 16 张专辑之一，重录版独立陈列。选择「按作品推荐」查看对应布景。用「为本专辑补图」关联一个本地文件夹，解除关联会保留原文件。 |
| 摄影 | 国家地理 | 最新：每日一图页面 + 本年各月汇总文章（约 50 张，联网读取）；往期：在你的 Mac 上慢慢收集的历年每日一图（见下文）。按题材分类：野生动物、海洋、风光、星空与天象、人文、城市与建筑。国家地理没有公开 API，数据取自页面内嵌的 `window['__natgeo__']` JSON；网站改版时会失效 |
| 摄影 | Bing 每日 | 默认最近 8 天（Bing 官方接口）；选年份、月份可看过去任意一个月（美国区从 2010 年 1 月起，其余 11 个地区从 2024 年 4 月起），数据来自开源存档 [Bing-Wallpaper-Archive](https://github.com/npanuhin/Bing-Wallpaper-Archive)。12 个地区可切换 |
| 摄影 | 维基共享资源每日图片 | 最近 8 天 |
| 本地 | 文件夹 | 默认系统壁纸目录，可添加；每张图可编辑作者、名称、日期、出处和描述（存在本机，不改图片文件） |

非官方粉丝扩展，与艺人或唱片公司无关联。素材来源于网络，版权归各自权利人所有，请遵守原站许可。原版图包按需在线读取 [官方档案](https://tserasarchive.taylorswift.com/1989tv)、[Cover Art Archive](https://coverartarchive.org/) 和 [Wikimedia Commons](https://commons.wikimedia.org/wiki/File:Taylor_Swift_Eras_Tour_TTPD_Set_Fortnight.jpg)。照片与唱片封面不随应用或扩展包分发，出处和署名见各图详情。

所有来源都不需要账号或密钥。图片和文字的版权归各自的作者和机构，各来源的许可和使用方式见下文[「数据来源与版权」](#数据来源与版权)。

## 功能

- 主窗口（浏览 / 历史 / 扩展 / 设置）+ 菜单栏面板：当前壁纸（点图打开主窗口）、上一张 / 下一张 / 随机 / 保存，切换来源、画面（铺满或画廊装裱）、展墙和灯光、自动更换间隔，以及"接下来"4 张（点一下直接上墙）
- 键盘：浏览页按 ← → 翻阅（「展厅」里按墙上的顺序走），↩ 设为壁纸；在搜索框里打字时不触发
- 历史：按 今天 / 昨天 / 本周 / 各月 分组，组标题滚动时停在顶部；超过 8 条后出现搜索框（作品名、画家，中英文都行，博物馆来源的作品也能用"梵高"搜到）和来源筛选；单击在浏览页打开，双击设为壁纸，右键可从历史中删除。最多保留 2000 条
- 自动更换：每 15 分钟 / 1 / 3 / 6 小时 / 每天；每日来源在"每天"模式下换成当天新图
- 应用范围：接了多块屏幕时，设置和菜单栏面板里可选"全部屏幕"或其中一块。设为壁纸、自动更换和画面设置只作用于所选屏幕；每块屏幕挂的是哪幅画分别记住，改展墙或灯光时各画各的。选中的屏幕没接上时暂停自动更换，接回后继续
- 保存原图到 `~/Pictures/EnWallPaper`（可改）
- 壁纸上的作品介绍：位置可选（四角、底部居中、不显示），语言可选（原文、中、英、日、法、德，用系统离线翻译）
- 画面：铺满屏幕（会裁切），或"画廊装裱"（完整显示作品，挂在一面墙上，竖幅、方幅画作不再被裁掉）
  - 画作大小：设置和菜单栏面板里的滑块，60%～125%，松手后重画当前壁纸
  - 墙面深浅：跟随系统 / 浅色 / 深色。"跟随系统"时 Mac 切换深浅色，壁纸立刻换成另一套展墙重画；浅色、深色各自可固定一面墙，或交给"按作品"
  - 展墙 21 种，墙色参考真实美术馆（调研见 `research/agy/R-1/findings.md`，色值是估计值）
    - 浅色 10 种：暖灰浮框、白立方、和纸、清水混凝土、美术馆灰（荷兰国立博物馆）、亚麻金框（巴恩斯基金会）、灰绿（普拉多）、石灰华（金贝尔）、鸽灰、白橡木
    - 深色 11 种：古典沙龙、暗房、夜蓝、红砖 Loft、木格栅、灰蓝（大都会海牙蓝）、酒红（卢浮宫红厅）、墨绿（弗里克）、茄紫、国立炭灰（荣誉厅）、胡桃木护墙
  - "按作品"（默认）：名画全集中的《星夜》《神奈川冲浪里》《日出·印象》《戴珍珠耳环的少女》《盛开的杏花》《雾海上的旅人》《吻》《睡莲》《罂粟花田》和《夜晚露天咖啡座》各有浅色与深色的墙纹、画框和灯光搭配。其他作品按画家 → 流派 → 年代 → 来源给每件作品挑展墙和灯，例如梵高 → 夜蓝 + 射灯，伦勃朗 → 古典沙龙 + 画灯，北斋 → 和纸，蒙德里安 → 白立方。挑中的墙和当前深浅不符时换成对应的另一面（古典沙龙 ↔ 亚麻金框，暗房 ↔ 白立方，红砖 ↔ 清水混凝土……）。规则在 `Sources/WallCore/Curator.swift`、`Themes.swift`
  - 打光 14 种（调研见 `research/agy/R-2/findings.md`）：跟随展墙、关、柔光洗墙、射灯（宽幅作品自动用 2～3 盏）、画灯、天光、轮廓切光（按画框切光，墙面压暗）、拱顶天光、暗房低照、侧窗北光、发光顶棚、烛光（壁灯）、穹顶漫反、自然混光（天光 + 射灯）。灯具画在墙上，光同时落在墙、画框和画面上
  - 设置页里，鼠标停在某面墙或某种灯上，左侧就显示它的预览（`Resources/Previews/` 里预先渲染好的样张：同一幅画挂在每面墙上；《星夜》挂在同一面墙上、换不同的灯）
  - 作品介绍放在画框旁边，永不压画；空间不够时自动换到画框下方或改用精简版
  - 样张：`swift run wallcheck --styles evidence`，输出 `evidence/styles/_sheet.jpg`；布局与策展检查：`swift run wallcheck --layout`
- 搜索框：按作品名或画家搜，中英文都行（"梵高"、"van gogh"、"durer" 都能找到）；画家菜单显示常用中文名，按拼音排序
- 加载：各来源上次取到的列表存在 `~/Library/Caches/EnWallPaper/lists`，打开时先显示、再在后台刷新；缩略图存在 `…/thumbs`，重开 App 不再重新下载。缩略图写盘是完整的临时文件再改名，原图缓存限 1 GB / 150 张
- 离线包（设置 → 离线与缓存）：把名画全集和已收集的国家地理往期缩略图下载到本机（约 500 MB），之后浏览这两个来源不需要网络。每次 3 个请求、每张之间稍停，遇到 HTTP 429 按服务器给的时间暂停后继续；可随时暂停，退出 App 前没暂停的话下次打开会自动接着下。设为壁纸仍要联网取原图
- 清理缓存：缩略图（也就是离线包）、原图、来源列表各自显示占用并可单独清理，清掉的东西需要时会重新下载
- 更新：设置 → 更新 可手动"现在检查"；自动检查默认开、每天一次，只检查不改 App；自动下载并安装默认关，打开后新版本会校验版本号、Bundle ID 和签名，退出 App 后由辅助脚本备份、替换并重新打开。这不是运行时热修补（macOS 不能安全替换正在运行的程序）；wallart 用户目录内容本身已经是秒级热加载
- 系统壁纸缓存：每换一次壁纸，macOS 会在 `~/Library/Containers/com.apple.wallpaper.agent` 里为每块屏幕留一份未压缩的副本（4K 约 25 MB），不会自己删。App 会删掉已换下壁纸的副本，只留仍在显示的和最近几张；这个目录受系统保护，需要在 系统设置 → 隐私与安全性 → 完全磁盘访问权限 里允许 EnWallPaper（不允许也能正常换壁纸，只是副本会累积；授权后会补删）。本机构建是 ad-hoc 签名，重新构建后可能要重新授权
  - 不能靠重复使用文件名解决：实测两个文件名交替覆写，从第三次起桌面停在旧图。检查：`swift run wallcheck --desktop`（会在一块屏幕上连换 12 次再还原，终端需要屏幕录制和完全磁盘访问权限）
- 浏览页两种看法：「版面」是报纸式的单篇文章；「展厅」是一条可以横向走过的展廊：艺术按世纪分厅、摄影按题材分厅，每个展厅挂它多数作品推荐的展墙（同样跟随深浅色，用同一套 21 种墙），作品各自在一盏射灯下，旁边是展签。单击看说明卡，双击直接设为壁纸
- 按国家看：浏览页的「地图」和筛选栏里的「国家」菜单（名画全集等有画家信息的来源）。地图上每个国家一个圆点，大小按作品数；点国家看它的画家和作品，点画家回到浏览页并筛到这位画家。画家按艺术史通常归入的画派、用今天的国家划分；和第二个国家关系很深的（出生或主要在那里创作）两边都列，例如毕加索 → 西班牙、法国，夏加尔 → 白俄罗斯、法国。对照表在 `Sources/WallCore/Countries.swift`，`wallcheck --countries` 检查名画全集里每位画家都有国家
- 界面语言：中文 / English；跟随系统深浅色；登录时启动
- App 图标由 `swift scripts/make-icon.swift` 生成（夜蓝展墙、射灯、金框里的夜景），再用 `iconutil` 转成 `Resources/AppIcon.icns`

## 看看界面

| 浏览（版面） | 展厅 |
| --- | --- |
| <img src="docs/assets/readme/browse.jpg" width="760" alt="浏览页：伦勃朗《夜巡》、作品档案和底部作品带"> | <img src="docs/assets/readme/exhibition.jpg" width="760" alt="展厅：伦勃朗作品挂在展墙上横向走过"> |
| 地图 | 历史 |
| <img src="docs/assets/readme/map.jpg" width="760" alt="地图：按国家看名画全集"> | <img src="docs/assets/readme/history.jpg" width="760" alt="历史：按时间分组的伦勃朗作品上墙记录"> |
| 菜单栏面板 | 设置里的展墙预览 |
| <img src="docs/assets/readme/menu-panel.jpg" width="760" alt="菜单栏面板：当前伦勃朗作品、切换、展墙和接下来"> | <img src="docs/assets/readme/settings-preview.jpg" width="760" alt="设置：鼠标停在展墙上显示预览"> |

二十一面墙，白天和夜里各有气质：

<img src="docs/assets/readme/walls-collage.jpg" width="1600" alt="四面展墙拼贴：灰绿、亚麻金框、墨绿、夜蓝">

十四种光，落在墙、画框和画面上：

<img src="docs/assets/readme/lights-collage.jpg" width="1600" alt="四种打光拼贴：射灯、画灯、烛光、自然混光">

## 数据来源与版权

本项目的**代码**以 [MIT 许可](LICENSE)发布。MIT 只覆盖本仓库里的代码，**不覆盖**下面这些来源的图片、文字和数据：它们的版权和许可归各自的作者与机构，以原始页面为准。

**App 怎么使用这些内容**
- App 不打包、不转发任何第三方图片。图片只在你浏览或设为壁纸时，从下表的原始地址下载到你自己的 Mac，缓存在 `~/Library/Caches/EnWallPaper/`，仅供本机桌面显示。
- 唯一随 App 打包的数据是名画全集的目录（`Sources/WallCore/Resources/masterpieces.json`）：作品名、画家、年份等 Wikidata 元数据（CC0），加上维基共享资源的图片链接，不含图片本身。
- 每张壁纸的展签都写明作者、出处或版权行；浏览页的「打开来源」链接到该作品的原始页面（Wikidata、维基共享资源文件页或博物馆页面）。
- 展签翻译用 Apple 的系统翻译框架在本机完成，不把文字发往第三方。
- 每个请求都带 `User-Agent: EnWallPaper/0.1 (personal macOS wallpaper app)`，不伪装浏览器。收集国家地理往期每秒最多 1 页；下载离线包时遇到 HTTP 429，按服务器给的 `Retry-After` 暂停。

| 来源 | 用到什么 | 许可 / 条件 |
| --- | --- | --- |
| [Wikidata](https://www.wikidata.org/) | 名画全集的作品元数据（构建时经 [QLever](https://qlever.dev/) 镜像查询） | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| [维基共享资源](https://commons.wikimedia.org/) | 名画全集的图片；「每日图片」 | 每个文件各有许可（公有领域或 CC 等自由许可），以文件页为准；「每日图片」的展签写明作者和许可名 |
| [大都会艺术博物馆 Open Access](https://www.metmuseum.org/hubs/open-access) | 欧洲绘画精选 | 开放获取图片和数据为 CC0；接口只给公有领域作品返回图片 |
| [芝加哥艺术博物馆 API](https://api.artic.edu/docs/) | 精选画作 | 只请求 `is_public_domain` 的作品；数据和公有领域图片为 CC0 |
| [克利夫兰艺术博物馆 Open Access](https://openaccess-api.clevelandart.org/) | 精选画作 | 只请求 `cc0` 作品 |
| [荷兰国立博物馆数据服务](https://data.rijksmuseum.nl/) | 荷兰黄金时代等画作 | 元数据 CC0；馆藏公有领域作品的图片可自由使用，以馆方说明为准 |
| [Bing 每日图片](https://www.bing.com/) | 每日壁纸 | 图片版权归微软及展签上注明的摄影师 / 图片社，仅作个人桌面壁纸，不得再分发；往期由开源项目 [Bing-Wallpaper-Archive](https://github.com/npanuhin/Bing-Wallpaper-Archive) 提供索引 |
| [国家地理每日一图](https://www.nationalgeographic.com/photo-of-the-day) | 摄影与图说 | 版权归国家地理及展签上注明的摄影师。国家地理没有公开 API，App 读取它公开网页里的数据，往期在你的 Mac 上逐页收集（每秒最多 1 页），不随 App 分发。这不是官方接口，网站条款可能限制自动访问，请自行判断是否使用 |
| Apple 地图（MapKit） | 「地图」视图的底图 | 按 Apple 的 MapKit 条款在 App 内显示 |
| 你的本地文件夹 | 你自己的图片 | 你给图片写的作者、描述等只存在本机 `~/Library/Application Support/EnWallPaper/local-notes.json` |

- 名画全集里有一部分近现代画家（如毕加索、达利、马格利特）的作品，在部分国家和地区仍受版权保护。维基共享资源只收录它认为在美国及来源国可自由使用的文件，但各地法律不同，请按你所在地的规定使用。
- 博物馆、Bing、国家地理等名称和商标归各自所有者，本项目与它们没有关联，也未获得它们的认可。
- 产品页（`docs/`）上的桌面样张是 App 用公有领域画作渲染的：莫奈《日出·印象》（维基共享资源）、老卢卡斯·克拉纳赫《帕里斯的评判》（大都会艺术博物馆，CC0）、梵高《星夜》《盛开的杏花》、葛饰北斋《神奈川冲浪里》、维米尔《戴珍珠耳环的少女》、弗里德里希《雾海上的旅人》和克里姆特《吻》（维基共享资源）。首屏展示七幅名画的日夜展墙（App 仅内置自绘墙纹，不打包画作），第二屏短片以 macOS 界面截图和 App 渲染样张制作，配以原创音乐与操作动画。试挂另收录莫奈《睡莲》《罂粟花田》和梵高《夜晚露天咖啡座》（维基共享资源）。推荐搭配为 App 渲染，手动调整为网页模拟。
- 如果你是某件作品的权利人并认为它不应出现在这里，请[提交 issue](https://github.com/a1024053774/EnWallPaper/issues)，会尽快从目录中移除。

## 安装与更新

**macOS**　将 ZIP 解压后，把 EnWallPaper 拖进“应用程序”。App 没有经过 Apple 公证，第一次打开时在 Finder 里右键 → 打开，或者在"系统设置 → 隐私与安全性"里点"仍要打开"。需要 macOS 14 Sonoma 或更新；展签的系统离线翻译需要 macOS 15 或更新（各级系统的行为差异见 [兼容性说明](docs/compatibility.md)）。

macOS 0.1.0 没有内置更新器，请退出旧版后手动替换一次。自 0.2.0 起，应用默认每天检查更新，自动下载并安装需在「设置 → 更新」中开启。带本地图源的自编译版只检查更新，升级需自行重新构建，以保留图源。

**Windows**　支持 Windows 10 1809 及以上的 x64 系统。首次安装请解压到独立、可写的空目录，运行 `EnWallPaper.App.exe`。便携包未签名。更新会替换整个安装目录，请先移出个人文件。

Windows 0.1.4 可在「设置 → 更新」中检查更新。默认自动检查并下载，自动重启安装默认关闭。0.1.3 是测试版，请退出后将新版手动解压到新的空目录，避开旧版安装助手的问题。

## 构建

用 Command Line Tools 或 Xcode 构建（不需要完整 Xcode）。产物是通用二进制（arm64 + x86_64），最低运行系统 macOS 14。

```bash
scripts/build-app.sh                     # 生成 build/EnWallPaper.app
scripts/build-app.sh --install           # 同时复制到 /Applications
scripts/build-app.sh --public            # 发布用：不带本机私有来源，并打包成 build/EnWallPaper-<版本>.zip
```

发布 Release 时 tag 用 `v<版本>`（如 `v0.2.2`），上传脚本生成的 `EnWallPaper-<版本>.zip`；App 的更新检查同时依赖这套命名和 zip 里的通用二进制。

### 本机私有来源

只给自己用、不能公开的来源放在 `Sources/WallCore/Local/`（已加入 `.gitignore`，不会提交）。这个文件夹里有
`LocalSources.swift` 时，`Package.swift` 打开编译条件 `LOCAL_SOURCES`，`SourceID` 多出对应的来源；公开代码里只有
`#if LOCAL_SOURCES` 的接入点。设置环境变量 `ENWALLPAPER_PUBLIC=1`（`--public` 会自动设）就按公开版编译，
脚本还会检查产物里确实没有 `LocalSource`。

检查所有来源并渲染样张：

```bash
swift build --product wallcheck && .build/debug/wallcheck evidence/wallcheck
```

注意：只装了 Command Line Tools 时没有 SwiftUI 宏插件，`@State` 无法编译；
视图内部状态统一用 `Theme.swift` 里的 `Box` + `@StateObject`。

## 名画全集

117 位画家的 2,738 幅代表作（每位最多 28 幅，按维基百科语言版本数排序；维基百科语言版本 ≥ 15 的名作不受上限），元数据来自 Wikidata（CC0），图片来自维基共享资源。
线上查询 Wikidata 会超时，所以目录离线生成、随 App 打包；查询走 QLever 的 Wikidata 镜像（官方查询服务当时限流），
生成一次约 3 分钟。不逐张下载检查图片（几千次请求会触发维基共享资源的限流，HTTP 429），而是用维基共享资源接口每次查 50 张图的尺寸：
超过 10 亿像素的扫描件（如 Google Art Project 版《星夜》，44567×35291）任何尺寸的缩略图都取不到，就换用同一作品的其他图片。

```
python3 scripts/build-catalog.py   # 生成 Sources/WallCore/Resources/masterpieces.json
```

浏览时可按年代（世纪）、画家、流派、题材筛选；有中文名的作品直接用 Wikidata 的中文标题。

## 让 AI 帮你加名画

App 里带着一个命令行助手：

```
/Applications/EnWallPaper.app/Contents/Helpers/wallart
```

（从 `build/` 运行时，把 `/Applications` 换成 `build`。）它能查 Wikidata、把作品写进 `~/Library/Application Support/EnWallPaper/catalogs/user-added.json`；App 正在运行时，几秒后新作品就会出现在"名画全集"里，并带有"自加"标记，可筛选和删除。默认输出给人看，加 `--json` 输出给 Agent 读；失败时返回非零并说明原因。

```bash
wallart search 四使徒 --json   # 中文或英文搜候选
wallart add Q829270 --json     # 添加一个或多个 QID
wallart list --json            # 查看自加目录
wallart remove Q829270 --json  # 删除
```

可以直接把下面这段粘给支持命令行的 AI：

> 用 EnWallPaper 自带的 `/Applications/EnWallPaper.app/Contents/Helpers/wallart` 帮我往名画全集添加作品。先用 `wallart search <作品名> --json` 找候选，确认是画作后用 `wallart add <QID> --json` 添加；我说“去掉”时用 `wallart remove <QID> --json`。不要改其他文件。命令失败时把它的输出原样告诉我。

它只接受绘画、版画、素描等作品；重复添加会拒绝；主图是维基共享资源无法缩放的超大扫描件时，会改用该作品分类里最大的可缩放图片，找不到就明确报错。这里不提供 App 内聊天、LLM、MCP、App Intents 或 Shortcuts 接口——命令行就是给本机 AI Agent 用的边界。

除油画、版画、素描外，目录也收湿壁画、壁画、组画、三联画、祭坛画和水彩；因此补上了丢勒《四使徒》、博斯《干草车》、达·芬奇《最后的晚餐》《抱银鼠的女子》等旧目录漏掉的代表作。


## 国家地理往期

照片和图说的版权属于国家地理，所以 App 不打包往期列表，而是在你的 Mac 上收集：网站地图里有 4,000 多个历年每日一图页面，
每页内嵌这一张和前后约 30 天的照片（标题、说明、摄影师）。打开"国家地理"后，App 在后台每秒读一个页面（打乱顺序，覆盖各个年份），
每读一页就存一次，一轮 40 页，新照片随即出现在列表里；最多读 400 页、约 4,000 张，退出后下次接着读。
收集结果在 `~/Library/Application Support/EnWallPaper/natgeo-archive.json`（不在缓存目录，清理缓存不会丢）。代码在 `Sources/WallCore/NatGeoArchive.swift`。

```
.build/release/wallcheck --natgeo-archive 6   # 读 6 页并检查：续读、去重、字段完整、来源列表里能看到
```

题材在 App 里按关键词归类（`PhotoKind`），改规则不用重新抓取。
