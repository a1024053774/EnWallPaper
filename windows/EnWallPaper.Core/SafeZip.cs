using System.IO.Compression;

namespace EnWallPaper.Core;

/// ZIP extraction guarded against traversal and symbolic-link entries. Updates are validated before installation,
/// but archive entries are interpreted before that validation can run, so unsafe paths must never reach disk.
public sealed class UnsafeArchiveException(string message) : InvalidOperationException(message);
public sealed class IncompleteUpdateArchiveException(string message) : InvalidOperationException(message);
public sealed class WrongUpdateVersionException(string message) : InvalidOperationException(message);

public static class SafeZip
{
    public static void ExtractToDirectory(string zipPath, string destinationDirectory)
    {
        var root = Path.GetFullPath(destinationDirectory);
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            var destination = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!destination.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(destination, root, StringComparison.OrdinalIgnoreCase))
                throw new UnsafeArchiveException("Archive contains an unsafe path");

            // Unix zip metadata stores the file type in the high 16 bits. A symlink entry followed by a child path is
            // another archive escape route even when the textual path itself is benign.
            var mode = (entry.ExternalAttributes >> 16) & 0xFFFF;
            if ((mode & 0xF000) == 0xA000)
                throw new UnsafeArchiveException("Archive contains a symbolic link");
        }
        archive.ExtractToDirectory(destinationDirectory);
    }
}

/// Validation specific to the portable Windows update layout. Keeping this beside SafeZip lets the synthetic-bundle
/// test exercise the real admission rules even when no newer release exists.
public static class UpdatePackage
{
    public static void ExtractWindowsPortable(string zipPath, string destinationDirectory, Version? expectedVersion = null)
    {
        SafeZip.ExtractToDirectory(zipPath, destinationDirectory);
        var appExe = Path.Combine(destinationDirectory, "EnWallPaper.App.exe");
        if (!File.Exists(appExe) || !File.Exists(Path.Combine(destinationDirectory, "wallart.exe")))
            throw new IncompleteUpdateArchiveException("Update archive is incomplete");
        if (expectedVersion == null) return;
        var fileVersion = System.Diagnostics.FileVersionInfo.GetVersionInfo(appExe).FileVersion;
        if (!TryParseFourPartVersion(fileVersion, out var actual) || !SameNumericVersion(actual, expectedVersion))
            throw new WrongUpdateVersionException("Update archive version does not match the release");
    }

    private static bool TryParseFourPartVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Split('.', StringSplitOptions.TrimEntries);
        if (parts.Length is < 2 or > 4) return false;
        var values = new int[4];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], out values[i]) || values[i] < 0) return false;
        }
        version = new Version(values[0], values[1], values[2], values[3]);
        return true;
    }

    private static bool SameNumericVersion(Version a, Version b) =>
        a.Major == b.Major && a.Minor == b.Minor &&
        Math.Max(0, a.Build) == Math.Max(0, b.Build) &&
        Math.Max(0, a.Revision) == Math.Max(0, b.Revision);
}
