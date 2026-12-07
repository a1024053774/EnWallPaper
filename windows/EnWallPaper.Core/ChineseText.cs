namespace EnWallPaper.Core;

/// Converts the Traditional Chinese characters that appear in the bundled Wikidata catalogue.
/// Character pairs were checked against every catalogue label; none of these characters has more
/// than one Simplified form in the catalogue. The table is data, not a runtime dependency.
public static class ChineseText
{
    private const string Traditional = "亞來個倫傑傘傷僕兒內兩創勛勝厭吳員喚喬國園圓圖團執報場塊墮壇壺夢奧婦婭嬰學宮對崙帶庫廠廣廳彈後恆悅愛憂憶戰戲採擊斬時書會東榮樂樹橫欽歐歡殤殺氣沖漢濤灘烏無煙熱爭爾猶獨獵獸現瓊甦畫當發眾祿禮穌築簾籃約紅紉納紗紳結絞絲經維縛縫繪罌罰羅聖聯聶脈脫腳與舉艦茲華萊葉薩藍蘇蘋蘭蘿處號衛裏裝裡視親記訝訪話誠課誹諧諸諾謗讀變讚貝財貴費賽蹟輕過達遺邊釘鋼鍛鏡鐵長門閂開間陸陽階雙靈靜響預領頭顱風館馬騎驗驚體魚鱷鳶鴉鵝鵲麗麥黃點齊";
    private const string Simplified = "亚来个伦杰伞伤仆儿内两创勋胜厌吴员唤乔国园圆图团执报场块堕坛壶梦奥妇娅婴学宫对仑带库厂广厅弹后恒悦爱忧忆战戏采击斩时书会东荣乐树横钦欧欢殇杀气冲汉涛滩乌无烟热争尔犹独猎兽现琼苏画当发众禄礼稣筑帘篮约红纫纳纱绅结绞丝经维缚缝绘罂罚罗圣联聂脉脱脚与举舰兹华莱叶萨蓝苏苹兰萝处号卫里装里视亲记讶访话诚课诽谐诸诺谤读变赞贝财贵费赛迹轻过达遗边钉钢锻镜铁长门闩开间陆阳阶双灵静响预领头颅风馆马骑验惊体鱼鳄鸢鸦鹅鹊丽麦黄点齐";

    private static readonly IReadOnlyDictionary<char, char> Table =
        Traditional.Select((c, i) => (c, Simplified[i])).ToDictionary(x => x.c, x => x.Item2);

    public static string ToSimplified(string text)
    {
        var chars = text.ToCharArray();
        var changed = false;
        for (var i = 0; i < chars.Length; i++)
            if (Table.TryGetValue(chars[i], out var simplified)) { chars[i] = simplified; changed = true; }
        return changed ? new string(chars) : text;
    }
}
