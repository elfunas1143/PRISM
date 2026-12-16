# Compila el instalador por usuario (F12-08) a partir de una versión portable ya verificada por Package.ps1.
# Sin -Portable usa la más reciente de build\portable-*. Escribe build\ProjectLauncher-Setup-<versión>.exe.
param([string]$Portable)
. "$PSScriptRoot/Common.ps1"
& "$PSScriptRoot/Setup.ps1" -Installer
if (!$Portable) {
    $Portable = Get-ChildItem -Directory (Join-Path $BuildRoot 'portable-*') | Sort-Object LastWriteTime -Descending |
        Where-Object { Test-Path (Join-Path $_.FullName 'THIRD_PARTY_NOTICES.md') } | Select-Object -First 1 -ExpandProperty FullName
}
if (!$Portable -or !(Test-Path (Join-Path $Portable 'ProjectLauncher.exe'))) { throw 'No hay una versión portable con avisos de terceros; ejecuta Package.ps1.' }
Get-ClockArtFiles (Join-Path $Portable 'personal-clock-art') | Out-Null
$source = Get-Content -Raw (Join-Path $ProjectRoot 'src/ProjectLauncher.Core/WindowsIntegration.cs')
if ($source -notmatch 'Current \{ get; \} = new\((\d+), (\d+), (\d+)\)') { throw 'No se encontró LauncherVersion.Current.' }
$version = "$($Matches[1]).$($Matches[2]).$($Matches[3])"
$iscc = Join-Path $ToolRoot 'innosetup/ISCC.exe'
Invoke-Checked $iscc @('/Q', "/DAppVersion=$version", "/DPortable=$Portable", "/DOutputFolder=$BuildRoot", (Join-Path $ProjectRoot 'installer/ProjectLauncher.iss'))
$setup = Join-Path $BuildRoot "ProjectLauncher-Setup-$version.exe"
if (!(Test-Path -LiteralPath $setup)) { throw 'Inno Setup no generó el instalador.' }
Write-Output $setup
