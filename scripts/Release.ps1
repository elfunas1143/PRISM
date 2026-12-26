# Prepara una versión de PRISM para GitHub a partir del último portable (Package.ps1) y su instalador (Installer.ps1):
#   build\release-<versión>\PRISM-<versión>-portable.zip   el portable sin datos ni registros; también es el paquete de actualización
#   build\release-<versión>\PRISM-Setup-<versión>.exe      el instalador
#   build\release-<versión>\update-feed.json               el canal firmado que leen las copias instaladas
# La clave privada de publicación vive fuera del repositorio (por defecto Documentos\PRISM-release). Sin ella no se
# puede publicar una actualización que las copias existentes acepten: guárdala con una copia de seguridad.
# Con -Publish crea la versión v<versión> en GitHub con gh y sube los tres archivos.
param([string]$Portable, [string]$Notes = '', [switch]$Publish,
      [string]$Key = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'PRISM-release\update-signing-key.pem'))
. "$PSScriptRoot/Common.ps1"
$updates = Get-Content -Raw (Join-Path $ProjectRoot 'src/ProjectLauncher.Core/LauncherUpdates.cs')
if ($updates -notmatch 'OfficialRepository = "([^"]+)"' -or $Matches[1] -like '__*') { throw 'Falta el repositorio oficial en LauncherUpdates.OfficialRepository.' }
$repository = $Matches[1]
$source = Get-Content -Raw (Join-Path $ProjectRoot 'src/ProjectLauncher.Core/WindowsIntegration.cs')
if ($source -notmatch 'Current \{ get; \} = new\((\d+), (\d+), (\d+)\)') { throw 'No se encontró LauncherVersion.Current.' }
$version = "$($Matches[1]).$($Matches[2]).$($Matches[3])"
if (!(Test-Path -LiteralPath $Key)) { throw "No está la clave de publicación: $Key" }
if (!$Portable) {
    $Portable = Get-ChildItem -Directory (Join-Path $BuildRoot 'portable-*') | Sort-Object LastWriteTime -Descending |
        Where-Object { Test-Path (Join-Path $_.FullName 'PRISM.exe') } | Select-Object -First 1 -ExpandProperty FullName
}
if (!$Portable) { throw 'No hay un portable de PRISM; ejecuta Package.ps1.' }
if ($Publish) {
    $privateAudio = Get-ChildItem -LiteralPath $Portable -Directory -Filter 'personal-*' |
        Where-Object { $_.Name -ne 'personal-clock-art' }
    if ($privateAudio) { throw 'El portable contiene sonidos personales. Ejecuta Package.ps1 -Public.' }
}
$setup = Join-Path $BuildRoot "PRISM-Setup-$version.exe"
if (!(Test-Path -LiteralPath $setup) -or (Get-Item $setup).LastWriteTime -lt (Get-Item $Portable).LastWriteTime) {
    $setup = & "$PSScriptRoot/Installer.ps1" -Portable $Portable | Select-Object -Last 1
}
$release = Join-Path $BuildRoot "release-$version"
New-Item -ItemType Directory -Force $release | Out-Null
$zipName = "PRISM-$version-portable.zip"
$zip = Join-Path $release $zipName
$feed = Join-Path $release 'update-feed.json'
$tool = Join-Path $ProjectRoot 'tools/release/ReleaseTool.csproj'
Invoke-Checked $Dotnet @('run', '--project', $tool, '--', 'pack', $Portable, $zip)
$url = "https://github.com/$repository/releases/download/v$version/$zipName"
Invoke-Checked $Dotnet @('run', '--project', $tool, '--', 'sign', $zip, $version, $url, $Key, $feed, $Notes)
Copy-Item -LiteralPath $setup -Destination $release -Force
Write-Output "Versión $version preparada en $release (portable: $Portable)"
if ($Publish) {
    $gh = (Get-Command gh -ErrorAction SilentlyContinue).Source
    if (!$gh) { $gh = Join-Path $env:ProgramFiles 'GitHub CLI\gh.exe' }
    # Common.ps1 points APPDATA at .tools: gh keeps its sign-in in the real one.
    if (!$env:GH_CONFIG_DIR) { $env:GH_CONFIG_DIR = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'GitHub CLI' }
    $body = if ($Notes) { $Notes } else { "PRISM $version" }
    Invoke-Checked $gh @('release', 'create', "v$version", '--target', 'main', '--repo', $repository, '--title', "PRISM $version", '--notes', $body,
        $zip, (Join-Path $release (Split-Path -Leaf $setup)), $feed)
    Write-Output "Publicada: https://github.com/$repository/releases/tag/v$version"
}
