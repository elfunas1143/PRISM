. "$PSScriptRoot/Common.ps1"
& "$PSScriptRoot/Setup.ps1" -ExportTemplates
$export = Join-Path $BuildRoot "portable-$([Guid]::NewGuid().ToString('N').Substring(0, 8))"
New-Item -ItemType Directory -Force $export | Out-Null
$exe = Join-Path $export 'ProjectLauncher.exe'
Push-Location $LauncherRoot
try {
    Invoke-Checked $Godot @('--headless', '--path', $LauncherRoot, '--export-release', 'Windows Desktop', $exe, '--log-file', (Join-Path $export 'export.log'))
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Godot no generó el ejecutable.' }
    $log = Join-Path $export 'smoke.log'
    $process = Start-Process $exe -ArgumentList ('--headless --quit-after 120 --log-file "{0}" -- --engine-smoke' -f $log) -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(30000)) { $process.Kill(); throw 'El ejecutable no terminó la comprobación.' }
    if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'PROJECT_LAUNCHER_ENGINE_OK' -Quiet)) {
        throw 'El ejecutable exportado no pasó la comprobación.'
    }
    Write-Output $exe
}
finally { Pop-Location }
