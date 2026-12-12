param([switch]$ExportTemplates, [switch]$Installer)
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

if ($Installer) {
    # Inno Setup 6.7.4 (compilador del instalador): versión oficial de GitHub, SHA-256 fijado y firma Authenticode
    # válida. Se instala en modo portable dentro de .tools, sin administrador ni entradas en el registro.
    $isccFolder = Join-Path $ToolRoot 'innosetup'
    if (Test-Path -LiteralPath (Join-Path $isccFolder 'ISCC.exe') -PathType Leaf) { return }
    $setup = Join-Path $ToolRoot 'innosetup-6.7.4.exe'
    $issHash = 'A549929319F9120716677C685535CA4671E4B937B5FDC87E2585F32D8EB30E8C'
    if (!(Test-Path -LiteralPath $setup) -or (Get-FileHash $setup -Algorithm SHA256).Hash -ne $issHash) {
        Invoke-Checked curl.exe @('--fail', '--location', '--retry', '2', '--silent', '--show-error', '--output', "$setup.part",
            'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe')
        if ((Get-FileHash "$setup.part" -Algorithm SHA256).Hash -ne $issHash) { throw 'Suma de verificación incorrecta para Inno Setup.' }
        Move-Item -LiteralPath "$setup.part" -Destination $setup -Force
    }
    $signature = Get-AuthenticodeSignature -LiteralPath $setup
    if ($signature.Status -ne 'Valid') { throw "La firma de Inno Setup no es válida ($($signature.Status))." }
    $process = Start-Process $setup -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', '/PORTABLE=1', '/NOICONS', "/DIR=`"$isccFolder`"") -PassThru -Wait
    if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath (Join-Path $isccFolder 'ISCC.exe'))) { throw "No se pudo instalar Inno Setup (código $($process.ExitCode))." }
    return
}

$sdkHash = '330ddd2665b43cd2e428216a0d8ea1ac7bb19b5434fdc530e62010dc3b52823a620bf95489d628e1ed6f5122401793ee4887cca4a019122361a1231497f632ee'
Install-Archive 'dotnet-10.0.404' 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.404/dotnet-sdk-10.0.404-win-x64.zip' $sdkHash SHA512 (Join-Path $ToolRoot 'dotnet') $Dotnet
$godotHash = 'b541d52f0da14d4e568d1bea2a60f3d3d35fd3598d9ccf18c831ba5b276dadf6'
Install-Archive "godot-$GodotVersion" "$godotRelease/$GodotFolder.zip" $godotHash SHA256 (Join-Path $ToolRoot 'godot') $Godot

Push-Location $ProjectRoot
try { Invoke-Checked $Dotnet @('--version') }
finally { Pop-Location }
Invoke-Checked $Godot @('--version')
