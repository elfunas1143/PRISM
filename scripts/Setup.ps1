param([switch]$ExportTemplates)
. "$PSScriptRoot/Common.ps1"

function Install-Archive($Name, $Url, $Hash, $Algorithm, $Destination, $ExpectedFile) {
    if (Test-Path -LiteralPath $ExpectedFile -PathType Leaf) { return }
    $archive = Join-Path $ToolRoot "$Name.zip"
    $partial = "$archive.part"
    $staging = Join-Path $ToolRoot ([Guid]::NewGuid().ToString('N'))
    if (!(Test-Path -LiteralPath $archive) -or (Get-FileHash $archive -Algorithm $Algorithm).Hash -ne $Hash) {
        Invoke-Checked curl.exe @('--fail', '--location', '--retry', '2', '--silent', '--show-error', '--output', $partial, $Url)
        if ((Get-FileHash $partial -Algorithm $Algorithm).Hash -ne $Hash) { throw "Suma de verificación incorrecta para $Name." }
        Move-Item -LiteralPath $partial -Destination $archive -Force
    }
    Expand-Archive -LiteralPath $archive -DestinationPath $staging
    if (Test-Path -LiteralPath $Destination) { throw "Existe una instalación parcial en $Destination." }
    Move-Item -LiteralPath $staging -Destination $Destination
    if (!(Test-Path -LiteralPath $ExpectedFile -PathType Leaf)) { throw "Falta el ejecutable o la plantilla de $Name." }
}

New-Item -ItemType Directory -Force $ToolRoot | Out-Null
$godotRelease = "https://github.com/godotengine/godot-builds/releases/download/$GodotVersion"
if ($ExportTemplates) {
    $templatesHash = '6436f474ee085fb0a94d3d296b9821736bdd663b6e91b2228fdf77066f1d1400'
    Install-Archive "godot-templates-$GodotVersion" "$godotRelease/Godot_v${GodotVersion}_mono_export_templates.tpz" $templatesHash SHA256 (Join-Path $ToolRoot 'templates') (Join-Path $ToolRoot 'templates/templates/windows_release_x86_64.exe')
    return
}

$sdkHash = '330ddd2665b43cd2e428216a0d8ea1ac7bb19b5434fdc530e62010dc3b52823a620bf95489d628e1ed6f5122401793ee4887cca4a019122361a1231497f632ee'
Install-Archive 'dotnet-10.0.404' 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.404/dotnet-sdk-10.0.404-win-x64.zip' $sdkHash SHA512 (Join-Path $ToolRoot 'dotnet') $Dotnet
$godotHash = '0015a6f2fab16e255919380864e8b5320017b1258c01121d5521b133dbe705f6'
Install-Archive "godot-$GodotVersion" "$godotRelease/$GodotFolder.zip" $godotHash SHA256 (Join-Path $ToolRoot 'godot') $Godot

Push-Location $ProjectRoot
try { Invoke-Checked $Dotnet @('--version') }
finally { Pop-Location }
Invoke-Checked $Godot @('--version')
