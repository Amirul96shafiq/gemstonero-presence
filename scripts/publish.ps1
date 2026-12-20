$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

dotnet test -c Release
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$publishDirectory = Join-Path $repoRoot 'dist\GemstoneRoPresence-win-x64'
$zipPath = Join-Path $repoRoot 'dist\GemstoneRoPresence-win-x64.zip'

if (Test-Path $publishDirectory) {
    Remove-Item $publishDirectory -Recurse -Force
}

if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

dotnet publish 'GemstoneRoPresence\GemstoneRoPresence.csproj' `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -o $publishDirectory

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Compress-Archive -Path (Join-Path $publishDirectory '*') -DestinationPath $zipPath
Write-Output "Published $zipPath"
