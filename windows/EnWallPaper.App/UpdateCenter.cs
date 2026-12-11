using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using System.Diagnostics;
using System.Reflection;

namespace EnWallPaper.App;

public enum UpdatePhase { Idle, Checking, UpdateAvailable, Downloading, ReadyToInstall, Installing, UpToDate, NoRelease, NoWindowsAsset, Error }

public sealed record StagedUpdate(Version Version, string DirectoryPath);

/// Coordinates release checks, background download, staging and restart installation for the portable build.
/// Windows locks the running self-contained executables, so the actual file swap is performed by a small
/// PowerShell helper after this process exits; there is no reliable in-place hot swap of the running binary.
public sealed class UpdateCenter
{
    public static UpdateCenter Shared { get; } = new();

    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private int _started;

    public event Action? Changed;
    public UpdatePhase Phase { get; private set; } = UpdatePhase.Idle;
    public UpdateReleaseInfo? Release { get; private set; }
    public Version? StagedVersion { get; private set; }
    public long ProgressBytes { get; private set; }
    public long ProgressTotalBytes { get; private set; }
    public string? ErrorMessage { get; private set; }

    private UpdateCenter()
    {
        StagedVersion = FindStagedUpdate()?.Version;
        if (StagedVersion != null) Phase = UpdatePhase.ReadyToInstall;
    }

    public static string UpdateDirectory => Path.Combine(AppPaths.LocalCache, "updates");

    public static Version CurrentVersion()
    {
        var text = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return UpdateChecker.TryParseVersion(text, out var version) ? version : new Version(0, 0, 0, 0);
    }

    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0) return;
        CleanupObsoleteStagedUpdates();
        StagedVersion = FindStagedUpdate()?.Version;
        if (StagedVersion == null && Phase == UpdatePhase.ReadyToInstall) Phase = UpdatePhase.Idle;
        if (StagedVersion != null && SettingsStore.Load().AutomaticallyInstallUpdates) ScheduleAutomaticInstall();
        _ = Task.Run(AutoLoopAsync);
    }

    private async Task AutoLoopAsync()
    {
        while (true)
        {
            try
            {
                var settings = SettingsStore.Load();
                if (settings.AutomaticUpdates && DateTimeOffset.Now - settings.LastUpdateCheckAt >= TimeSpan.FromHours(24))
                    await CheckNowAsync();
            }
            catch { }
            await Task.Delay(TimeSpan.FromHours(1));
        }
    }

    public async Task CheckNowAsync()
    {
        var shouldDownload = false;
        var shouldInstall = false;
        if (!await _operationGate.WaitAsync(0)) return;
        try
        {
            ErrorMessage = null;
            SetPhase(UpdatePhase.Checking);
            try
            {
                var result = await UpdateChecker.CheckAsync(CurrentVersion());
                RecordUpdateCheck();
                Release = result.Release;
                var staged = FindStagedUpdate();
                if (result.HasUpdate && (staged == null || result.Release!.Version > staged.Version))
                {
                    SetPhase(UpdatePhase.UpdateAvailable);
                    shouldDownload = SettingsStore.Load().AutomaticUpdates;
                }
                else if (staged != null)
                {
                    StagedVersion = staged.Version;
                    SetPhase(UpdatePhase.ReadyToInstall);
                    shouldInstall = SettingsStore.Load().AutomaticallyInstallUpdates;
                }
                else
                {
                    SetPhase(result.Status == UpdateCheckStatus.NoWindowsAsset ? UpdatePhase.NoWindowsAsset : result.Status == UpdateCheckStatus.NoRelease ? UpdatePhase.NoRelease : UpdatePhase.UpToDate);
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = ex.Message;
                SetPhase(UpdatePhase.Error);
            }
        }
        finally
        {
            _operationGate.Release();
        }
        if (shouldDownload) await DownloadNowAsync();
        else if (shouldInstall) ScheduleAutomaticInstall();
    }

    public async Task DownloadNowAsync()
    {
        var release = Release;
        if (release == null) return;
        var installAutomatically = false;
        if (!await _operationGate.WaitAsync(0)) return;
        try
        {
            ErrorMessage = null;
            var existing = FindStagedUpdate();
            if (existing != null && existing.Version >= release.Version)
            {
                StagedVersion = existing.Version;
                SetPhase(UpdatePhase.ReadyToInstall);
                installAutomatically = SettingsStore.Load().AutomaticallyInstallUpdates;
                return;
            }

            // Fail before spending bandwidth when this running location can never be replaced.
            var installDirectory = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!File.Exists(Path.Combine(installDirectory, "EnWallPaper.App.exe"))) throw new InvalidOperationException(L10n.T("updateInstallFolderInvalid"));
            EnsureInstallLocationWritable(installDirectory);

            Directory.CreateDirectory(UpdateDirectory);
            ProgressBytes = 0;
            ProgressTotalBytes = release.AssetSize;
            SetPhase(UpdatePhase.Downloading);
            var versionName = release.Version.ToString();
            var zipPath = Path.Combine(UpdateDirectory, $"EnWallPaper-windows-x64-{versionName}.zip");
            var progress = new Progress<UpdateDownloadProgress>(p =>
            {
                ProgressBytes = p.ReceivedBytes;
                ProgressTotalBytes = p.TotalBytes;
                Changed?.Invoke();
            });
            await UpdateChecker.DownloadAssetAsync(release, zipPath, progress);

            // Startup discovers stage-* directories. A killed extraction must never be
            // published just because both executables happened to be early in the zip.
            var stagePath = Path.Combine(UpdateDirectory, "stage-" + versionName);
            var unpackPath = Path.Combine(UpdateDirectory, "unpacking");
            if (Directory.Exists(unpackPath)) Directory.Delete(unpackPath, true);
            Directory.CreateDirectory(unpackPath);
            try
            {
                try { UpdatePackage.ExtractWindowsPortable(zipPath, unpackPath, release.Version); }
                catch (IncompleteUpdateArchiveException ex) { throw new InvalidOperationException(L10n.T("updateArchiveIncomplete"), ex); }
                catch (WrongUpdateVersionException ex) { throw new InvalidOperationException(L10n.T("updateArchiveWrongVersion"), ex); }
                catch (UnsafeArchiveException ex) { throw new InvalidOperationException(L10n.T("updateArchiveUnsafe"), ex); }
                if (Directory.Exists(stagePath)) Directory.Delete(stagePath, true);
                Directory.Move(unpackPath, stagePath);
            }
            finally
            {
                try { if (Directory.Exists(unpackPath)) Directory.Delete(unpackPath, true); } catch { }
                try { File.Delete(zipPath); } catch { }
            }
            CleanupOldDownloads(stagePath);
            StagedVersion = release.Version;
            SetPhase(UpdatePhase.ReadyToInstall);
            installAutomatically = SettingsStore.Load().AutomaticallyInstallUpdates;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            SetPhase(UpdatePhase.Error);
        }
        finally
        {
            _operationGate.Release();
        }
        if (installAutomatically) ScheduleAutomaticInstall();
    }

    public void InstallAndRestart()
    {
        var staged = FindStagedUpdate();
        if (staged == null)
        {
            ErrorMessage = L10n.T("updateNoStaged");
            SetPhase(UpdatePhase.Error);
            return;
        }
        try
        {
            SetPhase(UpdatePhase.Installing);
            var installDirectory = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var exe = Path.Combine(installDirectory, "EnWallPaper.App.exe");
            if (!File.Exists(exe)) throw new InvalidOperationException(L10n.T("updateInstallFolderInvalid"));
            EnsureInstallLocationWritable(installDirectory);
            var script = UpdateApplyScript.Write(staged.DirectoryPath, installDirectory, UpdateDirectory, Environment.ProcessId);
            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                // The helper must not inherit the install directory as its current directory; even an otherwise-exited
                // process would keep that directory in use and make the first rename fail.
                WorkingDirectory = UpdateDirectory,
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            (Application.Current as App)?.QuitApplication();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            SetPhase(UpdatePhase.Error);
        }
    }

    public void ScheduleAutomaticInstall()
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(15));
            if (Phase == UpdatePhase.ReadyToInstall && SettingsStore.Load().AutomaticallyInstallUpdates) InstallAndRestart();
        });
    }

    private static void RecordUpdateCheck()
    {
        try
        {
            var settings = SettingsStore.Load();
            SettingsStore.Save(settings with { LastUpdateCheckAt = DateTimeOffset.Now });
        }
        catch { }
    }

    private void SetPhase(UpdatePhase phase)
    {
        Phase = phase;
        Changed?.Invoke();
    }

    public static StagedUpdate? FindStagedUpdate()
    {
        try
        {
            if (!Directory.Exists(UpdateDirectory)) return null;
            var staged = new List<StagedUpdate>();
            foreach (var directory in Directory.GetDirectories(UpdateDirectory, "stage-*"))
            {
                var suffix = Path.GetFileName(directory)["stage-".Length..];
                if (!UpdateChecker.TryParseVersion(suffix, out var version)) continue;
                if (!File.Exists(Path.Combine(directory, "EnWallPaper.App.exe")) || !File.Exists(Path.Combine(directory, "wallart.exe"))) continue;
                staged.Add(new StagedUpdate(version, directory));
            }
            return staged.Where(s => s.Version > CurrentVersion()).OrderByDescending(s => s.Version).FirstOrDefault();
        }
        catch { return null; }
    }

    private static void CleanupObsoleteStagedUpdates()
    {
        try
        {
            if (!Directory.Exists(UpdateDirectory)) return;
            foreach (var file in Directory.GetFiles(UpdateDirectory, "EnWallPaper-windows-x64-*.zip*")) File.Delete(file);
            foreach (var directory in Directory.GetDirectories(UpdateDirectory, "stage-*"))
            {
                var suffix = Path.GetFileName(directory)["stage-".Length..];
                if (UpdateChecker.TryParseVersion(suffix, out var version) && version <= CurrentVersion()) Directory.Delete(directory, true);
            }
        }
        catch { }
    }

    private static void CleanupOldDownloads(string keepStagePath)
    {
        try
        {
            foreach (var zip in Directory.GetFiles(UpdateDirectory, "EnWallPaper-windows-x64-*.zip")) File.Delete(zip);
            foreach (var directory in Directory.GetDirectories(UpdateDirectory, "stage-*"))
                if (!string.Equals(Path.GetFullPath(directory), Path.GetFullPath(keepStagePath), StringComparison.OrdinalIgnoreCase))
                    Directory.Delete(directory, true);
        }
        catch { }
    }

    /// Replacing the portable install renames its directory within the parent. Probe that exact permission before
    /// downloading/restarting rather than discovering after the old app has been moved aside.
    private static void EnsureInstallLocationWritable(string installDirectory)
    {
        var parent = Directory.GetParent(installDirectory)?.FullName;
        if (parent == null) throw new InvalidOperationException(L10n.T("updateInstallFolderNotWritable"));
        var probe = Path.Combine(parent, ".enwallpaper-write-" + Guid.NewGuid().ToString("N"));
        var renamed = probe + "-moved";
        try
        {
            Directory.CreateDirectory(probe);
            Directory.Move(probe, renamed);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(L10n.T("updateInstallFolderNotWritable"), ex);
        }
        finally
        {
            try { if (Directory.Exists(probe)) Directory.Delete(probe, true); } catch { }
            try { if (Directory.Exists(renamed)) Directory.Delete(renamed, true); } catch { }
        }
    }

}
