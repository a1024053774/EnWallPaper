using System.IO.Compression;

namespace EnWallPaper.Core;

/// ZIP extraction guarded against traversal and symbolic-link entries. Updates are validated before installation,
/// but archive entries are interpreted before that validation can run, so unsafe paths must never reach disk.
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
                throw new InvalidOperationException("Archive contains an unsafe path");

            // Unix zip metadata stores the file type in the high 16 bits. A symlink entry followed by a child path is
            // another archive escape route even when the textual path itself is benign.
            var mode = (entry.ExternalAttributes >> 16) & 0xFFFF;
            if ((mode & 0xF000) == 0xA000)
                throw new InvalidOperationException("Archive contains a symbolic link");
        }
        archive.ExtractToDirectory(destinationDirectory);
    }
}

/// Validation specific to the portable Windows update layout. Keeping this beside SafeZip lets the synthetic-bundle
/// test exercise the real admission rules even when no newer release exists.
public static class UpdatePackage
{
    public static void ExtractWindowsPortable(string zipPath, string destinationDirectory)
    {
        SafeZip.ExtractToDirectory(zipPath, destinationDirectory);
        if (!File.Exists(Path.Combine(destinationDirectory, "EnWallPaper.App.exe")) ||
            !File.Exists(Path.Combine(destinationDirectory, "wallart.exe")))
            throw new InvalidOperationException("Update archive is incomplete");
    }
}
