param(
    [Parameter(Mandatory = $true)][string]$MacOSReferenceDir,
    [Parameter(Mandatory = $true)][string]$WindowsStylesDir,
    [Parameter(Mandatory = $true)][string]$OutputDir
)

$ErrorActionPreference = "Stop"
dotnet run --project "$PSScriptRoot/EnWallPaper.Check/EnWallPaper.Check.csproj" --configuration Release -- lamp-report $MacOSReferenceDir $WindowsStylesDir $OutputDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "metrics: $OutputDir/lighting-metrics.csv"
Write-Host "pairs: $OutputDir/pairs"
