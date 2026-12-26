param([switch]$Public)
. "$PSScriptRoot/Common.ps1"
$clockArtFiles = @(Get-ClockArtFiles (Join-Path $BuildRoot 'personal-clock-art'))
& "$PSScriptRoot/Setup.ps1" -ExportTemplates
$export = Join-Path $BuildRoot "portable-$([Guid]::NewGuid().ToString('N').Substring(0, 8))"
New-Item -ItemType Directory -Force $export | Out-Null
$exe = Join-Path $export 'PRISM.exe'
$oldDataPath = $env:PROJECT_LAUNCHER_DATA
$oldExportLocks = $env:PROJECT_LAUNCHER_EXPORT_LOCKS
$exportLocks = Join-Path $BuildRoot ("export-locks-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $exportLocks | Out-Null
Push-Location $LauncherRoot
try {
    $env:PROJECT_LAUNCHER_EXPORT_LOCKS = $exportLocks
    Invoke-Checked $Godot @('--headless', '--path', $LauncherRoot, '--export-release', 'Windows Desktop', $exe, '--log-file', (Join-Path $export 'export.log'))
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Godot no generó el ejecutable.' }
    $clockArtDestination = Join-Path $export 'personal-clock-art'
    New-Item -ItemType Directory -Path $clockArtDestination | Out-Null
    Copy-Item -LiteralPath $clockArtFiles -Destination $clockArtDestination
    $log = Join-Path $export 'smoke.log'
    $process = Start-Process $exe -ArgumentList ('--headless --quit-after 120 --log-file "{0}" -- --engine-smoke --check-clock-art' -f $log) -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(30000)) { $process.Kill(); throw 'El ejecutable no terminó la comprobación.' }
    if (!(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_CLOCK_ART_OK' -Quiet)) {
        throw 'El ejecutable exportado no pudo cargar los cinco PNG de los relojes.'
    }
    if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_ENGINE_OK' -Quiet)) {
        throw 'El ejecutable exportado no pasó la comprobación.'
    }
    # The official community package (CC0 models, templates, materials, decorations and widgets) is built by the
    # exported program itself and installed by the launcher on start.
    $officialLog = Join-Path $export 'official-package.log'
    $official = Join-Path $export 'packages\projectlauncher-official.plpack'
    New-Item -ItemType Directory -Force (Split-Path $official) | Out-Null
    $process = Start-Process $exe -ArgumentList ('--headless --log-file "{0}" -- --build-official-package "{1}"' -f $officialLog, $official) -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(60000)) { $process.Kill(); throw 'El paquete oficial no terminó de generarse.' }
    if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $official) -or !(Select-String -LiteralPath $officialLog -SimpleMatch 'PROJECT_LAUNCHER_OFFICIAL_PACKAGE_OK' -Quiet)) {
        throw 'No se pudo generar el paquete oficial.'
    }
    # Third-party notices and license texts go next to the program; the engine writes its own licenses.
    Copy-Item -LiteralPath (Join-Path $ProjectRoot 'THIRD_PARTY_NOTICES.md') -Destination $export
    Copy-Item -Recurse -LiteralPath (Join-Path $ProjectRoot 'licenses') -Destination $export
    if (!$Public) {
        # Local personal effects only. Never include them in a public distribution.
        $personal = Join-Path $BuildRoot 'personal-xmb'
        if (Test-Path -LiteralPath $personal -PathType Container) {
            $target = New-Item -ItemType Directory -Path (Join-Path $export 'personal-xmb')
            foreach ($effect in 'cursor.ogg', 'confirm.ogg', 'back.ogg', 'boot.wav') {
                Copy-Item -LiteralPath (Join-Path $personal $effect) -Destination $target.FullName
            }
        }
        $personalPanel = Join-Path $BuildRoot 'personal-panel'
        if (Test-Path -LiteralPath $personalPanel -PathType Container) {
            Copy-Item -Recurse -LiteralPath $personalPanel -Destination $export
        }
        foreach ($console in 'spiral', 'spectrum', 'towers', 'cube', 'plaza', 'ship', 'bubbles') {
            $personalConsole = Join-Path $BuildRoot "personal-$console"
            if (Test-Path -LiteralPath $personalConsole -PathType Container) {
                Copy-Item -Recurse -LiteralPath $personalConsole -Destination $export
            }
        }
        $personalWii = Join-Path $BuildRoot 'personal-wii'
        if (Test-Path -LiteralPath $personalWii -PathType Container) {
            Copy-Item -Recurse -LiteralPath $personalWii -Destination $export
        }
    }
    # The character avatars (catalog.json and its WebP pictures) ship next to the program, apart from the user's data,
    # so they work offline from the first start and clearing caches never removes them. The controller check below
    # opens them from here.
    Copy-Item -Recurse -LiteralPath (Join-Path $ProjectRoot 'avatars') -Destination $export
    $avatarCount = (Get-ChildItem -LiteralPath (Join-Path $export 'avatars\images') -Filter '*.webp').Count
    if (!(Test-Path -LiteralPath (Join-Path $export 'avatars\catalog.json')) -or $avatarCount -lt 290) {
        throw "Los avatares de personajes no se copiaron completos ($avatarCount imágenes)."
    }
    Copy-Item -LiteralPath (Join-Path $ProjectRoot 'docs/USER_GUIDE.md') -Destination (Join-Path $export 'GUIA_DE_USUARIO.md')
    Copy-Item -LiteralPath (Join-Path $ProjectRoot 'docs/USER_GUIDE.en.md') -Destination (Join-Path $export 'USER_GUIDE.md')
    $licensesLog = Join-Path $export 'licenses.log'
    $process = Start-Process $exe -ArgumentList ('--headless --log-file "{0}" -- --write-godot-licenses "{1}"' -f $licensesLog, (Join-Path $export 'licenses\godot-engine.txt')) -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(30000)) { $process.Kill(); throw 'Las licencias del motor no terminaron de escribirse.' }
    if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath (Join-Path $export 'licenses\godot-engine.txt') -SimpleMatch 'FreeType' -Quiet)) {
        throw 'No se pudieron escribir las licencias del motor.'
    }
    $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ("startup-test-" + [Guid]::NewGuid().ToString('N'))
    $startupLog = Join-Path $export 'startup.log'
    $process = Start-Process $exe -ArgumentList ('--headless --quit-after 120 --log-file "{0}" -- --startup-smoke' -f $startupLog) -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(30000)) { $process.Kill(); throw 'El inicio de perfiles no terminó la comprobación.' }
    if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $startupLog -SimpleMatch 'PROJECT_LAUNCHER_STARTUP_OK' -Quiet)) {
        throw 'El ejecutable exportado no pudo abrir la base de datos y el asistente.'
    }
    $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ("controller-test-" + [Guid]::NewGuid().ToString('N'))
    $controllerLog = Join-Path $export 'controller.log'
    $process = Start-Process $exe -ArgumentList ('--headless --quit-after 60000 --log-file "{0}" -- --controller-smoke' -f $controllerLog) -WindowStyle Hidden -PassThru
    # The full controller regression takes about 2 min on the exported build (115-117 s since R18); the limit only catches a hang.
    if (!$process.WaitForExit(600000)) { $process.Kill(); throw 'La comprobación del mando no terminó.' }
    $controllerPassed = Select-String -LiteralPath $controllerLog -SimpleMatch 'PROJECT_LAUNCHER_CONTROLLER_OK' -Quiet
    if ($controllerPassed -and $process.ExitCode -eq -1073740791) {
        # 0xC0000409 después de completar toda la prueba: el controlador gráfico AMD (amdxx64.dll) falla al cerrar,
        # igual que en Test.ps1. La prueba sí pasó; se avisa en lugar de ocultarlo.
        Write-Warning 'La prueba de mando del portable terminó correctamente, pero el proceso se cerró con 0xC0000409 al salir (fallo conocido del controlador gráfico).'
    }
    elseif ($process.ExitCode -ne 0 -or !$controllerPassed) {
        throw 'El ejecutable exportado no pasó la comprobación de mando y biblioteca.'
    }
    Write-Output $exe
}
finally {
    $env:PROJECT_LAUNCHER_DATA = $oldDataPath
    $env:PROJECT_LAUNCHER_EXPORT_LOCKS = $oldExportLocks
    Pop-Location
}
