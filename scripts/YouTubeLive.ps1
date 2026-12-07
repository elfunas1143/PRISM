# Verificación real contra YouTube (requiere conexión). No forma parte de Test.ps1.
# Usa música Creative Commons de Kevin MacLeod; del juego comercial solo se busca, sin importar.
param([string]$Portable = '', [switch]$Windowed)
. "$PSScriptRoot/Common.ps1"
if (!$Portable) { & "$PSScriptRoot/Build.ps1" }
New-Item -ItemType Directory -Force $BuildRoot | Out-Null
$oldDataPath = $env:PROJECT_LAUNCHER_DATA
try {
    $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ("youtube-live-" + [Guid]::NewGuid().ToString('N'))
    $suffix = if ($Portable) { 'portable' } elseif ($Windowed) { 'desktop' } else { 'headless' }
    $log = Join-Path $BuildRoot "youtube-live-$suffix.log"
    if ($Portable) {
        $arguments = @('--log-file', $log, '--', '--youtube-live-check')
        if (!$Windowed) { $arguments = @('--headless') + $arguments }
        $process = Start-Process $Portable -ArgumentList $arguments -WindowStyle Hidden -PassThru
    } else {
        $arguments = @('--path', $LauncherRoot, '--log-file', $log, '--', '--youtube-live-check')
        if (!$Windowed) { $arguments = @('--headless') + $arguments }
        $process = Start-Process $Godot -ArgumentList $arguments -WindowStyle Hidden -PassThru
    }
    if (!$process.WaitForExit(1800000)) { $process.Kill(); throw 'La verificación de YouTube superó 30 minutos.' }
    Select-String -LiteralPath $log -Pattern 'LIVE (OK|FAIL|ERROR)' | ForEach-Object { $_.Line }
    if (!(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_YOUTUBE_LIVE_OK' -Quiet)) {
        throw "Falló la verificación real de YouTube. Registro: $log"
    }
    Write-Host "Verificación real de YouTube correcta. Datos: $env:PROJECT_LAUNCHER_DATA"
}
finally { $env:PROJECT_LAUNCHER_DATA = $oldDataPath }
