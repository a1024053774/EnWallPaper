using System.Text.Json;
using EnWallPaper.Core;

namespace EnWallPaper.Core.Tests;

public class UpdateTests
{
    private static string ReleaseJson(string tag, string assetName = UpdateChecker.WindowsAssetName, bool draft = false, bool prerelease = false) => $$"""
    {
      "tag_name": "{{tag}}",
      "name": "Windows test release",
      "draft": {{draft.ToString().ToLowerInvariant()}},
      "prerelease": {{prerelease.ToString().ToLowerInvariant()}},
      "html_url": "https://github.com/a1024053774/EnWallPaper/releases/tag/{{tag}}",
      "assets": [
        {
          "name": "{{assetName}}",
          "size": 123456,
          "browser_download_url": "https://github.com/a1024053774/EnWallPaper/releases/download/{{tag}}/{{assetName}}",
          "digest": "sha256:0123456789abcdef"
        }
      ]
    }
    """;

    [Fact]
    public void ParsesNewerWindowsReleaseAndZipAsset()
    {
        var result = UpdateChecker.ParseLatestRelease(ReleaseJson("windows-v0.2.1"), new Version(0, 2, 0, 0));
        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.True(result.HasUpdate);
        Assert.Equal(new Version(0, 2, 1, 0), result.Release!.Version);
        Assert.Equal(UpdateChecker.WindowsAssetName, Path.GetFileName(result.Release.AssetUrl.LocalPath));
        Assert.Equal(123456, result.Release.AssetSize);
        Assert.Equal("sha256:0123456789abcdef", result.Release.Digest);
    }

    [Fact]
    public void ReleaseListSkipsNewerStableReleaseWithoutWindowsZip()
    {
        var json = "[" + ReleaseJson("v9.9.9", assetName: "EnWallPaper-0.1.0.zip") + "," + ReleaseJson("windows-v0.2.1") + "]";
        var result = UpdateChecker.ParseReleases(json, new Version(0, 2, 0, 0));
        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.Equal(new Version(0, 2, 1, 0), result.Release!.Version);
    }

    [Fact]
    public void ReleaseListChoosesHighestWindowsVersionNotCreationOrder()
    {
        var json = "[" + ReleaseJson("windows-v0.2.9") + "," + ReleaseJson("windows-v0.3.0") + "]";
        var result = UpdateChecker.ParseReleases(json, new Version(0, 2, 0, 0));
        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.Equal(new Version(0, 3, 0, 0), result.Release!.Version);
    }

    [Fact]
    public void AtomParserReadsReleaseTagsInFeedOrder()
    {
        const string xml = """
        <feed xmlns="http://www.w3.org/2005/Atom">
          <entry><link rel="alternate" type="text/html" href="https://github.com/a1024053774/EnWallPaper/releases/tag/v0.1.0"/></entry>
          <entry><link rel="alternate" type="text/html" href="https://github.com/a1024053774/EnWallPaper/releases/tag/windows-v0.2.0"/></entry>
        </feed>
        """;
        Assert.Equal(new[] { "v0.1.0", "windows-v0.2.0" }, UpdateChecker.ReleaseTagsFromAtom(xml));
    }


    [Fact]
    public void OversizedWindowsAssetIsRejectedBeforeDownload()
    {
        var json = ReleaseJson("windows-v0.3.0").Replace("123456", (UpdateChecker.MaximumAssetBytes + 1).ToString());
        var result = UpdateChecker.ParseLatestRelease(json, new Version(0, 2, 0, 0));
        Assert.Equal(UpdateCheckStatus.NoWindowsAsset, result.Status);
    }

    [Fact]
    public void SameOrOlderReleaseIsUpToDate()
    {
        Assert.Equal(UpdateCheckStatus.UpToDate, UpdateChecker.ParseLatestRelease(ReleaseJson("v0.2.1"), new Version(0, 2, 1, 0)).Status);
        Assert.Equal(UpdateCheckStatus.UpToDate, UpdateChecker.ParseLatestRelease(ReleaseJson("v0.2.0"), new Version(0, 2, 1, 0)).Status);
    }

    [Fact]
    public void MissingWindowsZipIsDistinct()
    {
        var result = UpdateChecker.ParseLatestRelease(ReleaseJson("v0.2.1", assetName: "source.zip"), new Version(0, 1, 0, 0));
        Assert.Equal(UpdateCheckStatus.NoWindowsAsset, result.Status);
        Assert.Null(result.Release);
    }

    [Fact]
    public void DraftAndPrereleaseAreNotStableUpdates()
    {
        Assert.Equal(UpdateCheckStatus.NoRelease, UpdateChecker.ParseLatestRelease(ReleaseJson("v0.2.1", draft: true), new Version(0, 1, 0, 0)).Status);
        Assert.Equal(UpdateCheckStatus.NoRelease, UpdateChecker.ParseLatestRelease(ReleaseJson("v0.2.1", prerelease: true), new Version(0, 1, 0, 0)).Status);
    }

    [Fact]
    public void GitHubReleasePagePrereleaseLabelIsDetected()
    {
        Assert.True(UpdateChecker.HtmlIndicatesPrerelease("""<span class="Label">Pre-release</span>"""));
        Assert.False(UpdateChecker.HtmlIndicatesPrerelease("""<span class="Label">Latest</span>"""));
    }

    [Fact]
    public void VersionParserAcceptsReleasePrefixesAndPadsMissingParts()
    {
        Assert.True(UpdateChecker.TryParseVersion("windows-v0.2", out var version));
        Assert.Equal(new Version(0, 2, 0, 0), version);
        Assert.True(UpdateChecker.TryParseVersion("release-2026.12.10.3", out version));
        Assert.Equal(new Version(2026, 12, 10, 3), version);
        Assert.False(UpdateChecker.TryParseVersion("windows-latest", out _));
        Assert.False(UpdateChecker.TryParseVersion("v999999999999.1", out _));
    }
    [Fact]
    public void UpdateSettingsDefaultToManualInstallAndSurviveOldJson()
    {
        var settings = new AppSettings();
        Assert.True(settings.AutomaticUpdates);
        Assert.False(settings.AutomaticallyInstallUpdates);
        var old = System.Text.Json.JsonSerializer.Deserialize<AppSettings>("{}");
        Assert.NotNull(old);
        Assert.True(old!.AutomaticUpdates);
        Assert.False(old.AutomaticallyInstallUpdates);
        var saved = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(System.Text.Json.JsonSerializer.Serialize(settings with { AutomaticUpdates = false, AutomaticallyInstallUpdates = true }));
        Assert.False(saved!.AutomaticUpdates);
        Assert.True(saved.AutomaticallyInstallUpdates);
    }

}
