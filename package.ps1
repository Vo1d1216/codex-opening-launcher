[CmdletBinding()]
param(
    [string]$Version = '1.0.0',
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootFull = [System.IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
$launcher = Join-Path $root 'launcher'
$dist = Join-Path $root 'dist'
$tag = if ($Version.StartsWith("v")) { $Version } else { "v$Version" }
$stage = Join-Path $dist "CodexOpening-$tag"
$zip = Join-Path $dist "CodexOpening-$tag.zip"

function Assert-UnderRoot([string]$Path) {
    $full = [System.IO.Path]::GetFullPath($Path)
    if (-not $full.StartsWith($rootFull, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Unsafe path outside repository: $full"
    }
}

Assert-UnderRoot $dist
Assert-UnderRoot $stage
Assert-UnderRoot $zip

if (-not $SkipBuild) {
    & (Join-Path $root 'build.ps1')
    if ($LASTEXITCODE -ne 0) {
        throw "构建失败，退出码: $LASTEXITCODE"
    }
}

$required = @(
    (Join-Path $launcher 'CodexOpening.exe'),
    (Join-Path $launcher 'codex-opening.mp4'),
    (Join-Path $launcher 'codex.ico'),
    (Join-Path $root '使用说明.txt'),
    (Join-Path $root 'README.md'),
    (Join-Path $root 'LICENSE')
)

foreach ($path in $required) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "发布包缺少文件: $path"
    }
}

if (Test-Path -LiteralPath $stage) {
    Remove-Item -LiteralPath $stage -Recurse -Force
}
if (Test-Path -LiteralPath $zip) {
    Remove-Item -LiteralPath $zip -Force
}
New-Item -ItemType Directory -Path $stage -Force | Out-Null

Copy-Item -LiteralPath (Join-Path $launcher 'CodexOpening.exe') -Destination $stage
Copy-Item -LiteralPath (Join-Path $launcher 'codex-opening.mp4') -Destination $stage
Copy-Item -LiteralPath (Join-Path $launcher 'codex.ico') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root '使用说明.txt') -Destination (Join-Path $stage 'Instructions.txt')
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $stage

Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal -Force

$hash = Get-FileHash -LiteralPath $zip -Algorithm SHA256
Write-Host ''
Write-Host '发布包已生成:'
Get-Item -LiteralPath $zip | Select-Object FullName, Length, LastWriteTime
Write-Host ("SHA256: " + $hash.Hash)