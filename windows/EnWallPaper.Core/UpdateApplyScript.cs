namespace EnWallPaper.Core;

/// Writes the detached PowerShell helper used after the portable app exits. Keeping generation in Core lets tests run
/// the exact production script against success and rollback trees instead of trusting a vacuous happy path.
public static class UpdateApplyScript
{
    public static string Write(string stagePath, string installDirectory, string updateDirectory, int processId)
    {
        Directory.CreateDirectory(updateDirectory);
        static string Q(string value) => "'" + value.Replace("'", "''") + "'";
        var script = $$"""
$processId = {{processId}}
$source = {{Q(Path.GetFullPath(stagePath))}}
$destination = {{Q(installDirectory)}}
$backup = {{Q(installDirectory + ".backup-" + Guid.NewGuid().ToString("N"))}}
$log = {{Q(Path.Combine(updateDirectory, "apply.log"))}}
try {
    $deadline = (Get-Date).AddMinutes(2)
    while (Get-Process -Id $processId -ErrorAction SilentlyContinue) {
        if ((Get-Date) -gt $deadline) { throw "Timed out waiting for EnWallPaper to exit" }
        Start-Sleep -Milliseconds 500
    }
    Rename-Item -LiteralPath $destination -NewName (Split-Path $backup -Leaf) -ErrorAction Stop
    try {
        New-Item -ItemType Directory -Path $destination -Force -ErrorAction Stop | Out-Null
        Copy-Item -Path (Join-Path $source '*') -Destination $destination -Recurse -Force -ErrorAction Stop
        $exe = Join-Path $destination 'EnWallPaper.App.exe'
        if (!(Test-Path -LiteralPath $exe)) { throw "Updated executable is missing" }
        # A portable folder may also contain personal files. Keep the backup if the
        # new package does not account for every old path, including hidden entries.
        $extra = Get-ChildItem -LiteralPath $backup -Recurse -Force -ErrorAction Stop | Where-Object {
            $relative = $_.FullName.Substring($backup.Length + 1)
            $kind = if ($_.PSIsContainer) { 'Container' } else { 'Leaf' }
            !(Test-Path -LiteralPath (Join-Path $destination $relative) -PathType $kind)
        } | Select-Object -First 1
        Start-Process -FilePath $exe -WorkingDirectory $destination -ErrorAction Stop
        if (!$extra) { Remove-Item -LiteralPath $backup -Recurse -Force -ErrorAction SilentlyContinue }
        Remove-Item -LiteralPath $source -Recurse -Force -ErrorAction SilentlyContinue
        "$(Get-Date -Format o) update applied" | Set-Content -LiteralPath $log
    } catch {
        if (Test-Path -LiteralPath $destination) { Remove-Item -LiteralPath $destination -Recurse -Force -ErrorAction SilentlyContinue }
        if (Test-Path -LiteralPath $backup) { Rename-Item -LiteralPath $backup -NewName (Split-Path $destination -Leaf) -ErrorAction SilentlyContinue }
        throw
    }
} catch {
    $_ | Out-String | Set-Content -LiteralPath $log
}
Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
""";
        var path = Path.Combine(updateDirectory, "apply-update.ps1");
        File.WriteAllText(path, script, new System.Text.UTF8Encoding(true));
        return path;
    }
}
