using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace EnWallPaper.Core;

public sealed class UserCatalogError(string message) : Exception(message)
{
    public static UserCatalogError Unreadable(string path) => new($"catalogue file is unreadable or malformed: {Path.GetFileName(path)}");
    public static UserCatalogError EmptyTitle(string id) => new($"catalogue entry {id} has an empty title");
}

/// Works the user (or their AI assistant, through wallart) adds without recompiling the app.
/// Files use the same { built, works[] } shape as masterpieces.json. Extra root/work fields are preserved.
public static class UserCatalog
{
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string DirectoryPath
    {
        get
        {
            var overridePath = Environment.GetEnvironmentVariable("ENWALLPAPER_CATALOG_DIR");
            return !string.IsNullOrWhiteSpace(overridePath) ? overridePath : Path.Combine(AppPaths.RoamingData, "catalogs");
        }
    }

    public static string ManagedFile => Path.Combine(DirectoryPath, "user-added.json");
    private static string LockFile => Path.Combine(DirectoryPath, ".lock");

    public static IReadOnlyList<string> Files(string? directory = null)
    {
        var dir = directory ?? DirectoryPath;
        try
        {
            return Directory.EnumerateFiles(dir, "*.json").OrderBy(Path.GetFileName, StringComparer.Ordinal).ToArray();
        }
        catch { return []; }
    }

    internal static Masterpieces.CatalogFile Decode(string path, bool strict = false)
    {
        try
        {
            var text = File.ReadAllText(path);
            ValidateShape(text);
            return JsonSerializer.Deserialize<Masterpieces.CatalogFile>(text, ReadOptions)
                   ?? throw new JsonException("empty catalogue");
        }
        catch (Exception ex) when (!strict && ex is not UserCatalogError)
        {
            throw UserCatalogError.Unreadable(path);
        }
    }

    private static void ValidateShape(string text)
    {
        if (JsonNode.Parse(text) is not JsonObject root) throw new JsonException("catalogue root must be an object");
        var worksKeys = root.Where(kv => string.Equals(kv.Key, "works", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (worksKeys.Length > 1) throw new JsonException("duplicate works arrays");
        if (worksKeys.Length == 0) return;
        if (worksKeys[0].Value is not JsonArray works) throw new JsonException("works must be an array");
        foreach (var item in works)
        {
            if (item is not JsonObject work) throw new JsonException("catalogue works must be objects");
            foreach (var required in new[] { "id", "title", "image" })
            {
                var matches = work.Where(kv => string.Equals(kv.Key, required, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (matches.Length != 1 || matches[0].Value is not JsonValue) throw new JsonException($"catalogue work must have one {required} field");
            }
        }
    }

    public static List<Masterpieces.Work> Works(string? directory = null)
    {
        var output = new List<Masterpieces.Work>();
        foreach (var file in Files(directory))
        {
            try { output.AddRange(Decode(file).Works); }
            catch { }
        }
        return output;
    }

    public static HashSet<string> Qids(string? directory = null) => Works(directory).Select(w => w.Id).ToHashSet();

    private static HashSet<string> KnownIds(string directory)
    {
        var ids = new HashSet<string>();
        try { ids.UnionWith(Masterpieces.BundledWorks().Select(w => w.Id)); } catch { }
        foreach (var file in Files(directory))
        {
            try { ids.UnionWith(Decode(file).Works.Where(w => !string.IsNullOrWhiteSpace(w.Title)).Select(w => w.Id)); } catch { }
        }
        return ids;
    }

    private static JsonArray? CanonicalWorksArray(JsonObject root)
    {
        var matches = root.Where(kv => string.Equals(kv.Key, "works", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length == 0) return null;
        if (matches.Length > 1) throw new JsonException("duplicate works arrays");
        if (matches[0].Value is not JsonArray works) throw new JsonException("works must be an array");
        if (!string.Equals(matches[0].Key, "works", StringComparison.Ordinal)) root.Remove(matches[0].Key);
        root["works"] = works;
        return works;
    }

    private static string? StringProperty(JsonObject node, string name)
    {
        foreach (var kv in node)
            if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)) return kv.Value?.GetValue<string>();
        return null;
    }

    /// Serialize the read-modify-write across wallart processes and the app. File locks are released by the OS
    /// even if a writer process exits, so a crashed writer cannot permanently block later additions.
    private static T Locked<T>(string directory, Func<T> body)
    {
        Directory.CreateDirectory(directory);
        var lockPath = Path.Combine(directory, ".lock");
        while (true)
        {
            FileStream? stream = null;
            try { stream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { Thread.Sleep(20); continue; }
            using (stream) return body();
        }
    }

    /// Append works to the managed file, skipping ids already catalogued and duplicate ids in the same batch.
    /// A malformed managed file is never overwritten: adding fails instead of clearing user data.
    public static (int Added, List<string> Duplicates) Add(IReadOnlyList<Masterpieces.Work> newWorks, string built, string? directory = null)
    {
        foreach (var work in newWorks)
            if (string.IsNullOrWhiteSpace(work.Title)) throw UserCatalogError.EmptyTitle(work.Id);
        var dir = directory ?? DirectoryPath;
        return Locked(dir, () =>
        {
            var managed = Path.Combine(dir, "user-added.json");
            var known = KnownIds(dir);
            var batch = new HashSet<string>();
            var fresh = new List<Masterpieces.Work>();
            var duplicates = new List<string>();
            foreach (var work in newWorks)
            {
                if (known.Contains(work.Id) || !batch.Add(work.Id)) duplicates.Add(work.Id);
                else fresh.Add(work);
            }
            if (fresh.Count != 0)
            {
                JsonObject root;
                if (File.Exists(managed))
                {
                    _ = Decode(managed, strict: true);
                    root = JsonNode.Parse(File.ReadAllText(managed)) as JsonObject ?? [];
                }
                else root = [];
                root["built"] = built;
                var works = CanonicalWorksArray(root);
                if (works is null)
                {
                    works = [];
                    root["works"] = works;
                }
                foreach (var work in fresh)
                {
                    var replacement = JsonSerializer.SerializeToNode(work, WriteOptions)!.AsObject();
                    var replaced = false;
                    for (var i = works.Count - 1; i >= 0; i--)
                    {
                        if (works[i] is not JsonObject existing
                            || StringProperty(existing, "id") is not { } existingId
                            || existingId != work.Id
                            || !string.IsNullOrWhiteSpace(StringProperty(existing, "title"))) continue;
                        if (replaced)
                        {
                            works.RemoveAt(i);
                            continue;
                        }
                        foreach (var kv in existing)
                            if (!replacement.Any(r => string.Equals(r.Key, kv.Key, StringComparison.OrdinalIgnoreCase)))
                                replacement[kv.Key] = kv.Value?.DeepClone();
                        works[i] = replacement;
                        replaced = true;
                    }
                    if (!replaced) works.Add(replacement);
                }
                JsonFileStore.WriteAtomic(managed, root.ToJsonString(WriteOptions));
            }
            return (fresh.Count, duplicates);
        });
    }

    /// Remove works from user catalogue files, rewriting their files and deleting files that become empty.
    /// Every file is validated before the first rewrite, so one malformed file cannot cause partial loss.
    public static int Remove(IReadOnlyCollection<string> qids, string? directory = null)
    {
        var dir = directory ?? DirectoryPath;
        return Locked(dir, () =>
        {
            var files = Files(dir);
            foreach (var file in files) _ = Decode(file, strict: true);
            var removed = 0;
            foreach (var file in files)
            {
                var root = JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? [];
                if (CanonicalWorksArray(root) is not { } works) continue;
                var before = works.Count;
                for (var i = works.Count - 1; i >= 0; i--)
                    if (works[i] is JsonObject node && StringProperty(node, "id") is { } id && qids.Contains(id)) works.RemoveAt(i);
                if (works.Count == before) continue;
                if (works.Count == 0) File.Delete(file);
                else JsonFileStore.WriteAtomic(file, root.ToJsonString(WriteOptions));
                removed += before - works.Count;
            }
            return removed;
        });
    }
}
