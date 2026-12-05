param([switch]$Compatibility, [switch]$Smoke, [switch]$Diagnostic)
. "$PSScriptRoot/Common.ps1"
New-Item -ItemType Directory -Force $BuildRoot | Out-Null
$log = Join-Path $BuildRoot 'launcher.log'
$launchArguments = @('--path', $LauncherRoot, '--log-file', $log)
$env:PROJECT_LAUNCHER_DATA = Join-Path $ProjectRoot 'data'
if ($Compatibility) { $launchArguments += @('--rendering-method', 'gl_compatibility') }
if ($Smoke) { $launchArguments += @('--quit-after', '120', '--', '--engine-smoke') }
elseif ($Diagnostic) { $launchArguments += @('--', '--diagnostic') }
Invoke-Checked $Godot $launchArguments
if ($Smoke -and !(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_ENGINE_OK' -Quiet)) {
    throw 'Godot no ejecutó la comprobación C# con ventana.'
}
