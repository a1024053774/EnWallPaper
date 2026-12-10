using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EnWallPaper.Core;

return await WallArtCli.RunAsync(args);

internal sealed class WallArtFatal(string message) : Exception(message);

internal static class WallArtCli
{
    private static readonly HashSet<string> Kinds =
    [
        "Q3305213", "Q11060274", "Q18218093", "Q93184", "Q28913685", "Q22669139", "Q134194",
        "Q99516640", "Q16905550", "Q15727816", "Q18573970", "Q79218", "Q475476", "Q144496",
        "Q18761202", "Q18887969"
    ];
    private const int MaxPixels = 1_000_000_000;
    private static bool _jsonMode;

    private sealed record Candidate(string Qid, string? Title, string? TitleZh, string? Artist, int? Year,
        string? File, bool UsableImage, bool IsAcceptedKind);

    private static JsonObject? O(JsonNode? node, string key) => (node as JsonObject)?[key] as JsonObject;
    private static JsonArray? A(JsonNode? node, string key) => (node as JsonObject)?[key] as JsonArray;
    private static string? S(JsonNode? node, string key)
    {
        var value = (node as JsonObject)?[key];
        return value is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    }
    private static int? I(JsonNode? node, string key)
    {
        var value = (node as JsonObject)?[key];
        if (value is not JsonValue v) return null;
        if (v.TryGetValue<int>(out var i)) return i;
        if (v.TryGetValue<long>(out var l)) return checked((int)l);
        return null;
    }

    private static void Fatal(string message) => throw new WallArtFatal(message);

    private static void ValidateQids(IEnumerable<string> qids)
    {
        foreach (var q in qids)
            if (!Regex.IsMatch(q, @"^Q[1-9]\d*$")) Fatal($"invalid Wikidata QID \"{q}\" (expected Q followed by a nonzero number)");
    }

    private static List<string> Unique(IEnumerable<string> ids)
    {
        var seen = new HashSet<string>();
        return ids.Where(seen.Add).ToList();
    }

    private static bool AllowedImageFile(string file)
    {
        var ext = Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
        return ext is "jpg" or "jpeg" or "png" or "tif" or "tiff" or "webp";
    }

    private static async Task<JsonObject> Wikidata(Dictionary<string, string> query)
    {
        query["format"] = "json";
        var root = (await Http.JsonAsync(Http.Url("https://www.wikidata.org/w/api.php", query))) as JsonObject
                   ?? throw new SourceException("wikidata");
        if (O(root, "error") is { } err) throw new SourceException("wikidata error: " + (S(err, "info") ?? S(err, "code") ?? "unknown"));
        return root;
    }

    private static async Task<JsonObject> Commons(Dictionary<string, string> query)
    {
        query["format"] = "json";
        return (await Http.JsonAsync(Http.Url("https://commons.wikimedia.org/w/api.php", query))) as JsonObject
               ?? throw new SourceException("commons");
    }

    private static JsonArray Claims(JsonObject entity, string property) => A(O(entity, "claims"), property) ?? [];
    private static JsonNode? ClaimValueNode(JsonNode? claim) => O(O(claim, "mainsnak"), "datavalue")?["value"];
    private static List<string> ClaimIds(JsonObject entity, string property) =>
        Claims(entity, property).Select(c => S(ClaimValueNode(c) as JsonObject, "id"))
            .Where(x => x != null).Cast<string>().ToList();

    private static int? InceptionYear(JsonObject entity)
    {
        var value = ClaimValueNode(Claims(entity, "P571").FirstOrDefault());
        var t = S(value as JsonObject, "time");
        return t is { Length: >= 5 } && int.TryParse(t.Substring(1, 4), out var y) ? y : null;
    }

    private static string? PlainClaimValue(JsonObject entity, string property)
    {
        var data = O(O(Claims(entity, property).FirstOrDefault() as JsonObject, "mainsnak"), "datavalue");
        var value = data?["value"];
        return value is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    }

    private static string? ImageFile(JsonObject entity) => PlainClaimValue(entity, "P18");
    private static string? CommonsCategory(JsonObject entity) => PlainClaimValue(entity, "P373");

    private static (string? En, string? Zh) Labels(JsonObject entity)
    {
        var l = O(entity, "labels");
        return (S(O(l, "en"), "value") ?? S(O(l, "mul"), "value"),
            S(O(l, "zh"), "value") ?? S(O(l, "zh-hans"), "value") ?? S(O(l, "zh-hant"), "value"));
    }

    private static async Task<Dictionary<string, JsonObject>> Entities(IReadOnlyList<string> ids)
    {
        if (ids.Count == 0) return [];
        ValidateQids(ids);
        var output = new Dictionary<string, JsonObject>();
        var unique = ids.ToHashSet().OrderBy(x => x, StringComparer.Ordinal).ToArray();
        foreach (var batch in unique.Chunk(50))
        {
            var root = await Wikidata(new()
            {
                ["action"] = "wbgetentities",
                ["ids"] = string.Join('|', batch),
                ["props"] = "labels|claims",
                ["languages"] = "en|zh|zh-hans|zh-hant|mul",
            });
            if (O(root, "entities") is { } entities)
                foreach (var kv in entities)
                    if (kv.Value is JsonObject entity) output[kv.Key] = entity;
        }
        return output;
    }

    private static async Task<Dictionary<string, int>> ImageSizes(IReadOnlyList<string> files)
    {
        var output = new Dictionary<string, int>();
        foreach (var chunk in files.Chunk(50))
        {
            var titles = chunk.Select(f => "File:" + f);
            var root = await Commons(new()
            {
                ["action"] = "query", ["prop"] = "imageinfo", ["iiprop"] = "size", ["titles"] = string.Join('|', titles),
            });
            if (O(O(root, "query"), "pages") is not { } pages) continue;
            foreach (var kv in pages)
            {
                if (kv.Value is not JsonObject page || S(page, "title") is not { } title) continue;
                if (A(page, "imageinfo")?.FirstOrDefault() is not JsonObject info) continue;
                if (I(info, "width") is { } w && I(info, "height") is { } h) output[title] = checked(w * h);
            }
        }
        return output;
    }

    private static async Task<string?> SmallerCopy(string category)
    {
        var root = await Commons(new()
        {
            ["action"] = "query", ["generator"] = "categorymembers", ["gcmtitle"] = "Category:" + category,
            ["gcmtype"] = "file", ["gcmlimit"] = "50", ["prop"] = "imageinfo", ["iiprop"] = "size",
        });
        (string Title, int Pixels)? best = null;
        if (O(O(root, "query"), "pages") is not { } pages) return null;
        foreach (var kv in pages)
        {
            if (kv.Value is not JsonObject page || S(page, "title") is not { } title) continue;
            if (A(page, "imageinfo")?.FirstOrDefault() is not JsonObject info) continue;
            if (I(info, "width") is not { } w || I(info, "height") is not { } h) continue;
            var px = checked(w * h);
            if (px > 0 && px <= MaxPixels && AllowedImageFile(title) && px > (best?.Pixels ?? 0)) best = (title, px);
        }
        return best?.Title.Replace("File:", "", StringComparison.Ordinal);
    }

    private static string? CleanChineseTitle(string? title, string? artist, string? artistZh)
    {
        if (title == null) return null;
        var m = Regex.Match(title, @"^(.*?)[\s　]*[（(]([^（）()]+)[）)]$");
        if (!m.Success) return title;
        var inner = m.Groups[2].Value.Trim();
        var generic = new HashSet<string> { "绘画", "油画", "画作", "作品", "版画", "水彩画", "素描" };
        var principals = new[] { artist, artistZh }.Where(x => x != null).Cast<string>().ToArray();
        return generic.Contains(inner) || principals.Contains(inner) || principals.Any(p => inner == p + "作品")
            ? m.Groups[1].Value.Trim() : title;
    }

    private static string SpecialFilePath(string file) =>
        "https://commons.wikimedia.org/wiki/Special:FilePath/" + Uri.EscapeDataString(file);

    private static async Task<List<Candidate>> Probe(IReadOnlyList<string> qids)
    {
        var ents = await Entities(qids);
        var painterIds = qids.Where(ents.ContainsKey).SelectMany(q => ClaimIds(ents[q], "P170")).Distinct().ToArray();
        var painters = await Entities(painterIds);
        var files = qids.Where(ents.ContainsKey).Select(q => ImageFile(ents[q])).Where(f => f != null).Cast<string>().ToArray();
        var sizes = await ImageSizes(files);
        var output = new List<Candidate>();
        foreach (var qid in qids)
        {
            if (!ents.TryGetValue(qid, out var e)) continue;
            var (en, zh) = Labels(e);
            var painter = ClaimIds(e, "P170").FirstOrDefault() is { } p && painters.TryGetValue(p, out var pe) ? Labels(pe).En : null;
            var file = ImageFile(e);
            var sizeUsable = file != null && sizes.TryGetValue("File:" + file, out var px) && px > 0 && px <= MaxPixels;
            output.Add(new Candidate(qid, en ?? zh, zh, painter, InceptionYear(e), file,
                sizeUsable && file != null && AllowedImageFile(file), ClaimIds(e, "P31").Any(Kinds.Contains)));
        }
        return output;
    }

    private static void PrintJson(JsonObject value) => Console.Out.WriteLine(value.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

    private static JsonObject WorkDict(Masterpieces.Work w)
    {
        var d = new JsonObject { ["qid"] = w.Id, ["title"] = w.Title };
        if (w.TitleZh != null) d["titleZh"] = w.TitleZh;
        if (w.Artist != null) d["artist"] = w.Artist;
        if (w.ArtistZh != null) d["artistZh"] = w.ArtistZh;
        if (w.Year != null) d["year"] = w.Year;
        if (w.Collection != null) d["collection"] = w.Collection;
        return d;
    }

    private static async Task Search(string query)
    {
        var lang = Regex.IsMatch(query, @"\p{IsCJKUnifiedIdeographs}") ? "zh" : "en";
        JsonObject root;
        try
        {
            root = await Wikidata(new()
            {
                ["action"] = "wbsearchentities", ["search"] = query, ["language"] = lang,
                ["uselang"] = lang, ["type"] = "item", ["limit"] = "8",
            });
        }
        catch (Exception ex) { Fatal("search failed: " + ex.Message); return; }
        var qids = (A(root, "search") ?? []).Select(x => S(x as JsonObject, "id")).Where(x => x != null).Cast<string>().ToList();
        var probeIds = new List<string>();
        try
        {
            var direct = await Entities(qids);
            var painters = qids.Where(qid => direct.TryGetValue(qid, out var e) && ClaimIds(e, "P31").Contains("Q5")).ToArray();
            foreach (var painter in painters.Take(2))
            {
                var reverse = await Wikidata(new()
                {
                    ["action"] = "query", ["list"] = "search", ["srsearch"] = "haswbstatement:P170=" + painter, ["srlimit"] = "8",
                });
                probeIds.AddRange((A(O(reverse, "query"), "search") ?? []).Select(x => S(x as JsonObject, "title")).Where(x => x != null).Cast<string>());
            }
        }
        catch (Exception ex) { Fatal("metadata lookup failed: " + ex.Message); return; }
        probeIds = Unique(probeIds.Concat(qids));
        List<Candidate> candidates;
        try { candidates = (await Probe(probeIds)).Where(c => c.Title != null).ToList(); }
        catch (Exception ex) { Fatal("metadata lookup failed: " + ex.Message); return; }
        var paintable = candidates.Where(c => c.IsAcceptedKind).ToList();
        if (_jsonMode)
        {
            PrintJson(new JsonObject
            {
                ["query"] = query,
                ["candidates"] = new JsonArray(paintable.Select(c => (JsonNode)new JsonObject
                {
                    ["qid"] = c.Qid, ["title"] = c.Title ?? "", ["titleZh"] = c.TitleZh,
                    ["artist"] = c.Artist, ["year"] = c.Year, ["usableImage"] = c.UsableImage,
                }).ToArray())
            });
        }
        else
        {
            if (paintable.Count == 0) { Console.Out.WriteLine($"no painting-like candidates for \"{query}\""); return; }
            foreach (var c in paintable)
                Console.Out.WriteLine($"{c.Qid}  {c.Title ?? "?"}{(c.TitleZh != null ? " / " + c.TitleZh : "")}  —  {c.Artist ?? "?"}, {c.Year?.ToString() ?? "?"}" + (c.UsableImage ? "" : "  [no usable image]"));
        }
    }

    private static async Task Add(IReadOnlyList<string> qids)
    {
        Dictionary<string, JsonObject> ents;
        try { ents = await Entities(qids); } catch (Exception ex) { Fatal("metadata lookup failed: " + ex.Message); return; }
        var problems = new List<string>();
        var works = new List<Masterpieces.Work>();
        var refIds = qids.Where(ents.ContainsKey).SelectMany(q =>
        {
            var e = ents[q];
            return ClaimIds(e, "P170").Concat(ClaimIds(e, "P135")).Concat(ClaimIds(e, "P136")).Concat(ClaimIds(e, "P195"));
        }).ToHashSet();
        Dictionary<string, JsonObject> refs;
        try { refs = await Entities(refIds.ToArray()); } catch (Exception ex) { Fatal("metadata lookup failed: " + ex.Message); return; }
        string? EnL(string? qid) => qid != null && refs.TryGetValue(qid, out var e) ? Labels(e).En : null;
        string? ZhL(string? qid) => qid != null && refs.TryGetValue(qid, out var e) ? Labels(e).Zh : null;

        var files = new List<string>();
        foreach (var qid in qids)
        {
            if (!ents.TryGetValue(qid, out var e) || e.ContainsKey("missing")) { problems.Add($"{qid}: no such Wikidata item"); continue; }
            var types = ClaimIds(e, "P31");
            if (!types.Any(Kinds.Contains)) { problems.Add($"{qid}: not a painting/print/drawing (instance of {types.FirstOrDefault() ?? "nothing"})"); continue; }
            if (ImageFile(e) is not { } image) { problems.Add($"{qid}: has no image (P18)"); continue; }
            if (!AllowedImageFile(image)) { problems.Add($"{qid}: image format is not supported (jpg/jpeg/png/tif/tiff/webp only)"); continue; }
            files.Add(image);
        }
        Dictionary<string, int> sizes;
        try { sizes = await ImageSizes(files); } catch (Exception ex) { Fatal("image probe failed: " + ex.Message); return; }

        foreach (var qid in qids)
        {
            if (!ents.TryGetValue(qid, out var e) || ImageFile(e) is not { } file || problems.Any(p => p.StartsWith(qid + ":", StringComparison.Ordinal))) continue;
            var chosen = file;
            if (!sizes.TryGetValue("File:" + file, out var px)) { problems.Add($"{qid}: image probe returned no size for File:{file}"); continue; }
            if (px == 0) { problems.Add($"{qid}: image probe returned zero pixels for File:{file}"); continue; }
            if (px > MaxPixels)
            {
                if (CommonsCategory(e) is not { } cat || await SmallerCopy(cat) is not { } copy)
                {
                    problems.Add($"{qid}: image is a {px / 1_000_000} Mpx scan Commons cannot thumbnail, and no smaller copy in its category"); continue;
                }
                chosen = copy;
            }
            var (enT, zhTRaw) = Labels(e);
            if ((enT ?? zhTRaw) is not { } title) { problems.Add($"{qid}: no English or Chinese label"); continue; }
            var artist = EnL(ClaimIds(e, "P170").FirstOrDefault());
            var artistZh = PainterNames.Zh(artist) ?? ZhL(ClaimIds(e, "P170").FirstOrDefault());
            works.Add(new Masterpieces.Work
            {
                Id = qid,
                Title = title,
                TitleZh = CleanChineseTitle(zhTRaw, artist, artistZh),
                Artist = artist,
                ArtistZh = artistZh,
                Year = InceptionYear(e),
                Image = SpecialFilePath(chosen),
                Movement = EnL(ClaimIds(e, "P135").FirstOrDefault()),
                Genre = EnL(ClaimIds(e, "P136").FirstOrDefault()),
                Collection = EnL(ClaimIds(e, "P195").FirstOrDefault()),
            });
        }

        var added = 0;
        var dups = new List<string>();
        if (works.Count != 0)
        {
            try
            {
                var r = UserCatalog.Add(works, DateTime.Now.ToString("yyyy-MM-dd"));
                added = r.Added;
                dups = r.Duplicates;
            }
            catch (Exception ex) { Fatal("could not write the user catalogue: " + ex.Message); return; }
        }
        foreach (var qid in qids.Where(q => ents.ContainsKey(q) && !problems.Any(p => p.StartsWith(q + ":", StringComparison.Ordinal)) && dups.Contains(q)))
            problems.Add(qid + ": already in the catalogue");
        if (_jsonMode)
        {
            PrintJson(new JsonObject
            {
                ["added"] = new JsonArray(works.Where(w => !dups.Contains(w.Id)).Select(w => (JsonNode)WorkDict(w)).ToArray()),
                ["duplicates"] = new JsonArray(dups.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
                ["errors"] = new JsonArray(problems.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
            });
        }
        else
        {
            foreach (var w in works.Where(w => !dups.Contains(w.Id)))
                Console.Out.WriteLine($"added {w.Id}  {w.Title}{(w.TitleZh != null ? " / " + w.TitleZh : "")}  —  {w.Artist ?? "?"}, {w.Year?.ToString() ?? "?"}");
        }
        if (added == 0 || problems.Count != 0)
        {
            if (problems.Count == 0) Console.Error.WriteLine("nothing added");
            else foreach (var p in problems) Console.Error.WriteLine("error: " + p);
            throw new WallArtFatal("");
        }
    }

    private static int List()
    {
        var works = UserCatalog.Works();
        if (_jsonMode)
            PrintJson(new JsonObject
            {
                ["count"] = works.Count,
                ["works"] = new JsonArray(works.Select(w => (JsonNode)WorkDict(w)).ToArray()),
            });
        else
        {
            if (works.Count == 0) Console.Out.WriteLine($"user catalogue is empty ({UserCatalog.DirectoryPath})");
            foreach (var w in works)
                Console.Out.WriteLine($"{w.Id}  {w.Title}{(w.TitleZh != null ? " / " + w.TitleZh : "")}  —  {w.Artist ?? "?"}, {w.Year?.ToString() ?? "?"}");
        }
        return 0;
    }

    private static int Remove(IReadOnlyList<string> qids)
    {
        var have = UserCatalog.Qids();
        var missing = qids.Where(q => !have.Contains(q)).ToList();
        int removed;
        try { removed = UserCatalog.Remove(qids.ToHashSet()); }
        catch (Exception ex) { Fatal("could not update the user catalogue: " + ex.Message); return 1; }
        foreach (var m in missing) Console.Error.WriteLine($"error: {m} is not in the user catalogue");
        if (_jsonMode)
            PrintJson(new JsonObject
            {
                ["removed"] = removed,
                ["notUserAdded"] = new JsonArray(missing.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
            });
        else Console.Out.WriteLine($"removed {removed} work(s)");
        return missing.Count == 0 ? 0 : 1;
    }

    private static string Help => "wallart — add works to EnWallPaper's masterpiece catalogue (no rebuild needed).\n\n" +
        "USAGE\n  wallart search <name or painter>\n  wallart add <QID…>\n  wallart list\n  wallart remove <QID…>\n  --json machine-readable output (for AI assistants)\n\n" +
        "An AI assistant should search, pick the right candidate, then add its QID. Zero exit means the work is catalogued.\n" +
        "User catalogue: " + UserCatalog.ManagedFile + "\nImages stay on Wikimedia Commons and are downloaded only when browsed or applied.";

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            var list = args.ToList();
            _jsonMode = list.Remove("--json");
            if (list.Count == 0) { Console.Out.WriteLine(Help); return 0; }
            var cmd = list[0];
            var rest = list.Skip(1).ToList();
            switch (cmd)
            {
                case "search":
                    if (rest.Count == 0) Fatal("usage: wallart search <name or painter>");
                    await Search(string.Join(' ', rest));
                    return 0;
                case "add":
                    if (rest.Count == 0) Fatal("usage: wallart add <QID…>");
                    ValidateQids(rest);
                    await Add(Unique(rest));
                    return 0;
                case "list": return List();
                case "remove":
                    if (rest.Count == 0) Fatal("usage: wallart remove <QID…>");
                    ValidateQids(rest);
                    return Remove(rest);
                case "--help" or "-h" or "help": Console.Out.WriteLine(Help); return 0;
                default: Fatal($"unknown subcommand \"{cmd}\"\n{Help}"); return 1;
            }
        }
        catch (WallArtFatal ex)
        {
            if (ex.Message.Length != 0)
            {
                if (_jsonMode) PrintJson(new JsonObject { ["error"] = ex.Message });
                Console.Error.WriteLine(ex.Message);
            }
            return 1;
        }
        catch (Exception ex)
        {
            if (_jsonMode) PrintJson(new JsonObject { ["error"] = ex.Message });
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
