using System.Diagnostics;
using EnWallPaper.Core;

namespace EnWallPaper.Core.Tests;

public class UpdateApplyScriptTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "enwallpaper-apply-test-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        // The production helper returns immediately after Start-Process. Windows
        // can still hold the copied whoami.exe open when the assertions finish.
        var elapsed = Stopwatch.StartNew();
        while (Directory.Exists(root))
        {
            try { Directory.Delete(root, true); }
            catch (Exception ex) when ((ex is UnauthorizedAccessException or IOException) &&
                                      elapsed.Elapsed < TimeSpan.FromSeconds(10))
            {
                Thread.Sleep(100);
            }
        }
    }

    [Fact]
    public void ProductionApplyScriptKeepsUnpackagedFilesInBackup()
    {
        if (!OperatingSystem.IsWindows()) return;
        var (install, stage, updates) = MakeTree(root, validExecutable: true);
        Directory.CreateDirectory(Path.Combine(install, "personal"));
        File.WriteAllText(Path.Combine(install, "personal", "notes.txt"), "keep this");
        RunPowerShell(UpdateApplyScript.Write(stage, install, updates, int.MaxValue));
        Assert.Contains("update applied", File.ReadAllText(Path.Combine(updates, "apply.log")));
        var backup = Assert.Single(Directory.GetDirectories(root, "install.backup-*"));
        Assert.Equal("keep this", File.ReadAllText(Path.Combine(backup, "personal", "notes.txt")));
    }

    [Fact]
    public void ProductionApplyScriptInstallsValidPortableTree()
    {
        if (!OperatingSystem.IsWindows()) return;
        var (install, stage, updates) = MakeTree(root, validExecutable: true);
        var script = UpdateApplyScript.Write(stage, install, updates, int.MaxValue);
        RunPowerShell(script);
        Assert.True(File.ReadAllBytes(Path.Combine(install, "EnWallPaper.App.exe")).SequenceEqual(File.ReadAllBytes(WhoamiPath())));
        Assert.Contains("update applied", File.ReadAllText(Path.Combine(updates, "apply.log")));
        Assert.False(Directory.Exists(stage));
        Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(install)!, Path.GetFileName(install) + ".backup-*"));
    }

    [Fact]
    public void ProductionApplyScriptRestoresOldTreeWhenNewExecutableCannotStart()
    {
        if (!OperatingSystem.IsWindows()) return;
        var (install, stage, updates) = MakeTree(root, validExecutable: false);
        File.WriteAllText(Path.Combine(install, "marker.txt"), "old-installation");
        var script = UpdateApplyScript.Write(stage, install, updates, int.MaxValue);
        RunPowerShell(script);
        Assert.Equal("old-installation", File.ReadAllText(Path.Combine(install, "marker.txt")));
        Assert.Equal("old exe", File.ReadAllText(Path.Combine(install, "EnWallPaper.App.exe")));
        Assert.False(File.ReadAllText(Path.Combine(updates, "apply.log")).Contains("update applied"));
        Assert.True(Directory.Exists(stage));
    }

    private static (string Install, string Stage, string Updates) MakeTree(string root, bool validExecutable)
    {
        var install = Path.Combine(root, "install");
        var stage = Path.Combine(root, "stage-9.9.9");
        var updates = Path.Combine(root, "updates");
        Directory.CreateDirectory(install);
        Directory.CreateDirectory(stage);
        Directory.CreateDirectory(updates);
        File.WriteAllText(Path.Combine(install, "EnWallPaper.App.exe"), "old exe");
        if (validExecutable) File.Copy(WhoamiPath(), Path.Combine(stage, "EnWallPaper.App.exe"));
        else File.WriteAllText(Path.Combine(stage, "EnWallPaper.App.exe"), "not a PE executable");
        File.WriteAllText(Path.Combine(stage, "wallart.exe"), "payload");
        return (install, stage, updates);
    }

    private static string WhoamiPath() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "whoami.exe");

    private static void RunPowerShell(string script)
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"",
            UseShellExecute = false,
            CreateNoWindow = true,
        }) ?? throw new InvalidOperationException("PowerShell did not start");
        Assert.True(process.WaitForExit(20000), "update helper timed out");
    }
}
