param([switch]$Desktop, [int]$ControllerTimeoutMinutes = 30, [string]$Filter = '', [switch]$NoController)
. "$PSScriptRoot/Common.ps1"
& "$PSScriptRoot/Build.ps1"
New-Item -ItemType Directory -Force $BuildRoot | Out-Null
function Test-Controller([switch]$Windowed) {
    $oldDataPath = $env:PROJECT_LAUNCHER_DATA
    try {
        $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ("controller-test-" + [Guid]::NewGuid().ToString('N'))
        $name = if ($Windowed) { 'controller-desktop-test.log' } else { 'controller-test.log' }
        $controllerLog = Join-Path $BuildRoot $name
        $arguments = @('--path', $LauncherRoot, '--quit-after', '12000', '--log-file', $controllerLog, '--', '--controller-smoke')
        if (!$Windowed) { $arguments = @('--headless') + $arguments }
        # A watchdog (R2): a run that stops writing for good (the windowed baseline of R2 stayed 28 minutes without
        # progress, P-R2-06) ends with a clear error instead of blocking. Only this check's own Godot is stopped.
        $quoted = $arguments | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }
        $process = Start-Process -FilePath $Godot -ArgumentList $quoted -NoNewWindow -PassThru
        $null = $process.Handle
        if (!$process.WaitForExit($ControllerTimeoutMinutes * 60000)) {
            & taskkill.exe /PID $process.Id /T /F | Out-Null
            $last = if (Test-Path -LiteralPath $controllerLog) { (Get-Content -LiteralPath $controllerLog -Tail 3) -join ' | ' } else { '' }
            throw "La prueba de mando no terminó en $ControllerTimeoutMinutes minutos y se detuvo su proceso. Últimas líneas: $last"
        }
        $code = $process.ExitCode
        if (!(Select-String -LiteralPath $controllerLog -SimpleMatch 'PROJECT_LAUNCHER_CONTROLLER_OK' -Quiet)) {
            throw "Falló la comprobación de mando, ratón y biblioteca (código $code)."
        }
        if ($code -eq -1073740791) {
            # 0xC0000409 después de completar toda la prueba: el controlador gráfico AMD (amdxx64.dll) falla al cerrar
            # el proceso desde el 2026-12-07, también en el commit 9fa358a sin cambios. Ver P-R0-05 en docs/PENDING.md.
            Write-Warning "La prueba de mando terminó correctamente, pero Godot se cerró con 0xC0000409 al salir (fallo conocido del controlador gráfico)."
        } elseif ($code -ne 0) {
            throw "Godot terminó con código $code."
        }
    }
    finally { $env:PROJECT_LAUNCHER_DATA = $oldDataPath }
}
Push-Location $ProjectRoot
try {
    # -Filter (D-PLAN-03): only the .NET tests of the phase being developed, e.g. -Filter "FullyQualifiedName~Resource".
    $testArguments = @('test', 'tests/ProjectLauncher.Tests/ProjectLauncher.Tests.csproj', '--no-build', '--results-directory', $BuildRoot, '--logger', 'trx;LogFilePrefix=tests')
    # Tests against real services (Category=Live) need a connection and run apart: scripts/ProvidersLive.ps1.
    $testArguments += @('--filter', $(if ($Filter) { "($Filter)&Category!=Live" } else { 'Category!=Live' }))
    Invoke-Checked $Dotnet $testArguments
    $log = Join-Path $BuildRoot 'engine-test.log'
    $arguments = @('--headless', '--path', $LauncherRoot, '--quit-after', '120', '--log-file', $log, '--', '--engine-smoke')
    Invoke-Checked $Godot $arguments
    if (!(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_ENGINE_OK' -Quiet)) {
        throw 'Godot no ejecutó la comprobación C#.'
    }
    # -NoController: for a phase that does not touch the interface (D-PLAN-03).
    if (!$NoController) { Test-Controller }
    if ($Desktop) {
        & "$PSScriptRoot/Run.ps1" -Smoke
        Test-Controller -Windowed
        $probe = Join-Path $ProjectRoot 'tools/WindowsProbe/bin/Debug/net10.0-windows/WindowsProbe.dll'
        $browserData = Join-Path $BuildRoot 'webview2-test'
        Invoke-Checked $Dotnet @($probe, $browserData)
    }
}
finally { Pop-Location }
