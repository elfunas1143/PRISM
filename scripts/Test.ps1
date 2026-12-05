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
    if ($Desktop) {
        & "$PSScriptRoot/Run.ps1" -Smoke
        $probe = Join-Path $ProjectRoot 'tools/WindowsProbe/bin/Debug/net10.0-windows/WindowsProbe.dll'
        $browserData = Join-Path $BuildRoot 'webview2-test'
        Invoke-Checked $Dotnet @($probe, $browserData)
    }
}
finally { Pop-Location }
