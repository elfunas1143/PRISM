param([Parameter(Mandatory)][string]$Source)
# Copia la carpeta de datos de un portable (por ejemplo build/portable-xxxx/data) a la carpeta persistente user-data del
# repositorio (R1). La base de datos se copia con la copia en línea de SQLite y se comprueba su integridad; el resto de
# archivos se comprueba por SHA-256. El origen no se modifica ni se borra, y si user-data ya tiene una biblioteca la
# migración se rechaza para no sustituir datos más recientes. Ver docs/redesign/R1.md, «Datos del usuario».
. "$PSScriptRoot/Common.ps1"
$sourcePath = (Resolve-Path -LiteralPath $Source).Path
if (!(Test-Path -LiteralPath (Join-Path $sourcePath 'launcher.sqlite'))) { throw "La carpeta $sourcePath no contiene launcher.sqlite." }
$running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -eq 'ProjectLauncher' }
if ($running) { throw 'Project Launcher está abierto. Ciérralo antes de migrar; este script no cierra procesos.' }
$destination = Join-Path $ProjectRoot 'user-data'
if (Test-Path -LiteralPath (Join-Path $destination 'launcher.sqlite')) { throw "user-data ya contiene una biblioteca; no se sobrescribe." }
New-Item -ItemType Directory -Force $BuildRoot | Out-Null
$log = Join-Path $BuildRoot 'migrate-user-data.log'
$oldDataPath = $env:PROJECT_LAUNCHER_DATA
try {
    Remove-Item Env:PROJECT_LAUNCHER_DATA -ErrorAction SilentlyContinue
    & $Godot --headless --path $LauncherRoot --log-file $log -- --migrate-user-data $sourcePath
    if (!(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_MIGRATION_OK' -Quiet)) {
        throw "La migración no se completó; revisa $log. El origen no se ha modificado."
    }
    Get-Content -LiteralPath $log | Select-String -SimpleMatch 'Migrated'
    Write-Output $destination
}
finally { $env:PROJECT_LAUNCHER_DATA = $oldDataPath }
