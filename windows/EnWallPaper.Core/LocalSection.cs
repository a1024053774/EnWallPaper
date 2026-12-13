using System.Text.Json;
using System.Text.RegularExpressions;
using SkiaSharp;

namespace EnWallPaper.Core;

// Local section v1. The immutable catalogue is shared by source selection and history redraws.
internal sealed record LocalSection(string Id, string Title, SourceGroup Group, int Order,
    Artwork[] Works, LocalSection.Scene Day, LocalSection.Scene Night)
{
    internal static string Root => Path.Combine(AppPaths.RoamingData, "Extensions", "Sections");
    internal static (LocalSection[] Sections, string[] Rejected) Catalog { get; } = Scan(Root);
    internal static LocalSection? Find(string? id) => Catalog.Sections.FirstOrDefault(s => s.Id == id);
    internal static LocalSection? For(Artwork art) => art.Id.StartsWith("section:", StringComparison.Ordinal)
        ? Catalog.Sections.FirstOrDefault(s => art.Id.StartsWith(s.Id + ":", StringComparison.Ordinal)) : null;
    public override string ToString() => Title;

    internal sealed record Scene(GalleryStyle Style, Lighting Light, WallFinish Finish,
        string? Wallpaper, double Opacity, Beam[] Beams);

    internal sealed record Beam(double X, double Y, double Rx, double Ry, string Color, string Blend, double[] Curve)
    {
        internal bool Valid => X is >= 0 and <= 1 && Y is >= 0 and <= 1
            && Rx is >= .01 and <= 2 && Ry is >= .01 and <= 2
            && Regex.IsMatch(Color ?? "", @"\A#[a-fA-F0-9]{6}\z") && Blend is "screen" or "multiply"
            && Curve is { Length: >= 2 and <= 16 } && Curve[^1] == 0 && Curve.All(v => v is >= 0 and <= 1);
    }

    private sealed record Picture(string File, string Title, string? Artist = null);
    private sealed record Look(string Style, string Light, string Finish, string? Wallpaper = null,
        double? Opacity = null, Beam[]? Beams = null);
    private sealed record Manifest(int Version, string Title, string Group, int Order,
        Picture[] Pictures, Look Day, Look Night);

    internal static (LocalSection[] Sections, string[] Rejected) Scan(string root)
    {
        List<LocalSection> sections = [];
        List<string> rejected = [];
        if (!Directory.Exists(root)) return ([], []);
        try
        {
            if (File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint)) return ([], [Path.GetFileName(root)]);
            foreach (var folder in new DirectoryInfo(root).EnumerateFileSystemInfos())
            {
                if (folder.Name.StartsWith('.')) continue;
                try { sections.Add(Read(folder)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
                {
                    rejected.Add(folder.Name);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { rejected.Add(Path.GetFileName(root)); }
        return (sections.OrderBy(s => s.Order).ThenBy(s => s.Id, StringComparer.Ordinal).ToArray(), rejected.ToArray());
    }

    private static LocalSection Read(FileSystemInfo folder)
    {
        if (!Regex.IsMatch(folder.Name, @"\A[a-z][a-z0-9-]{0,39}\z")
            || (folder.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
            throw new InvalidDataException();
        var manifest = new FileInfo(Path.Combine(folder.FullName, "section.json"));
        if (!manifest.Exists || manifest.Attributes.HasFlag(FileAttributes.ReparsePoint) || manifest.Length > 1048576)
            throw new InvalidDataException();
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true };
        var m = JsonSerializer.Deserialize<Manifest>(File.ReadAllBytes(manifest.FullName), options);
        if (m is not { Version: 1, Order: >= 0 and <= 999, Pictures.Length: >= 1 and <= 500 }
            || string.IsNullOrWhiteSpace(m.Title) || new System.Globalization.StringInfo(m.Title).LengthInTextElements > 40
            || m.Pictures.Any(p => p == null || string.IsNullOrWhiteSpace(p.Title))
            || m.Pictures.DistinctBy(p => p.File).Count() != m.Pictures.Length) throw new InvalidDataException();

        static T Choice<T>(string name) where T : struct, Enum
        {
            foreach (var value in Enum.GetValues<T>())
                if (JsonNamingPolicy.CamelCase.ConvertName(value.ToString()) == name) return value;
            throw new InvalidDataException();
        }

        string Image(string name)
        {
            if (name == null || !Regex.IsMatch(name, @"\A[a-z0-9]+\.(jpg|jpeg|png)\z")) throw new InvalidDataException();
            var path = Path.Combine(folder.FullName, name);
            if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new InvalidDataException();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var codec = SKCodec.Create(stream);
            if (codec?.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png)) throw new InvalidDataException();
            return path;
        }

        Scene Resolve(Look look, WallTone tone)
        {
            if (look == null) throw new InvalidDataException();
            var style = Choice<GalleryStyle>(look.Style);
            var beams = look.Beams ?? [];
            if (style.Tone() != tone || beams.Length > 8 || beams.Any(b => b == null || !b.Valid)) throw new InvalidDataException();
            var light = Choice<Lighting>(look.Light);
            if (look.Finish == "wallpaper" && look.Wallpaper != null && look.Opacity is >= 0 and <= 1)
                return new(style, light, WallFinish.Original, Image(look.Wallpaper), look.Opacity.Value, beams);
            var finish = Choice<WallFinish>(look.Finish);
            if (finish == WallFinish.Recommended || look.Wallpaper != null || look.Opacity != null) throw new InvalidDataException();
            return new(style, light, finish, null, 0, beams);
        }

        var id = "section:" + folder.Name;
        var works = m.Pictures.Select(p =>
        {
            var url = new Uri(Image(p.File));
            return new Artwork { Id = id + ":" + p.File, Source = SourceID.Local, Title = p.Title,
                Artist = p.Artist, ImageUrl = url, ThumbUrl = url };
        }).ToArray();
        return new(id, m.Title, Choice<SourceGroup>(m.Group), m.Order, works,
            Resolve(m.Day, WallTone.Light), Resolve(m.Night, WallTone.Dark));
    }
}
