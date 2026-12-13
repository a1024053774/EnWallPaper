import Foundation
import WallCore

enum UILanguage: String, CaseIterable, Identifiable {
    case zh, en
    var id: String { rawValue }
}

/// Interface strings. Two languages, kept in one table so a missing key is obvious.
enum L {
    static var lang: UILanguage = .zh

    private static let table: [String: (String, String)] = [
        "browse": ("浏览", "Browse"), "history": ("历史", "History"), "settings": ("设置", "Settings"),
        "art": ("艺术", "Art"), "photo": ("摄影", "Photography"), "local": ("本地", "Local"),
        "setWallpaper": ("设为壁纸", "Set as Wallpaper"), "applying": ("正在设为壁纸…", "Setting Wallpaper…"), "save": ("保存", "Save"), "openSource": ("打开来源", "Open Source"),
        "refresh": ("刷新", "Refresh"), "region": ("地区", "Region"), "all": ("全部", "All"),
        "genre": ("题材", "Subject"), "movement": ("流派", "Movement"), "loading": ("正在加载", "Loading"),
        "saved": ("已保存到", "Saved to"), "applied": ("已设为壁纸", "Wallpaper set"),
        "emptyHistory": ("还没有换过壁纸。", "No wallpapers yet."),
        "schedule": ("自动更换", "Change Automatically"), "fit": ("画面", "Placement"),
        "fill": ("铺满屏幕", "Fill Screen"), "matte": ("画廊装裱", "Gallery Matte"),
        "fillNote": ("裁切边缘填满屏幕", "Crops the edges to fill the screen"),
        "matteNote": ("完整显示作品，挂在一面墙上", "Shows the whole work, hung on a wall"),
        "label": ("作品介绍", "Wall Label"), "labelPosition": ("介绍位置", "Label Position"),
        "labelLanguage": ("介绍语言", "Label Language"), "uiLanguage": ("界面语言", "Interface Language"),
        "saveFolder": ("保存位置", "Save To"), "choose": ("选择…", "Choose…"),
        "localFolders": ("本地文件夹", "Local Folders"), "add": ("添加…", "Add…"),
        "launchAtLogin": ("登录时启动", "Open at Login"), "openWindow": ("打开 EnWallPaper", "Open EnWallPaper"),
        "updates": ("更新", "Updates"), "updateCheck": ("检查更新", "Check for Updates"),
        "updateAutoCheck": ("自动检查更新", "Check Automatically"), "updateAutoInstall": ("自动下载并安装", "Download and Install Automatically"),
        "updateAutoCheckNote": ("每天检查一次；只检查，不会自动改动 App", "Once a day; checking never changes the app by itself"),
        "updateLocalNote": ("本机版保留额外图源。发现新版本后，请在本机重新构建，公开包会移除这些图源。", "This build has additional sources. Rebuild locally to update. The public package would remove those sources."),
        "updateAutoInstallNote": ("新版本下载校验后会退出并替换当前 App。默认关闭；关闭时仍需手动确认", "Validated downloads replace the app after it quits. Off by default; otherwise updates need manual confirmation"),
        "updateNow": ("现在检查", "Check Now"), "updateInstall": ("下载并安装", "Download and Install"), "updateOpen": ("打开下载页", "Open Download Page"),
        "updateChecking": ("正在检查更新…", "Checking for updates…"), "updateUpToDate": ("已是最新版本", "EnWallPaper is up to date"),
        "updateNoRelease": ("项目还没有发布 Release；发布后这里才能检查到", "No GitHub release exists yet"),
        "updateAvailable": ("发现新版本 %@", "Version %@ is available"), "updateDownloading": ("正在下载更新…", "Downloading update…"),
        "updateInstalling": ("正在安装更新，App 将退出并重新打开…", "Installing; the app will quit and reopen…"),
        "updateFailed": ("更新失败：%@", "Update failed: %@"), "updateCurrent": ("当前版本 %@", "Current version %@"),
        "updateLastCheck": ("上次检查 %@", "Last checked %@"), "updateNever": ("从未检查", "Never checked"),
        "quit": ("退出", "Quit"), "next": ("下一张", "Next"), "previous": ("上一张", "Previous"),
        "now": ("现在", "Now"), "nextChange": ("下次更换", "Next change"),
        "needsDownload": ("需要下载翻译语言包", "This language needs a download"),
        "download": ("下载", "Download"), "translationUnavailable": ("这种语言无法翻译，显示原文", "Can’t translate; showing original"),
        "applyTo": ("应用到", "Apply To"), "allDisplays": ("全部屏幕", "All Screens"), "notConnected": ("未连接", "not connected"),
        "applyToNote": ("设为壁纸、自动更换和下面的画面设置只作用于所选屏幕", "New wallpapers, automatic changes and the settings below act on this choice only"),
        "display": ("显示", "Display"), "general": ("通用", "General"), "sources": ("来源", "Sources"),
        "off": ("关闭", "Off"), "every15m": ("每 15 分钟", "Every 15 minutes"), "every1h": ("每小时", "Every hour"),
        "every3h": ("每 3 小时", "Every 3 hours"), "every6h": ("每 6 小时", "Every 6 hours"), "daily": ("每天", "Daily"),
        "dailyNote": ("每日来源会换成当天的新图", "Daily sources switch to the new picture of the day"),
        "translateNote": ("用系统自带的离线翻译", "Uses on-device system translation"),
        "translateNote14": ("系统离线翻译需要 macOS 15 或更新；名画全集自带的中文标题仍会显示", "On-device translation needs macOS 15 or later; the catalogue’s own Chinese titles still show"),
        "positionOff": ("不显示", "Hidden"), "topLeft": ("左上", "Top Left"), "topRight": ("右上", "Top Right"),
        "bottomLeft": ("左下", "Bottom Left"), "bottomRight": ("右下", "Bottom Right"), "bottomCenter": ("底部居中", "Bottom Center"),
        "original": ("原文", "Original"), "current": ("当前壁纸", "Current"), "works": ("件作品", "works"), "pictures": ("张", "pictures"),
        "retry": ("重试", "Retry"),
        "extensions": ("扩展", "Extensions"),
        "albumEdition": ("专辑影廊 · 16 张专辑，17 面原创展墙", "Album gallery · 16 albums, 17 original walls"),
        "packClass": ("壁纸包插件", "Wallpaper packs"),
        "toolClass": ("功能插件", "Feature plugins"),
        "customSection": ("自定义栏目", "Custom section"),
        "studio": ("栏目编辑室", "Section studio"),
        "studioIntro": ("把一组照片编成自己的栏目。为白天和夜晚各选一面展墙，用照片做墙纸，再为光斑画一条明暗曲线。", "Publish a collection in your own section. Choose day and night walls, hang a photo as a mural and shape the light with a custom curve."),
        "studioGuide": ("复制指令，连同照片交给可操作本机文件的 AI。保存后完全退出并重开画报。选画廊装裱、按作品推荐与自动打光查看效果。", "Give the prompt and photos to an AI with local file access. Quit and reopen the app. Use gallery framing, recommended walls and automatic lighting."),
        "promptTitle": ("AI 布展提示词", "AI prompt examples"),
        "snowTitle": ("北海道来信 · 雪山与月光", "Hokkaido Letters · Moonlight"),
        "coastTitle": ("海岸来信 · 晕染与暖光", "Coast Letters · Warm halo"),
        "editTitle": ("调整已有栏目的灯光", "Relight an existing section"),
        "snowPrompt": ("帮我创建一个叫「北海道来信」的摄影栏目，把我选中的照片做成壁纸套装。白天用和纸墙和自然天窗光，夜晚用雪山照片做墙纸，右上角加一束月白色冷光。保留其他栏目和原图。", "Create a photography section called Hokkaido Letters with my selected photos. Use washi and natural skylight by day. At night use the snowy mountain photo as wallpaper with a cool moon-white beam from the upper right. Preserve the originals and all other sections."),
        "editPrompt": ("只改「北海道来信」的夜景。把月白色光束向左移一点，峰值亮度减半。保留白天、照片顺序和其他栏目，先备份再修改。", "Edit only the night scene in Hokkaido Letters. Shift the moonlight slightly left and halve its peak brightness. Back up first. Keep the day scene, photo order and other sections intact."),
        "promptTail": ("请按下方 Skill 操作，先备份，说明如何查看和撤销。栏目目录见最后一行。", "Follow the Skill below. Back up first and explain how to view and undo. The last line is the section directory."),
        "studioPrompt": ("请先阅读下面的 EnWallPaper Skill，用我指定的照片创建摄影栏目「海岸来信」。白天用和纸、晕染和天窗，夜晚用夜蓝墙、第一张照片作墙纸，叠加聚光灯和左上方暖色光环。仅复制图片，修改前备份，保留其他栏目。告诉我怎样查看与撤销。", "Read the EnWallPaper Skill below. Create a photography section called Coast Letters from my chosen photos. Use washi, bleed and a skylight by day. At night use midnight, the first photo as wallpaper, a spot and a warm upper-left halo. Copy photos, back up before editing, preserve other sections and explain how to view and undo."),
        "copyStudio": ("复制 AI 指令", "Copy AI prompt"),
        "copiedStudio": ("指令已复制", "Prompt copied"),
        "openStudio": ("打开栏目文件夹", "Open sections folder"),
        "studioDocs": ("查看 Skill 与示例", "Read Skill and example"),
        "studioError": ("请检查目录权限、section.json 及图片文件", "Check folder permissions, section.json and images"),
        "studioSkipped": ("未载入", "Skipped"),
        "packIntro": ("从《1989》重录版的海鸥和沙丘，到《folklore》的雾林。选一张专辑，翻看封面与同系列写真，也可以为每张专辑单独补图。", "From the gulls of 1989 (Taylor’s Version) to the misty woods of folklore. Choose an album to see the cover and photo series, or add your own folder."),
        "packNotice": ("素材来源于网络，版权归原权利人所有。非官方粉丝作品，与艺人及唱片公司无关联。扩展只含原创展墙和图录，浏览时按需联网加载照片。请遵守各来源的使用条款。", "Unofficial fan project, unaffiliated with the artist or labels. Online images belong to their respective owners. This pack contains original walls and a catalogue. Photos load on demand. Please respect source terms."),
        "packInstall": ("下载并安装", "Download and install"),
        "packBrowse": ("已安装 · 浏览专辑", "Installed · Browse albums"),
        "packSources": ("素材来源与说明 ↗", "Sources and notes ↗"),
        "packError": ("安装失败，请检查网络与扩展目录后重试。", "Installation failed. Check the network and extension directory, then retry."),
        "swiftGallery": ("Taylor Swift", "Taylor Swift"),
        "swiftNote": ("按专辑浏览封面与照片", "Browse covers and photos by album"),
        "albumCover": ("唱片封面", "Album cover"),
        "albumPhoto": ("相关照片", "Related photograph"),
        "albumLocal": ("本地补图", "Local photograph"),
        "album": ("专辑", "Album"),
        "addAlbumPhotos": ("为本专辑补图…", "Add a photo folder…"),
        "removeAlbumPhotos": ("移除补图文件夹", "Unlink photo folder"),
        "finish": ("墙面效果", "Wall finish"),
        "finish.recommended": ("按作品推荐", "Recommended"),
        "finish.bleed": ("晕染", "Paint beyond the frame"),
        "finish.damask": ("织锦花墙", "Silk damask"),
        "finish.travertine": ("拱廊石壁", "Travertine arcade"),
        "finish.original": ("原墙面", "Original wall"),
        "finishNote.recommended": ("精选作品延续画中景物，其他作品和固定展墙保留原墙面", "Selected works extend into the room. Other works and pinned walls keep their original finish."),
        "finishNote.bleed": ("让景物延伸到画框外。没有专属场景时，从原画边缘取景", "Continue the scene beyond the frame, sampling the edges of works without a custom scene."),
        "finishNote.damask": ("加德纳博物馆拉斐尔厅的织锦灵感，配暖色画灯", "Inspired by the Gardner’s Raphael Room, with a warm picture light."),
        "finishNote.travertine": ("金贝尔美术馆的石灰华与拱顶反射天光", "Travertine and reflected vault light inspired by the Kimbell."),
        "finishNote.original": ("保留展墙原有材质与装裱", "Keep the original wall material and frame."),
        "galleryStyle": ("展墙", "Gallery Wall"), "lighting": ("打光", "Lighting"),
        "map": ("地图", "Map"), "country": ("国家", "Country"), "map.pick": ("点地图上的圆点或下面的国家，看这个国家的画家和作品", "Pick a country on the map or in the list"),
        "map.all": ("全部国家", "All countries"), "map.painters": ("位画家", "painters"), "map.seeAll": ("看这个国家的全部作品", "See all its works"),
        "artScale": ("画作大小", "Artwork Size"), "artScaleNote": ("画框在墙上占多大；100% 是每种展墙自己的挂法", "How large the frame hangs; 100% is each wall’s own hang"),
        "small": ("小", "Small"), "large": ("大", "Large"), "reset": ("还原", "Reset"),
        "tone": ("墙面深浅", "Wall Tone"), "tone.system": ("跟随系统", "Match Mac"), "tone.light": ("浅色", "Light"), "tone.dark": ("深色", "Dark"),
        "toneNote.system": ("跟着电脑的浅色 / 深色模式切换，现在是%@", "Switches with the Mac’s appearance; now %@"),
        "toneNote.fixed": ("不随电脑切换", "Stays the same whatever the Mac’s appearance"),
        "wall.light": ("浅色展墙", "Light Walls"), "wall.dark": ("深色展墙", "Dark Walls"), "wallNote.inactive": ("另一种模式下使用", "Used in the other mode"),
        "style.gallery": ("美术馆灰", "Gallery Grey"), "style.linen": ("亚麻金框", "Linen & Gilt"), "style.sage": ("灰绿", "Sage"),
        "style.stone": ("石灰华", "Travertine"), "style.slate": ("灰蓝", "Slate"), "style.oxblood": ("酒红", "Oxblood"), "style.forest": ("墨绿", "Forest"),
        "styleNote.gallery": ("参考荷兰国立博物馆新馆的浅暖灰墙，黑色细框白卡纸", "Warm light grey after the Rijksmuseum, thin black frame, white mat"),
        "styleNote.linen": ("参考巴恩斯基金会的亚麻布墙，金色雕花框：浅色展厅里的古典名画", "Linen walls after the Barnes, gilded frame: old masters in a light room"),
        "styleNote.sage": ("参考普拉多的浅灰绿墙，细金框，适合荷兰小画和 19 世纪作品", "Pale grey-green after the Prado, slim gilt frame"),
        "styleNote.stone": ("参考金贝尔美术馆的石灰华墙，胡桃木框，拱顶天光", "Travertine after the Kimbell, walnut frame, vault light"),
        "styleNote.slate": ("参考大都会欧洲绘画厅的海牙蓝，金框射灯", "Hague-blue walls after the Met's European galleries, gilt frame"),
        "styleNote.oxblood": ("参考卢浮宫、普拉多的织物深红墙，金框", "Damask crimson after the Louvre and the Prado, gilt frame"),
        "styleNote.forest": ("参考弗里克收藏馆的墨绿墙，金框画灯", "Deep green after the Frick, gilt frame, picture lamp"),
        "style.dove": ("鸽灰", "Dove"), "style.oak": ("白橡木", "Pale Oak"), "style.brinjal": ("茄紫", "Brinjal"),
        "style.rijks": ("国立炭灰", "Rijks Charcoal"), "style.walnut": ("胡桃木护墙", "Walnut Panelling"),
        "styleNote.dove": ("带紫调的暖鸽灰墙，细金框，柔光洗墙", "Warm mauve-grey wall, slim gilt frame, soft wash"),
        "styleNote.oak": ("浅橡木板墙，黑框白卡纸，像北欧美术馆", "Pale oak boards, black frame, white mat, Nordic gallery"),
        "styleNote.brinjal": ("深茄紫墙，暖色低照，四周压暗", "Deep aubergine wall, low warm light, dark room"),
        "styleNote.rijks": ("参考荣誉厅的深炭灰墙，天光加射灯混合照明", "Deep charcoal after the Gallery of Honour, daylight plus spots"),
        "styleNote.walnut": ("胡桃木护墙板，金框，壁灯烛光，像老宅藏画室", "Walnut panelling, gilt frame, candle sconce, a house collection"),
        "light.framing": ("轮廓切光", "Framing Projector"), "light.vault": ("拱顶天光", "Vault Daylight"),
        "light.darkSpot": ("暗房低照", "Low Spot"), "light.sideWindow": ("侧窗北光", "North Window"),
        "light.luminous": ("发光顶棚", "Luminous Ceiling"), "light.candle": ("烛光", "Candlelight"),
        "light.cove": ("穹顶漫反", "Cove Light"), "light.hybrid": ("自然混光", "Daylight + Spots"),
        "lightNote.framing": ("投影灯按画框切出光形，墙面压暗约三档，画像自己发光", "A framing projector cuts light to the frame; the wall drops about three stops"),
        "lightNote.vault": ("拱顶缝隙洒下的柔和天光，上亮下暗", "Soft daylight down from a vault slot, bright above"),
        "lightNote.darkSpot": ("暖色窄光，四周几乎全暗，适合小幅珍品", "A narrow warm beam in a near-dark room"),
        "lightNote.sideWindow": ("左侧北窗的冷白光，向右渐暗", "Cool north light from a window on the left"),
        "lightNote.luminous": ("整片发光顶棚，几乎没有阴影", "A whole glowing ceiling, almost no shadow"),
        "lightNote.candle": ("左下壁灯的暖烛光，房间昏暗", "Warm light from a sconce at the lower left, dim room"),
        "lightNote.cove": ("从顶部灯槽反射下来的暖光", "Warm light bounced down from a ceiling cove"),
        "lightNote.hybrid": ("天光打底，再加一盏射灯突出画面", "Daylight base with a spot to lift the work"),
        "style.floater": ("暖灰浮框", "Floater"), "style.whiteCube": ("白立方", "White Cube"),
        "style.salon": ("古典沙龙", "Salon"), "style.darkroom": ("暗房", "Darkroom"), "style.concrete": ("清水混凝土", "Concrete"),
        "styleNote.floater": ("石灰墙，胡桃木浮框，画面悬在框里", "Limewash wall, walnut floater frame"),
        "styleNote.whiteCube": ("暖白墙，细橡木框，下宽上窄的卡纸", "Warm white wall, thin oak frame, bottom-weighted mat"),
        "styleNote.salon": ("按画作主色挑深色墙，金色雕花框", "Deep wall chosen against the painting, gilded frame"),
        "styleNote.darkroom": ("炭黑墙，黑金属框，宽白卡纸", "Charcoal wall, black metal frame, wide white mat"),
        "styleNote.concrete": ("模板清水墙，无框面板", "Board-formed concrete, frameless panel"),
        "light.auto": ("跟随展墙", "Match Wall"), "light.off": ("关", "Off"), "light.wash": ("柔光洗墙", "Wall Wash"),
        "light.spot": ("射灯", "Spotlight"), "light.pictureLight": ("画灯", "Picture Lamp"),
        "lightNote.pictureLight": ("画框上方的黄铜画灯，光从上往下洒在画面上", "A brass lamp over the frame pours light down the work"),
        "style.curated": ("按作品", "Curated"), "styleNote.curated": ("每件作品挂到最适合它的展墙上，比如梵高配夜蓝墙", "Each work gets the wall that suits it, e.g. Van Gogh on midnight blue"),
        "style.washi": ("和纸", "Washi"), "style.brick": ("红砖 Loft", "Brick Loft"), "style.slats": ("木格栅", "Oak Slats"), "style.midnight": ("夜蓝", "Midnight"),
        "styleNote.washi": ("和纸墙，桧木细框，适合浮世绘和水墨", "Washi paper wall, hinoki frame; for prints and ink"),
        "styleNote.brick": ("刷白缝的红砖墙，黑框白卡纸", "Loft brick, black frame, white mat"),
        "styleNote.slats": ("橡木格栅墙，黑框象牙卡纸", "Oak slat wall, black frame, ivory mat"),
        "styleNote.midnight": ("深夜蓝墙，黄铜内衬浮框", "Midnight-blue wall, brass-lined floater"),
        "recommended": ("推荐展墙", "Suggested wall"),
        "paperName": ("墙上画报", "The Wall Gazette"), "paperMotto": ("每日一幅，挂在你的桌面上", "One picture a day, hung on your desktop"),
        "vol": ("第一卷", "Vol. I"), "no": ("第 %d 期", "No. %d"), "onTheWall": ("今日上墙", "On the wall"),
        "index": ("索引", "Index"), "era": ("年代", "Century"), "artist": ("画家", "Painter"), "clear": ("清除", "Clear"),
        "curatorNote": ("策展建议", "Curator’s note"), "basedOn": ("依据", "Based on"), "useCurated": ("按作品推荐挂画", "Hang works as suggested"),
        "moreWorks": ("更多作品", "More works"), "factFile": ("作品档案", "Fact file"), "collection": ("收藏", "Collection"),
        "origin": ("来源", "Origin"), "userAdded": ("用户添加", "Added by you"),
        "removeUserWork": ("从全集移除", "Remove from catalogue"),
        "year": ("年份", "Year"), "fig": ("图", "Fig."), "noText": ("暂无介绍文字。", "No wall text for this work."),
        "before1400": ("1400 年以前", "Before 1400"), "basis.photo": ("摄影作品", "photograph"), "basis.default": ("默认", "default"), "light.skylight": ("天光", "Skylight"),
        "lightNote.auto": ("每种展墙用自己的默认灯光", "Each wall uses its own default light"),
        "lightNote.off": ("均匀照明，没有光斑", "Even light, no falloff"),
        "lightNote.wash": ("顶部导轨灯均匀洗亮整面墙", "Track lights wash the whole wall evenly"),
        "lightNote.spot": ("暖色射灯照亮画作，四周渐暗", "A warm spot on the work, the room falls off"),
        "lightNote.skylight": ("斜上方的冷色自然光", "Cool daylight from above at an angle"),
    ]

    static func t(_ key: String) -> String {
        guard let e = table[key] else { return key }
        return lang == .zh ? e.0 : e.1
    }

    static func source(_ s: SourceID) -> String {
        let names: [SourceID: (String, String)] = [
            .masterpieces: ("名画全集", "Masterpieces"),
            .met: ("大都会艺术博物馆", "The Met"), .chicago: ("芝加哥艺术博物馆", "Art Institute of Chicago"),
            .cleveland: ("克利夫兰艺术博物馆", "Cleveland Museum of Art"), .rijks: ("荷兰国立博物馆", "Rijksmuseum"),
            .natgeo: ("国家地理", "National Geographic"), .bing: ("Bing 每日", "Bing Daily"), .wikimedia: ("维基共享资源每日图片", "Wikimedia Picture of the Day"),
            .local: ("本地文件夹", "Folders"),
        ]
        #if LOCAL_SOURCES
        if let e = LocalSource.name(s) { return lang == .zh ? e.0 : e.1 }
        #endif
        let e = names[s]!
        return lang == .zh ? e.0 : e.1
    }

    static func sourceNote(_ s: SourceID) -> String {
        let notes: [SourceID: (String, String)] = [
            .masterpieces: ("百余位画家的代表作，可按年代、画家浏览或搜索", "Best-known works of over a hundred painters, by century, painter or search"),
            .met: ("欧洲绘画馆藏精选", "European Paintings highlights"),
            .chicago: ("公有领域馆藏名画", "Public-domain highlights"),
            .cleveland: ("CC0 开放馆藏名画", "CC0 open-access highlights"),
            .rijks: ("荷兰黄金时代大师", "Dutch masters"),
            .natgeo: ("每日一图与月度精选，按题材分类", "Photo of the Day and monthly picks, by subject"),
            .bing: ("最近 8 天，可选地区", "Last 8 days, by region"),
            .wikimedia: ("最近 8 天", "Last 8 days"),
            .local: ("你的图片文件夹", "Your picture folders"),
        ]
        #if LOCAL_SOURCES
        if let e = LocalSource.note(s) { return lang == .zh ? e.0 : e.1 }
        #endif
        let e = notes[s]!
        return lang == .zh ? e.0 : e.1
    }

    static func era(_ bucket: Int) -> String {
        if bucket < 1400 { return t("before1400") }
        let c = bucket / 100 + 1
        return lang == .zh ? "\(c) 世纪" : "\(c)th c."
    }

    static func style(_ s: GalleryStyle) -> String { t("style.\(s.rawValue)") }
    static func light(_ l: Lighting) -> String { t("light.\(l.rawValue)") }

    static func genre(_ g: String) -> String {
        let names: [String: (String, String)] = [
            "landscape": ("风景", "Landscape"), "cityscape": ("城市", "Cityscape"), "seascape": ("海景", "Seascape"),
            "genre": ("风俗", "Everyday Life"), "portrait": ("肖像", "Portrait"), "stillLife": ("静物", "Still Life"),
            "interior": ("室内", "Interior"), "animal": ("动物", "Animals"), "story": ("宗教与神话", "Myth & Faith"),
            "other": ("其他", "Other"),
            "wildlife": ("野生动物", "Wildlife"), "ocean": ("海洋", "Ocean"), "sky": ("星空与天象", "Sky"),
            "culture": ("人文", "People & Culture"), "places": ("城市与建筑", "Places"),
        ]
        guard let e = names[g] else { return g }
        return lang == .zh ? e.0 : e.1
    }

    static func language(_ c: CaptionLanguage) -> String {
        switch c {
        case .original: return t("original")
        case .zhHans: return "简体中文"
        case .en: return "English"
        case .ja: return "日本語"
        case .fr: return "Français"
        case .de: return "Deutsch"
        }
    }

    static func position(_ p: CaptionPosition) -> String {
        t(p == .off ? "positionOff" : p.rawValue)
    }

    static func market(_ m: BingMarket) -> String { lang == .zh ? m.zh : m.en }
}
