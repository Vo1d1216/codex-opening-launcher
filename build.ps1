[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

$sourceDir = Join-Path $root '启动器源码'
$launcherDir = Join-Path $root 'launcher'
$manifest = Join-Path $sourceDir 'app.manifest'
$icon = Join-Path $launcherDir 'codex.ico'
$output = Join-Path $launcherDir 'CodexOpening.exe'

foreach ($path in @($sourceDir, $launcherDir, $manifest, $icon)) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Missing required path: $path"
    }
}

$frameworkRoot = if (Test-Path -LiteralPath 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe') {
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
} elseif (Test-Path -LiteralPath 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe') {
    'C:\Windows\Microsoft.NET\Framework\v4.0.30319'
} else {
    throw '未找到 .NET Framework 4.x 的 csc.exe。请在 Windows 10/11 上运行此脚本。'
}

$csc = Join-Path $frameworkRoot 'csc.exe'
$wpf = Join-Path $frameworkRoot 'WPF'
$refs = @(
    (Join-Path $wpf 'PresentationFramework.dll'),
    (Join-Path $wpf 'PresentationCore.dll'),
    (Join-Path $wpf 'WindowsBase.dll'),
    (Join-Path $frameworkRoot 'System.Xaml.dll'),
    (Join-Path $frameworkRoot 'System.dll'),
    (Join-Path $frameworkRoot 'System.Core.dll')
)

foreach ($ref in $refs) {
    if (-not (Test-Path -LiteralPath $ref)) {
        throw "Missing compiler reference: $ref"
    }
}

$sources = Get-ChildItem -LiteralPath $sourceDir -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName
if (-not $sources) {
    throw "No C# source files found in: $sourceDir"
}

$compilerArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    "/out:$output",
    "/win32icon:$icon",
    "/win32manifest:$manifest"
)

foreach ($ref in $refs) {
    $compilerArgs += "/r:$ref"
}
$compilerArgs += $sources

Write-Host '编译 CodexOpening.exe ...'
& $csc @compilerArgs
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，csc 退出码: $LASTEXITCODE"
}

Get-Item -LiteralPath $output | Select-Object FullName, Length, LastWriteTime