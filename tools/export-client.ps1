#requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet('windows', 'linux', 'macos')]
    [string] $Platform = 'windows',
    [string] $GodotPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'src'
$local = Join-Path $repoRoot 'local'
$target = @{
    windows = @{
        Preset = 'Windows Desktop'; Directory = 'windows-x64'; Output = 'Wagang.exe'
        Template = 'windows_release_x86_64.exe'; Sha256 = 'fed7ae989c04026e315df344bd195aa7268c8bef67ff296731aec431bf43a8db'
    }
    linux = @{
        Preset = 'Linux'; Directory = 'linux-x64'; Output = 'Wagang.x86_64'
        Template = 'linux_release.x86_64'; Sha256 = '82575e870daab62b0254b5f07e270f3baad502e3f86725d2a483ddbc9995ac48'
    }
    macos = @{
        Preset = 'macOS'; Directory = 'macos-arm64'; Output = 'Wagang.zip'
        Template = 'macos_release.arm64.mono.zip'; Sha256 = '56bdca61de4d7d29de676ffe8785b4e2b74d7450a3eac500fd3a3da2de980f68'
    }
}[$Platform]

if (!$GodotPath) {
    $editor = Get-Command godot -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (!$editor -and $IsWindows) {
        $editor = Get-Command 'Godot*_mono_win64_console.exe' -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    }
    if (!$editor) { throw 'Pass -GodotPath with the path to the Godot 4.7.2 .NET editor.' }
    $GodotPath = $editor.Source
}
$GodotPath = (Resolve-Path -LiteralPath $GodotPath).Path
$version = (& $GodotPath --version | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^4\.7\.2\.stable\.mono(\.|$)') {
    throw "Expected Godot 4.7.2 .NET, got '$version' from $GodotPath."
}

$templateDir = Join-Path $local 'release-tools/templates/current'
$template = Join-Path $templateDir $target.Template
if (!(Test-Path -LiteralPath $template -PathType Leaf) -or (Get-FileHash -LiteralPath $template).Hash -ne $target.Sha256) {
    New-Item -ItemType Directory -Path $templateDir -Force | Out-Null
    $download = Join-Path $templateDir ([guid]::NewGuid().ToString() + '.download')
    try {
        $url = "https://github.com/cdd1037/godot-template/releases/download/4.7.2-slim.3/$($target.Template)"
        Invoke-WebRequest -Uri $url -OutFile $download
        if ((Get-FileHash -LiteralPath $download).Hash -ne $target.Sha256) { throw "Template checksum mismatch: $url" }
        Move-Item -LiteralPath $download -Destination $template -Force
    } finally {
        if (Test-Path -LiteralPath $download) { Remove-Item -LiteralPath $download }
    }
}
if ($IsLinux -and $Platform -eq 'linux') {
    & chmod +x $template
    if ($LASTEXITCODE -ne 0) { throw 'Could not set the template executable permission.' }
}

$outputDir = Join-Path $local "export/$($target.Directory)"
$output = Join-Path $outputDir $target.Output
$logDir = Join-Path $local "logs/export/$($target.Directory)"
New-Item -ItemType Directory -Path $outputDir, $logDir -Force | Out-Null

function Invoke-Editor([string] $Step, [string[]] $EditorArgs) {
    $log = Join-Path $logDir "$Step.log"
    & $GodotPath --headless --path $project @EditorArgs 2>&1 | Tee-Object -FilePath $log | Out-Host
    if ($LASTEXITCODE -ne 0 -or (Select-String -LiteralPath $log -Pattern '^\s*(?:SCRIPT )?ERROR:' -Quiet)) {
        throw "Godot $Step failed. See $log"
    }
}

Push-Location -LiteralPath $repoRoot
try {
    Invoke-Editor 'import' @('--import')
    Invoke-Editor 'export' @('--export-release', $target.Preset, $output)
    if (!(Test-Path -LiteralPath $output -PathType Leaf)) { throw "Missing export: $output" }
    Write-Host "Exported: $output"
} finally {
    Pop-Location
}
