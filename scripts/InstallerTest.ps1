# Prueba real del instalador (F12-08) en este equipo, por usuario y sin administrador. Instala en una carpeta de
# build, arranca el programa instalado, actualiza conservando los datos, desinstala conservándolos, y desinstala
# borrándolos con /DELETEDATA. Crea y quita de verdad los accesos del menú Inicio y la entrada de «Aplicaciones».
# No forma parte de Test.ps1.
param([string]$Setup)
. "$PSScriptRoot/Common.ps1"
if (!$Setup) { $Setup = (& "$PSScriptRoot/Installer.ps1" | Select-Object -Last 1) }
$folder = Join-Path $BuildRoot ("install-test-" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E2F5A71-4C1B-4E0B-9B57-3C8D2A51F0E4}_is1'
# Common.ps1 points APPDATA at .tools for the tools; the installer uses the real Start menu of the user.
$startMenu = [Environment]::GetFolderPath('Programs')
$results = @()
function Wait-Until([scriptblock]$Condition, [int]$Seconds) {
    $limit = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $limit) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 250 }
    return (& $Condition)
}
function Install([string]$Tasks) {
    $process = Start-Process $Setup -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', "/DIR=`"$folder`"", "/TASKS=`"$Tasks`"", '/LANG=spanish') -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "La instalación terminó con código $($process.ExitCode)." }
}
function Uninstall([string[]]$Extra = @()) {
    $uninstaller = Join-Path $folder 'unins000.exe'
    $process = Start-Process $uninstaller -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') + $Extra) -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "La desinstalación terminó con código $($process.ExitCode)." }
    # The uninstaller finishes from a temporary copy of itself; wait until the program and its entry are gone.
    if (!(Wait-Until { !(Test-Path (Join-Path $folder 'ProjectLauncher.exe')) -and !(Test-Path $uninstallKey) -and !(Test-Path $uninstaller) } 60)) {
        throw 'La desinstalación no quitó el programa.'
    }
}
function Start-Installed {
    $log = Join-Path $BuildRoot 'install-test-startup.log'
    $old = $env:PROJECT_LAUNCHER_DATA
    Remove-Item Env:PROJECT_LAUNCHER_DATA -ErrorAction SilentlyContinue
    try {
        $process = Start-Process (Join-Path $folder 'ProjectLauncher.exe') -ArgumentList ('--headless --quit-after 120 --log-file "{0}" -- --startup-smoke' -f $log) -WindowStyle Hidden -PassThru
        if (!$process.WaitForExit(60000)) { $process.Kill(); throw 'El programa instalado no terminó de arrancar.' }
        if (!(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_STARTUP_OK' -Quiet)) { throw 'El programa instalado no arrancó.' }
    }
    finally { $env:PROJECT_LAUNCHER_DATA = $old }
}
if (Test-Path $uninstallKey) { throw 'Project Launcher ya está instalado para este usuario; la prueba no lo toca.' }
try {
    Install 'console'
    foreach ($file in 'ProjectLauncher.exe', 'ProjectLauncher.pck', 'THIRD_PARTY_NOTICES.md', 'licenses\godot-engine.txt', 'licenses\LGPL-2.1.txt', 'packages\projectlauncher-official.plpack', 'unins000.exe') {
        if (!(Test-Path (Join-Path $folder $file))) { throw "Falta $file en la instalación." }
    }
    if (Get-ChildItem $folder -Filter *.log -Recurse) { throw 'La instalación copió registros de las pruebas.' }
    if (!(Wait-Until { (Test-Path -LiteralPath (Join-Path $startMenu 'Project Launcher.lnk')) -and (Test-Path -LiteralPath (Join-Path $startMenu 'Project Launcher (modo consola).lnk')) } 10)) {
        throw "Faltan los accesos del menú Inicio (hay: $((Get-ChildItem -LiteralPath $startMenu -Name) -join ', '))."
    }
    $entry = Get-ItemProperty $uninstallKey
    if ($entry.DisplayName -ne 'Project Launcher' -or !$entry.DisplayVersion) { throw 'Falta la entrada de Aplicaciones.' }
    $shell = New-Object -ComObject WScript.Shell
    if ($shell.CreateShortcut((Join-Path $startMenu 'Project Launcher (modo consola).lnk')).Arguments -ne '-- --console') { throw 'El acceso de modo consola no pasa --console.' }
    $results += "LIVE OK: instalación por usuario sin administrador, versión $($entry.DisplayVersion), con accesos y entrada de Aplicaciones"

    Start-Installed
    if (!(Test-Path (Join-Path $folder 'data\launcher.sqlite'))) { throw 'El programa instalado no creó sus datos junto al ejecutable.' }
    Set-Content -LiteralPath (Join-Path $folder 'data\marker.txt') -Value 'datos del usuario'
    $results += 'LIVE OK: el programa instalado arranca y guarda sus datos en la carpeta de instalación'

    Install ''
    if (!(Test-Path (Join-Path $folder 'data\marker.txt'))) { throw 'Actualizar borró los datos.' }
    Start-Installed
    $results += 'LIVE OK: reinstalar o actualizar conserva los datos y el programa sigue arrancando'

    Uninstall
    if (!(Test-Path (Join-Path $folder 'data\marker.txt'))) { throw 'La desinstalación silenciosa borró los datos.' }
    if ((Test-Path (Join-Path $startMenu 'Project Launcher.lnk')) -or (Test-Path (Join-Path $startMenu 'Project Launcher (modo consola).lnk'))) { throw 'Quedaron accesos en el menú Inicio.' }
    $results += 'LIVE OK: desinstalar quita programa, accesos y entrada, y conserva los datos'

    Install ''
    Uninstall @('/DELETEDATA')
    if (!(Wait-Until { !(Test-Path $folder) } 15)) { throw "Quedaron archivos tras desinstalar con /DELETEDATA: $((Get-ChildItem $folder -Recurse -Name) -join ', ')" }
    $results += 'LIVE OK: desinstalar con /DELETEDATA borra también los datos y la carpeta'
    $results
    'Verificación real del instalador correcta.'
}
finally {
    if (Test-Path (Join-Path $folder 'unins000.exe')) { Start-Process (Join-Path $folder 'unins000.exe') -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/DELETEDATA' -Wait }
}
