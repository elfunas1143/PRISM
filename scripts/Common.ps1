$ErrorActionPreference = 'Stop'
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ToolRoot = Join-Path $ProjectRoot '.tools'
$BuildRoot = Join-Path $ProjectRoot 'build'
$Dotnet = Join-Path $ToolRoot 'dotnet/dotnet.exe'
$GodotVersion = '4.8-stable'
$GodotFolder = "Godot_v${GodotVersion}_mono_win64"
$Godot = Join-Path $ToolRoot "godot/$GodotFolder/${GodotFolder}_console.exe"
$GodotGui = Join-Path $ToolRoot "godot/$GodotFolder/$GodotFolder.exe"
$LauncherRoot = Join-Path $ProjectRoot 'src/ProjectLauncher'
$env:DOTNET_ROOT = Join-Path $ToolRoot 'dotnet'
$env:DOTNET_CLI_HOME = Join-Path $ToolRoot 'dotnet-home'
$env:NUGET_PACKAGES = Join-Path $ToolRoot 'nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:APPDATA = Join-Path $ToolRoot 'appdata'
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"

function Invoke-Checked([string]$Executable, [string[]]$Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path -Leaf $Executable) terminó con código $LASTEXITCODE." }
}

function Get-ClockArtFiles([string]$Folder) {
    # Ilustraciones personales de Joya preciosa (sustituidas el 2026-12-18).
    foreach ($name in 'biboo-abrazo.png', 'biboo-cara.png', 'pebble.png', 'biboo-escenario.png', 'biboo-playa.png', 'biboo-sigilo.png',
                      'sticker-hanya.png', 'sticker-kirakira.png', 'sticker-rockin.png', 'sticker-bonbijou.png', 'biboo-presumida.gif') {
        $file = Join-Path $Folder $name
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Falta la ilustración del reloj: $file." }
        $file
    }
}
