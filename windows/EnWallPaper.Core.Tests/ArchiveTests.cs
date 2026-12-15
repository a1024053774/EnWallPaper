using EnWallPaper.Core;

namespace EnWallPaper.Core.Tests;

public class ArchiveTests
{
    [Fact]
    public async Task ResumeAfterNetworkFailureKeepsOnlyThePhotoStripAndDeduplicatesCrops()
    {
        var dir = Directory.CreateTempSubdirectory("wall-archive-");
        try
        {
            var path = Path.Combine(dir.FullName, "archive.json");
            var archive = new NatGeoArchive(path);
            const string strip = """
                window['__natgeo__']={"page":{"content":{"ad":{"src":"https://example.org/ad","ttl":"Ad","crdt":"Ad","dsc":"This is a long advertisement, not an archived photograph."},
                "mediaspotlight":[{"src":"https://example.org/sea.jpg?w=300","ttl":"Tides","crdt":"Photograph by Lin","dsc":"A boat in the ocean just before sunrise."},
                {"src":"https://example.org/sea.jpg?w=600","ttl":"Tides","crdt":"Lin","dsc":"A boat in the ocean just before sunrise."}]}}};</script>
                """;
            const string index = "<urlset><loc>https://www.nationalgeographic.com/photo-of-the-day/photo/one</loc><loc>https://www.nationalgeographic.com/photo-of-the-day/photo/two</loc></urlset>";
            var calls = new List<Uri>();
            Task<string> Fetch(Uri url, CancellationToken token)
            {
                calls.Add(url);
                if (calls.Count == 3) throw new HttpRequestException();
                return Task.FromResult(calls.Count == 1 ? index : strip);
            }
            await Assert.ThrowsAsync<HttpRequestException>(() => archive.CollectAsync(Fetch, TimeSpan.Zero, default));
            var resumed = new NatGeoArchive(path);
            Assert.Equal(1, resumed.Read);
            var photo = Assert.Single(resumed.Saved);
            Assert.Equal("Lin", photo.Artist);
            Assert.Equal("https://example.org/sea.jpg", photo.ImageUrl.AbsoluteUri);
            await resumed.CollectAsync(Fetch, TimeSpan.Zero, default);
            Assert.Equal(calls[2], calls[3]);
            Assert.True(resumed.Complete);
            Assert.Equal(2, resumed.Read);
            Assert.Single(resumed.Include([photo]));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task GoneAndEmptyChildMapsDoNotStrandLaterCollections()
    {
        var dir = Directory.CreateTempSubdirectory("wall-maps-");
        try
        {
            var archive = new NatGeoArchive(Path.Combine(dir.FullName, "archive.json"));
            var seen = new List<string>();
            Task<string> Fetch(Uri url, CancellationToken token)
            {
                seen.Add(url.AbsolutePath);
                return Task.FromResult(url.AbsolutePath switch
                {
                    "/sitemaps/sitemap.xml" => "<sitemapindex><loc>https://www.nationalgeographic.com/sitemaps/gone.xml</loc><loc>https://www.nationalgeographic.com/sitemaps/empty.xml</loc><loc>https://www.nationalgeographic.com/sitemaps/latest.xml</loc></sitemapindex>",
                    "/sitemaps/gone.xml" => throw new SourceException("HTTP 410 for www.nationalgeographic.com"),
                    "/sitemaps/empty.xml" => "<urlset />",
                    "/sitemaps/latest.xml" => "<urlset><loc>https://www.nationalgeographic.com/photo-of-the-day/photo/last</loc></urlset>",
                    _ => "window['__natgeo__']={\"page\":{\"content\":{\"mediaspotlight\":[]}}};</script>"
                });
            }
            await archive.CollectAsync(Fetch, TimeSpan.Zero, default);
            Assert.Equal("/photo-of-the-day/photo/last", seen.Last());
            Assert.Equal(1, archive.Read);
            Assert.True(archive.Complete);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task InvalidControlCharactersInChildSitemapMetadataAreIgnored()
    {
        var dir = Directory.CreateTempSubdirectory("wall-map-controls-");
        try
        {
            var archive = new NatGeoArchive(Path.Combine(dir.FullName, "archive.json"));
            const string strip = """
                window['__natgeo__']={"page":{"content":{"mediaspotlight":[{"src":"https://example.org/sea.jpg?w=300","ttl":"Tides","crdt":"Photograph by Lin","dsc":"A boat in the ocean just before sunrise."}]}}};</script>
                """;
            Task<string> Fetch(Uri url, CancellationToken token) => Task.FromResult(url.AbsolutePath switch
            {
                "/sitemaps/sitemap.xml" => "<sitemapindex><loc>https://www.nationalgeographic.com/sitemaps/items.1.xml</loc></sitemapindex>",
                "/sitemaps/items.1.xml" => "<urlset xmlns:image=\"http://www.google.com/schemas/sitemap-image/1.1\"><url><loc>https://www.nationalgeographic.com/photo-of-the-day/photo/one</loc><image:title>under\u0002stand</image:title></url></urlset>",
                _ => strip
            });
            await archive.CollectAsync(Fetch, TimeSpan.Zero, default);
            Assert.Equal(1, archive.Read);
            var photo = Assert.Single(archive.Saved);
            Assert.Equal("Tides", photo.Title);
            Assert.True(archive.Complete);
        }
        finally { dir.Delete(true); }
    }
}
