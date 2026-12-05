. "$PSScriptRoot/Common.ps1"
[Environment]::OSVersion.VersionString
[Runtime.InteropServices.RuntimeInformation]::OSArchitecture
Invoke-Checked git @('--version')
Push-Location $ProjectRoot
try {
    if (Test-Path -LiteralPath $Dotnet) { Invoke-Checked $Dotnet @('--info') }
    else { Write-Warning 'Ejecuta Setup.ps1 para instalar el SDK local.' }
}
finally { Pop-Location }
if (Test-Path -LiteralPath $Godot) { Invoke-Checked $Godot @('--version') }
else { Write-Warning 'Falta Godot .NET local.' }
$webview = Join-Path ${env:ProgramFiles(x86)} 'Microsoft/EdgeWebView/Application'
Get-ChildItem -LiteralPath $webview -Directory -ErrorAction SilentlyContinue |
    Where-Object Name -Match '^\d+\.' |
    ForEach-Object { "WebView2 Evergreen $($_.Name)" }
