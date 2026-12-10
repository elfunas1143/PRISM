# Medición de rendimiento (F12-06): crea una biblioteca sintética en una carpeta de datos desechable y mide la
# Cuadrícula, el Librero y la XMB con ventana: tiempo de apertura, tiempos de fotograma en reposo y navegando con la
# cruceta, memoria, CPU y llamadas de dibujo. Escribe build/benchmark-<juegos>.json y un resumen en la consola.
# -Portable mide el ejecutable exportado en lugar del editor. No forma parte de Test.ps1.
# R17: -Quality elige el perfil gráfico medido (Low, Medium, High o Ultra; High por defecto) y cada medición termina con
# 100 cambios de interfaz y la memoria al inicio, a los 50 y a los 100 (fugas: lo que sigue creciendo tras los 50). El informe se llama benchmark-<juegos>-<calidad>.json.
param([int[]]$Games = @(500, 5000), [string]$Portable, [string]$Resolution = '1920x1080', [ValidateSet('Low', 'Medium', 'High', 'Ultra')][string]$Quality = 'High')
. "$PSScriptRoot/Common.ps1"
if (!$Portable) { & "$PSScriptRoot/Build.ps1" }
New-Item -ItemType Directory -Force $BuildRoot | Out-Null
$oldDataPath = $env:PROJECT_LAUNCHER_DATA
try {
    foreach ($count in $Games) {
        $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ("benchmark-" + [Guid]::NewGuid().ToString('N'))
        $report = Join-Path $BuildRoot "benchmark-$count-$($Quality.ToLowerInvariant()).json"
        $log = Join-Path $BuildRoot "benchmark-$count-$($Quality.ToLowerInvariant()).log"
        Remove-Item -LiteralPath $report -ErrorAction SilentlyContinue
        $engine = @('--resolution', $Resolution, '--log-file', $log)
        $user = @('--', '--benchmark', $report, '--games', "$count", '--quality', $Quality)
        if ($Portable) { $process = Start-Process $Portable -ArgumentList ($engine + $user) -PassThru -Wait }
        else { $process = Start-Process $Godot -ArgumentList (@('--path', $LauncherRoot) + $engine + $user) -PassThru -Wait -NoNewWindow }
        if (!(Test-Path $report) -or !(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_BENCHMARK_OK' -Quiet)) {
            throw "La medición con $count juegos no terminó (código $($process.ExitCode)); ver $log."
        }
        if ($process.ExitCode -eq -1073740791) {
            Write-Warning 'La medición terminó, pero el proceso se cerró con 0xC0000409 al salir (fallo conocido del controlador gráfico).'
        }
        $data = Get-Content -Raw -LiteralPath $report | ConvertFrom-Json
        "== $($data.Games) juegos · calidad $($data.Quality) · $($data.Window) · $($data.Renderer) · $($data.Cpu)"
        "Importar juegos: $($data.Setup.import_games_ms) ms · carátulas: $($data.Setup.import_artwork_ms) ms · listar biblioteca: $($data.Setup.list_library_ms) ms"
        foreach ($interface in $data.Interfaces) {
            $idle = $interface.Phases | Where-Object Phase -eq 'idle'
            $browse = $interface.Phases | Where-Object Phase -eq 'browse'
            "{0,-6} abrir {1,7} ms · reposo {2,6} FPS (p95 {3} ms) · navegando {4,6} FPS (p95 {5} ms, peor {6} ms) · RAM {7} MB · VRAM {8} MB (texturas {11}, búferes {12}) · CPU {9} % · dibujo {10}" -f `
                $interface.Interface, $interface.OpenMs, $idle.Fps, $idle.P95Ms, $browse.Fps, $browse.P95Ms, $browse.WorstMs,
                $interface.WorkingSetMb, $interface.VideoMemoryMb, $interface.CpuPercent, $interface.DrawCalls, $interface.TextureMemoryMb, $interface.BufferMemoryMb
        }
        $s = $data.Switches
        "Cambios de interfaz (inicio -> 50 -> 100): {0} ms por cambio · objetos {1} -> {2} -> {3} · memoria estática {4} -> {5} -> {6} MB · VRAM {7} -> {8} -> {9} MB · RAM {10} -> {11} -> {12} MB" -f `
            $s.AverageChangeMs, $s.Before.Objects, $s.After50.Objects, $s.After.Objects, $s.Before.StaticMb, $s.After50.StaticMb, $s.After.StaticMb,
            $s.Before.VideoMb, $s.After50.VideoMb, $s.After.VideoMb, $s.Before.WorkingSetMb, $s.After50.WorkingSetMb, $s.After.WorkingSetMb
        Remove-Item -Recurse -Force -LiteralPath $env:PROJECT_LAUNCHER_DATA -ErrorAction SilentlyContinue
    }
}
finally { $env:PROJECT_LAUNCHER_DATA = $oldDataPath }
