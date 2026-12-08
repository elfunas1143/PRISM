# Verificación real del modo consola con el portable: oculta la barra de tareas de este equipo durante unos segundos.
# 1) Cierre normal: la barra vuelve. 2) Cierre forzado (como un fallo): el vigilante la restaura.
# 3) Barra oculta con el marcador y sin vigilante: el siguiente inicio la restaura. También comprueba que una barra
# que reaparece durante el modo consola (como al reiniciar Explorer) se vuelve a ocultar. No forma parte de Test.ps1.
param([Parameter(Mandatory)][string]$Portable)
. "$PSScriptRoot/Common.ps1"
Add-Type -Namespace ProjectLauncherLive -Name Taskbar -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string className, string windowName);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
'@
$taskbar = [ProjectLauncherLive.Taskbar]::FindWindow('Shell_TrayWnd', $null)
if ($taskbar -eq [IntPtr]::Zero) { throw 'Este equipo no tiene barra de tareas visible (Shell_TrayWnd).' }
function Test-Visible { [ProjectLauncherLive.Taskbar]::IsWindowVisible($taskbar) }
function Wait-Until([scriptblock]$Condition, [int]$Seconds) {
    $limit = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $limit) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 200 }
    return (& $Condition)
}
$oldDataPath = $env:PROJECT_LAUNCHER_DATA
$env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ("console-live-" + [Guid]::NewGuid().ToString('N'))
$marker = Join-Path $env:PROJECT_LAUNCHER_DATA 'console\taskbar-hidden'
$results = @()
try {
    if (!(Test-Visible)) { throw 'La barra de tareas ya estaba oculta antes de empezar.' }

    # 1) Cierre normal.
    $process = Start-Process $Portable -ArgumentList @('--', '--console') -PassThru
    if (!(Wait-Until { -not (Test-Visible) } 30)) { throw 'El modo consola no ocultó la barra de tareas.' }
    if (!(Test-Path $marker)) { throw 'El modo consola no registró el marcador.' }
    $results += 'LIVE OK: el modo consola oculta la barra de tareas'
    # Una barra que reaparece (como al reiniciar Explorer) se vuelve a ocultar.
    [void][ProjectLauncherLive.Taskbar]::ShowWindow($taskbar, 8)
    if (!(Wait-Until { -not (Test-Visible) } 10)) { throw 'La barra que reapareció no se volvió a ocultar.' }
    $results += 'LIVE OK: una barra que reaparece se vuelve a ocultar'
    [void]$process.CloseMainWindow()
    if (!$process.WaitForExit(30000)) { $process.Kill(); throw 'El launcher no se cerró.' }
    if (!(Wait-Until { Test-Visible } 10)) { throw 'La barra no volvió al cerrar el launcher.' }
    if (Test-Path $marker) { throw 'El marcador quedó tras un cierre normal.' }
    $results += 'LIVE OK: al cerrar el launcher la barra vuelve'

    # 2) Cierre forzado: el vigilante la restaura.
    $process = Start-Process $Portable -ArgumentList @('--', '--console') -PassThru
    if (!(Wait-Until { -not (Test-Visible) } 30)) { throw 'El modo consola no ocultó la barra la segunda vez.' }
    Start-Sleep -Seconds 2
    Stop-Process -Id $process.Id -Force
    if (!(Wait-Until { Test-Visible } 15)) { throw 'El vigilante no restauró la barra tras el cierre forzado.' }
    if (!(Wait-Until { -not (Test-Path $marker) } 5)) { throw 'El vigilante no borró el marcador.' }
    $results += 'LIVE OK: si el launcher muere, el vigilante restaura la barra'

    # 3) Sin vigilante: el siguiente inicio la restaura.
    New-Item -ItemType Directory -Force (Split-Path $marker) | Out-Null
    Set-Content -LiteralPath $marker -Value 'live'
    [void][ProjectLauncherLive.Taskbar]::ShowWindow($taskbar, 0)
    $process = Start-Process $Portable -PassThru
    if (!(Wait-Until { Test-Visible } 30)) { throw 'El inicio no restauró la barra que quedó oculta.' }
    $results += 'LIVE OK: el siguiente inicio restaura una barra que quedó oculta'
    [void]$process.CloseMainWindow()
    if (!$process.WaitForExit(30000)) { $process.Kill() }
    $results
    Write-Host 'Verificación real del modo consola correcta.'
}
finally {
    [void][ProjectLauncherLive.Taskbar]::ShowWindow($taskbar, 8)
    Get-Process -Name ProjectLauncher -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Resolve-Path $Portable).Path } | Stop-Process -Force
    $env:PROJECT_LAUNCHER_DATA = $oldDataPath
}
