param([switch]$Desktop)
. "$PSScriptRoot/Common.ps1"
& "$PSScriptRoot/Build.ps1"
New-Item -ItemType Directory -Force $BuildRoot | Out-Null
Push-Location $ProjectRoot
try {
    Invoke-Checked $Dotnet @('test', 'tests/ProjectLauncher.Tests/ProjectLauncher.Tests.csproj', '--no-build', '--results-directory', $BuildRoot, '--logger', 'trx;LogFilePrefix=tests')
    $log = Join-Path $BuildRoot 'engine-test.log'
    $arguments = @('--headless', '--path', $LauncherRoot, '--quit-after', '120', '--log-file', $log, '--', '--engine-smoke')
    Invoke-Checked $Godot $arguments
    if (!(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_ENGINE_OK' -Quiet)) {
        throw 'Godot no ejecutó la comprobación C#.'
    }
    $oldDataPath = $env:PROJECT_LAUNCHER_DATA
    try {
        $env:PROJECT_LAUNCHER_DATA = Join-Path $BuildRoot ("controller-test-" + [Guid]::NewGuid().ToString('N'))
        $controllerLog = Join-Path $BuildRoot 'controller-test.log'
        Invoke-Checked $Godot @('--headless', '--path', $LauncherRoot, '--quit-after', '400', '--log-file', $controllerLog, '--', '--controller-smoke')
        if (!(Select-String -LiteralPath $controllerLog -SimpleMatch 'PROJECT_LAUNCHER_CONTROLLER_OK' -Quiet)) {
            throw 'Falló la comprobación de mando y biblioteca.'
        }
    }
    finally { $env:PROJECT_LAUNCHER_DATA = $oldDataPath }
    if ($Desktop) {
        & "$PSScriptRoot/Run.ps1" -Smoke
        $probe = Join-Path $ProjectRoot 'tools/WindowsProbe/bin/Debug/net10.0-windows/WindowsProbe.dll'
        $browserData = Join-Path $BuildRoot 'webview2-test'
        Invoke-Checked $Dotnet @($probe, $browserData)
    }
}
finally { Pop-Location }
