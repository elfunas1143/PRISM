param(
    [string]$Output = '',
    [int]$Width = 1920,
    [int]$Height = 1080,
    [switch]$BackgroundBlendOnly,
    [switch]$EditingChangesOnly,
    [switch]$WidgetImagesOnly,
    [switch]$WidgetClocksOnly,
    [switch]$DigitalDesignsOnly,
    [switch]$WidgetScrollOnly,
    [switch]$AnalogClocksOnly,
    [switch]$ClockThemesOnly,
    [switch]$ClockCharactersOnly,
    [switch]$PlayTimeOnly,
    [switch]$PlayTimeEditorOnly,
    [switch]$WidgetSelectionOnly,
    [switch]$TitleAndSelectionOnly,
    [switch]$PresentationRowOnly,
    [switch]$CaseOptionOnly,
    [switch]$WidgetPlacementOnly,
    [switch]$PanelAndScrollingOnly,
    [switch]$LibraryVisibilityOnly,
    [switch]$WidgetDesignsOnly,
    [switch]$LayoutsOnly,
    [switch]$BarsOnly,
    [switch]$MusicOnly,
    [switch]$ColoursOnly,
    [switch]$CustomizeOnly,
    [switch]$WindowsOnly,
    [switch]$EditWindowsOnly,
    [switch]$MenuOnly
)
# R3: capturas de la Cuadrícula con una biblioteca de prueba aislada y juegos reconocibles.
# El arte promocional público de Steam (cabecera, héroe, logotipo y cápsula) se descarga una vez a
# build/grid-gallery-art (fuera de Git). Nunca se usa ni se modifica user-data: el launcher trabaja en una carpeta
# desechable build/grid-gallery-*, y el modo --grid-gallery se niega a ejecutarse con otra carpeta de datos.
. "$PSScriptRoot/Common.ps1"
& "$PSScriptRoot/Build.ps1"
if (!$Output) { $Output = Join-Path $ProjectRoot 'build/screenshots/grid' }
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
New-Item -ItemType Directory -Force $Output | Out-Null
$art = Join-Path $BuildRoot 'grid-gallery-art'
New-Item -ItemType Directory -Force $art | Out-Null

# App de Steam => título visible. Solo se descargan imágenes públicas de la tienda.
$games = [ordered]@{
    '1145360' = 'Hades'; '367520' = 'Hollow Knight'; '413150' = 'Stardew Valley'; '504230' = 'Celeste'
    '1091500' = 'Cyberpunk 2077'; '292030' = 'The Witcher 3: Wild Hunt'; '1245620' = 'ELDEN RING'; '620' = 'Portal 2'
    '1174180' = 'Red Dead Redemption 2'; '1086940' = "Baldur's Gate 3"; '489830' = 'The Elder Scrolls V: Skyrim Special Edition'
    '105600' = 'Terraria'; '1794680' = 'Vampire Survivors'; '646570' = 'Slay the Spire'; '268910' = 'Cuphead'
    '588650' = 'Dead Cells'; '753640' = 'Outer Wilds'; '1868140' = 'DAVE THE DIVER'; '990080' = 'Hogwarts Legacy'
    '1593500' = 'God of War'; '2050650' = 'Resident Evil 4'; '374320' = 'DARK SOULS III'; '814380' = 'Sekiro: Shadows Die Twice'
    '548430' = 'Deep Rock Galactic'; '892970' = 'Valheim'; '252950' = 'Rocket League'; '2379780' = 'Balatro'
    '400' = 'Portal'; '220' = 'Half-Life 2'; '1817070' = "Marvel's Spider-Man Remastered"
}
$files = @{ 'header.jpg' = 'header.jpg'; 'library_hero.jpg' = 'hero.jpg'; 'logo.png' = 'logo.png'; 'library_600x900.jpg' = 'capsule.jpg' }
$ProgressPreference = 'SilentlyContinue'
$artIds = if (!$PlayTimeOnly -and !$PlayTimeEditorOnly -and !$WidgetImagesOnly -and !$WidgetClocksOnly -and !$DigitalDesignsOnly -and !$WidgetScrollOnly -and !$AnalogClocksOnly -and !$ClockThemesOnly -and !$ClockCharactersOnly -and !$WidgetSelectionOnly -and !$TitleAndSelectionOnly -and !$PresentationRowOnly -and !$CaseOptionOnly) { $games.Keys }
foreach ($id in $artIds) {
    $folder = Join-Path $art $id
    New-Item -ItemType Directory -Force $folder | Out-Null
    Set-Content -LiteralPath (Join-Path $folder 'title.txt') -Value $games[$id] -Encoding utf8
    foreach ($remote in $files.Keys) {
        $target = Join-Path $folder $files[$remote]
        if (Test-Path -LiteralPath $target) { continue }
        foreach ($base in @("https://cdn.cloudflare.steamstatic.com/steam/apps/$id", "https://shared.cloudflare.steamstatic.com/store_item_assets/steam/apps/$id")) {
            try {
                Invoke-WebRequest -Uri "$base/$remote" -OutFile $target -UseBasicParsing -TimeoutSec 30 -UserAgent 'ProjectLauncher-dev-gallery'
                break
            } catch { Remove-Item -LiteralPath $target -ErrorAction SilentlyContinue }
        }
    }
}

$oldData = $env:PROJECT_LAUNCHER_DATA
try {
    $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ('grid-gallery-' + [Guid]::NewGuid().ToString('N'))
    $log = Join-Path $BuildRoot 'grid-gallery.log'
    $arguments = @('--path', $LauncherRoot, '--resolution', "${Width}x$Height", '--log-file', $log, '--', '--grid-gallery', $art, $Output)
    if ($BackgroundBlendOnly) { $arguments += '--grid-background-blend-only' }
    if ($EditingChangesOnly) { $arguments += '--grid-editing-changes-only' }
    if ($WidgetImagesOnly) { $arguments += '--grid-widget-images-only' }
    if ($WidgetClocksOnly) { $arguments += '--grid-widget-clocks-only' }
    if ($DigitalDesignsOnly) { $arguments += '--grid-digital-designs-only' }
    if ($WidgetScrollOnly) { $arguments += '--grid-widget-scroll-only' }
    if ($AnalogClocksOnly) { $arguments += '--grid-analog-clocks-only' }
    if ($ClockThemesOnly) { $arguments += '--grid-clock-themes-only' }
    if ($ClockCharactersOnly) { $arguments += '--grid-clock-characters-only' }
    if ($PlayTimeOnly) { $arguments += '--grid-play-time-only' }
    if ($PlayTimeEditorOnly) { $arguments += '--grid-play-time-editor-only' }
    if ($WidgetSelectionOnly) { $arguments += '--grid-widget-selection-only' }
    if ($TitleAndSelectionOnly) { $arguments += '--grid-title-and-selection-only' }
    if ($PresentationRowOnly) { $arguments += '--grid-presentation-row-only' }
    if ($CaseOptionOnly) { $arguments += '--grid-case-option-only' }
    if ($WidgetPlacementOnly) { $arguments += '--grid-widget-placement-only' }
    if ($PanelAndScrollingOnly) { $arguments += '--grid-panel-and-scrolling-only' }
    if ($LibraryVisibilityOnly) { $arguments += '--grid-library-visibility-only' }
    if ($WidgetDesignsOnly) { $arguments += '--grid-widget-designs-only' }
    if ($LayoutsOnly) { $arguments += '--grid-layouts-only' }
    if ($BarsOnly) { $arguments += '--grid-bars-only' }
    if ($MusicOnly) { $arguments += '--grid-music-only' }
    if ($ColoursOnly) { $arguments += '--grid-colours-only' }
    if ($CustomizeOnly) { $arguments += '--grid-customize-only' }
    if ($WindowsOnly) { $arguments += '--grid-windows-only'; $arguments += '--grid-windows-more' }
    if ($EditWindowsOnly) { $arguments += '--grid-windows-only'; $arguments += '--grid-windows-edit' }
    if ($MenuOnly) { $arguments += '--grid-windows-only'; $arguments += '--grid-windows-menu' }
    Invoke-Checked $Godot $arguments
    if (!(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_GALLERY_OK' -Quiet)) { throw 'No se generaron las capturas de la Cuadrícula.' }
    Write-Output "Capturas en $Output"
}
finally { $env:PROJECT_LAUNCHER_DATA = $oldData }
