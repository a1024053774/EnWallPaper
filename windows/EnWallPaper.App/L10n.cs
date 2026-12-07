using EnWallPaper.Core;

namespace EnWallPaper.App;

public static class L10n
{
    public static bool Chinese = true;
    private static readonly Dictionary<string, (string Zh, string En)> Table = new()
    {
        ["browse"] = ("浏览", "Browse"),
        ["art"] = ("艺术", "Art"),
        ["setWallpaper"] = ("设为壁纸", "Set as Wallpaper"),
        ["refresh"] = ("刷新", "Refresh"),
        ["genre"] = ("题材", "Subject"),
        ["saved"] = ("已保存到", "Saved to"),
        ["emptyHistory"] = ("还没有换过壁纸。", "No wallpapers yet."),
        ["schedule"] = ("自动更换", "Change Automatically"),
        ["fill"] = ("铺满屏幕", "Fill Screen"),
        ["fillNote"] = ("裁切边缘填满屏幕", "Crops the edges to fill the screen"),
        ["matteNote"] = ("完整显示作品，挂在一面墙上", "Shows the whole work, hung on a wall"),
        ["label"] = ("作品介绍", "Wall Label"),
        ["labelLanguage"] = ("介绍语言", "Label Language"),
        ["saveFolder"] = ("保存位置", "Save To"),
        ["localFolders"] = ("本地文件夹", "Local Folders"),
        ["launchAtLogin"] = ("登录时启动", "Open at Login"),
        ["quit"] = ("退出", "Quit"),
        ["now"] = ("现在", "Now"),
        ["needsDownload"] = ("需要下载翻译语言包", "This language needs a download"),
        ["download"] = ("下载", "Download"),
        ["display"] = ("显示", "Display"),
        ["off"] = ("关闭", "Off"),
        ["every3h"] = ("每 3 小时", "Every 3 hours"),
        ["dailyNote"] = ("每日来源会换成当天的新图", "Daily sources switch to the new picture of the day"),
        ["translateNote"] = ("用系统自带的离线翻译", "Uses on-device system translation"),
        ["positionOff"] = ("不显示", "Hidden"),
        ["bottomLeft"] = ("左下", "Bottom Left"),
        ["original"] = ("原文", "Original"),
        ["retry"] = ("重试", "Retry"),
        ["galleryStyle"] = ("展墙", "Gallery Wall"),
        ["map"] = ("地图", "Map"),
        ["map.all"] = ("全部国家", "All countries"),
        ["artScale"] = ("画作大小", "Artwork Size"),
        ["small"] = ("小", "Small"),
        ["tone"] = ("墙面深浅", "Wall Tone"),
        ["toneNote.system"] = ("跟着电脑的浅色 / 深色模式切换，现在是%@", "Switches with the Mac’s appearance; now %@"),
        ["toneNote.fixed"] = ("不随电脑切换", "Stays the same whatever the Mac’s appearance"),
        ["wall.light"] = ("浅色展墙", "Light Walls"),
        ["style.gallery"] = ("美术馆灰", "Gallery Grey"),
        ["style.stone"] = ("石灰华", "Travertine"),
        ["styleNote.gallery"] = ("参考荷兰国立博物馆新馆的浅暖灰墙，黑色细框白卡纸", "Warm light grey after the Rijksmuseum, thin black frame, white mat"),
        ["styleNote.linen"] = ("参考巴恩斯基金会的亚麻布墙，金色雕花框：浅色展厅里的古典名画", "Linen walls after the Barnes, gilded frame: old masters in a light room"),
        ["styleNote.sage"] = ("参考普拉多的浅灰绿墙，细金框，适合荷兰小画和 19 世纪作品", "Pale grey-green after the Prado, slim gilt frame"),
        ["styleNote.stone"] = ("参考金贝尔美术馆的石灰华墙，胡桃木框，拱顶天光", "Travertine after the Kimbell, walnut frame, vault light"),
        ["styleNote.slate"] = ("参考大都会欧洲绘画厅的海牙蓝，金框射灯", "Hague-blue walls after the Met's European galleries, gilt frame"),
        ["styleNote.oxblood"] = ("参考卢浮宫、普拉多的织物深红墙，金框", "Damask crimson after the Louvre and the Prado, gilt frame"),
        ["styleNote.forest"] = ("参考弗里克收藏馆的墨绿墙，金框画灯", "Deep green after the Frick, gilt frame, picture lamp"),
        ["style.dove"] = ("鸽灰", "Dove"),
        ["style.rijks"] = ("国立炭灰", "Rijks Charcoal"),
        ["styleNote.dove"] = ("带紫调的暖鸽灰墙，细金框，柔光洗墙", "Warm mauve-grey wall, slim gilt frame, soft wash"),
        ["styleNote.oak"] = ("浅橡木板墙，黑框白卡纸，像北欧美术馆", "Pale oak boards, black frame, white mat, Nordic gallery"),
        ["styleNote.brinjal"] = ("深茄紫墙，暖色低照，四周压暗", "Deep aubergine wall, low warm light, dark room"),
        ["styleNote.rijks"] = ("参考荣誉厅的深炭灰墙，天光加射灯混合照明", "Deep charcoal after the Gallery of Honour, daylight plus spots"),
        ["styleNote.walnut"] = ("胡桃木护墙板，金框，壁灯烛光，像老宅藏画室", "Walnut panelling, gilt frame, candle sconce, a house collection"),
        ["light.framing"] = ("轮廓切光", "Framing Projector"),
        ["light.darkSpot"] = ("暗房低照", "Low Spot"),
        ["light.luminous"] = ("发光顶棚", "Luminous Ceiling"),
        ["light.cove"] = ("穹顶漫反", "Cove Light"),
        ["lightNote.framing"] = ("投影灯按画框切出光形，墙面压暗约三档，画像自己发光", "A framing projector cuts light to the frame; the wall drops about three stops"),
        ["lightNote.vault"] = ("拱顶缝隙洒下的柔和天光，上亮下暗", "Soft daylight down from a vault slot, bright above"),
        ["lightNote.darkSpot"] = ("暖色窄光，四周几乎全暗，适合小幅珍品", "A narrow warm beam in a near-dark room"),
        ["lightNote.sideWindow"] = ("左侧北窗的冷白光，向右渐暗", "Cool north light from a window on the left"),
        ["lightNote.luminous"] = ("整片发光顶棚，几乎没有阴影", "A whole glowing ceiling, almost no shadow"),
        ["lightNote.candle"] = ("左下壁灯的暖烛光，房间昏暗", "Warm light from a sconce at the lower left, dim room"),
        ["lightNote.cove"] = ("从顶部灯槽反射下来的暖光", "Warm light bounced down from a ceiling cove"),
        ["lightNote.hybrid"] = ("天光打底，再加一盏射灯突出画面", "Daylight base with a spot to lift the work"),
        ["style.floater"] = ("暖灰浮框", "Floater"),
        ["style.salon"] = ("古典沙龙", "Salon"),
        ["styleNote.floater"] = ("石灰墙，胡桃木浮框，画面悬在框里", "Limewash wall, walnut floater frame"),
        ["styleNote.whiteCube"] = ("暖白墙，细橡木框，下宽上窄的卡纸", "Warm white wall, thin oak frame, bottom-weighted mat"),
        ["styleNote.salon"] = ("按画作主色挑深色墙，金色雕花框", "Deep wall chosen against the painting, gilded frame"),
        ["styleNote.darkroom"] = ("炭黑墙，黑金属框，宽白卡纸", "Charcoal wall, black metal frame, wide white mat"),
        ["styleNote.concrete"] = ("模板清水墙，无框面板", "Board-formed concrete, frameless panel"),
        ["light.auto"] = ("跟随展墙", "Match Wall"),
        ["light.spot"] = ("射灯", "Spotlight"),
        ["lightNote.pictureLight"] = ("画框上方的黄铜画灯，光从上往下洒在画面上", "A brass lamp over the frame pours light down the work"),
        ["style.curated"] = ("按作品", "Curated"),
        ["style.washi"] = ("和纸", "Washi"),
        ["styleNote.washi"] = ("和纸墙，桧木细框，适合浮世绘和水墨", "Washi paper wall, hinoki frame; for prints and ink"),
        ["styleNote.brick"] = ("刷白缝的红砖墙，黑框白卡纸", "Loft brick, black frame, white mat"),
        ["styleNote.slats"] = ("橡木格栅墙，黑框象牙卡纸", "Oak slat wall, black frame, ivory mat"),
        ["styleNote.midnight"] = ("深夜蓝墙，黄铜内衬浮框", "Midnight-blue wall, brass-lined floater"),
        ["recommended"] = ("推荐展墙", "Suggested wall"),
        ["paperName"] = ("墙上画报", "The Wall Gazette"),
        ["vol"] = ("第一卷", "Vol. I"),
        ["index"] = ("索引", "Index"),
        ["curatorNote"] = ("策展建议", "Curator’s note"),
        ["moreWorks"] = ("更多作品", "More works"),
        ["year"] = ("年份", "Year"),
        ["before1400"] = ("1400 年以前", "Before 1400"),
        ["lightNote.auto"] = ("每种展墙用自己的默认灯光", "Each wall uses its own default light"),
        ["lightNote.off"] = ("均匀照明，没有光斑", "Even light, no falloff"),
        ["lightNote.wash"] = ("顶部导轨灯均匀洗亮整面墙", "Track lights wash the whole wall evenly"),
        ["lightNote.spot"] = ("暖色射灯照亮画作，四周渐暗", "A warm spot on the work, the room falls off"),
        ["lightNote.skylight"] = ("斜上方的冷色自然光", "Cool daylight from above at an angle"),
    };

    public static string T(string key) => Table.TryGetValue(key, out var e) ? (Chinese ? e.Zh : e.En) : key;
    public static string Source(SourceID source)
    {
        var names = new Dictionary<SourceID, (string Zh, string En)>
        {
            [SourceID.Masterpieces] = ("名画全集", "Masterpieces"), [SourceID.Met] = ("大都会艺术博物馆", "The Met"),
            [SourceID.Chicago] = ("芝加哥艺术博物馆", "Art Institute of Chicago"), [SourceID.Cleveland] = ("克利夫兰艺术博物馆", "Cleveland Museum of Art"),
            [SourceID.Rijks] = ("荷兰国立博物馆", "Rijksmuseum"), [SourceID.NatGeo] = ("国家地理", "National Geographic"),
            [SourceID.Bing] = ("Bing 每日", "Bing Daily"), [SourceID.Wikimedia] = ("维基共享资源每日图片", "Wikimedia Picture of the Day"), [SourceID.Local] = ("本地文件夹", "Folders"),
        };
        return names.TryGetValue(source, out var e) ? Chinese ? e.Zh : e.En : source.ToString();
    }

    public static string Genre(string genre)
    {
        var names = new Dictionary<string, (string Zh, string En)>
        {
            ["landscape"] = ("风景", "Landscape"), ["cityscape"] = ("城市", "Cityscape"), ["seascape"] = ("海景", "Seascape"),
            ["genre"] = ("风俗", "Everyday Life"), ["portrait"] = ("肖像", "Portrait"), ["stillLife"] = ("静物", "Still Life"),
            ["interior"] = ("室内", "Interior"), ["animal"] = ("动物", "Animals"), ["story"] = ("宗教与神话", "Myth & Faith"), ["other"] = ("其他", "Other"),
            ["wildlife"] = ("野生动物", "Wildlife"), ["ocean"] = ("海洋", "Ocean"), ["sky"] = ("星空与天象", "Sky"),
            ["culture"] = ("人文", "People & Culture"), ["places"] = ("城市与建筑", "Places"),
        };
        return names.TryGetValue(genre, out var e) ? Chinese ? e.Zh : e.En : genre;
    }

    private static string Camel<T>(T value) where T : struct => char.ToLowerInvariant(value.ToString()![0]) + value.ToString()![1..];
    public static string Style(GalleryStyle style) => T("style." + Camel(style));
    public static string Lighting(Lighting lighting) => T("light." + Camel(lighting));
    public static string Position(CaptionPosition position) => position == CaptionPosition.Off ? T("positionOff") : T(Camel(position));
    public static string CaptionLanguageName(CaptionLanguage language) => language == CaptionLanguage.Original ? T("original") : language == CaptionLanguage.ZhHans ? "简体中文" : language.ToString();
    public static string Interval(ChangeInterval interval) => interval switch
    {
        ChangeInterval.Off => T("off"), ChangeInterval.Minutes15 => T("every15m"), ChangeInterval.Hour1 => T("every1h"),
        ChangeInterval.Hours3 => T("every3h"), ChangeInterval.Hours6 => T("every6h"), _ => T("daily"),
    };
    public static string Fit(FitMode fit) => fit == FitMode.Fill ? T("fill") : T("matte");
}
