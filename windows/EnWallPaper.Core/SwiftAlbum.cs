using System.Text.Json;

namespace EnWallPaper.Core;

internal sealed record SwiftAlbum(string Id, string Title, GalleryStyle Day, GalleryStyle Night,
    Lighting DayLight, Lighting NightLight, Uri Archive, Uri[] Photos, SwiftAlbum.Photo Cover, SwiftAlbum.Photo[] Live)
{
    internal sealed record Photo(string Id, string Title, string Credit, Uri Image, Uri Thumb, Uri Page);

    internal static IReadOnlyList<SwiftAlbum> All { get; } = JsonSerializer.Deserialize<SwiftAlbum[]>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Resources", "albums.json")), AppPaths.JsonOptions)!;

    // Local additions and online photographs keep the same exhibition when revisited from history.
    internal static SwiftAlbum? For(Artwork art) => art.Id.StartsWith("ts:", StringComparison.Ordinal)
        ? All.FirstOrDefault(a => art.Id.StartsWith($"ts:{a.Id}:", StringComparison.Ordinal)) : null;

    internal IReadOnlyList<Artwork> Artworks(string? folder)
    {
        var prefix = $"ts:{Id}:";
        var plates = Id == "ttpd" ? Live.Append(Cover) : Live.Prepend(Cover);
        var list = plates.Select(p => new Artwork
        {
            Id = prefix + p.Id, Source = p == Cover ? SourceID.Local : SourceID.Wikimedia,
            Title = p.Title, Artist = "Taylor Swift", Credit = p.Credit, ImageUrl = p.Image,
            ThumbUrl = p.Thumb, PageUrl = p.Page
        }).ToList();
        list.AddRange(Photos.Select((url, index) => new Artwork
        {
            Id = prefix + url.AbsoluteUri, Source = SourceID.Local, Title = $"{Title} · {index + 1:D2}",
            Artist = "Taylor Swift", Credit = "The Taylor Swift Archive", ImageUrl = url, ThumbUrl = url, PageUrl = Archive
        }));
        if (!string.IsNullOrWhiteSpace(folder))
            list.AddRange(Local.Load([folder]).Select(art => art with { Id = prefix + art.Id }));
        return list;
    }
}
