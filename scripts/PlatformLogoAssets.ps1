param(
    # Ancho en píxeles con que Commons dibuja cada SVG: un tamaño estándar de miniatura, que Commons ya tiene generado.
    [int]$Width = 500
)
# 2026-12-17 (instrucción del usuario): los logotipos originales de las plataformas vienen incluidos en el programa y se
# ven desde el primer arranque en las placas del Librero. Este script los descarga una vez de Wikimedia Commons, con la
# misma tabla y la misma API que usa la XMB (src/ProjectLauncher.Core/PlatformLogos.cs), a src/ProjectLauncher/PlatformLogos,
# donde se incrustan en el ensamblado. Solo hace falta repetirlo si cambia la tabla. Licencias: docs/LICENSING.md.
. "$PSScriptRoot/Common.ps1"
$table = Get-Content -Raw -LiteralPath (Join-Path $ProjectRoot 'src/ProjectLauncher.Core/PlatformLogos.cs')
$output = Join-Path $LauncherRoot 'PlatformLogos'
New-Item -ItemType Directory -Force $output | Out-Null
# Godot no debe importar estas imágenes como recursos: las lee el código desde el ensamblado.
Set-Content -LiteralPath (Join-Path $output '.gdignore') -Value '' -Encoding ascii
$agent = 'ProjectLauncher/0.1 (personal desktop artwork; Wikimedia Commons)'
$entries = [regex]::Matches($table, 'new\("(File:[^"]+)",[^\[]*\["([^"]+)"')
if ($entries.Count -eq 0) { throw 'No se encontró la tabla de logotipos.' }
$failed = @()
foreach ($entry in $entries) {
    $file = $entry.Groups[1].Value
    $name = $entry.Groups[2].Value
    $target = Join-Path $output "$name.png"
    if (Test-Path -LiteralPath $target) { continue }
    $query = 'https://commons.wikimedia.org/w/api.php?action=query&format=json&formatversion=2&prop=imageinfo&iiprop=url%7Cmime' +
        "&iiurlwidth=$Width&titles=" + [uri]::EscapeDataString($file)
    # Commons limita las peticiones seguidas (429): espera y reintenta.
    $done = $false
    for ($attempt = 1; $attempt -le 4 -and !$done; $attempt++) {
    try {
        $info = Invoke-RestMethod -Uri $query -UserAgent $agent
        $address = $info.query.pages[0].imageinfo[0].thumburl
        if (!$address) { $address = $info.query.pages[0].imageinfo[0].url }
        $uri = [uri]$address
        if ($uri.Scheme -ne 'https' -or $uri.Host -notin @('upload.wikimedia.org', 'thumb.wikimedia.org')) { throw "Dirección inesperada: $address" }
        Invoke-WebRequest -Uri $uri -UserAgent $agent -OutFile $target -UseBasicParsing
        $bytes = [IO.File]::ReadAllBytes($target)
        if ($bytes.Length -lt 8 -or $bytes[0] -ne 0x89 -or $bytes[1] -ne 0x50) { Remove-Item -LiteralPath $target; throw 'No es un PNG.' }
        Write-Output "$name <- $file ($([math]::Round($bytes.Length / 1KB)) KB)"
        $done = $true
    }
    catch {
        if ($attempt -eq 4 -or "$($_.Exception.Message)" -notmatch '429') { $failed += "$name ($file): $($_.Exception.Message)"; break }
        Start-Sleep -Seconds (20 * $attempt)
    }
    }
    Start-Sleep -Seconds 3
}
if ($failed.Count -gt 0) { throw ("Logotipos no descargados:`n" + ($failed -join "`n")) }
Write-Output "Logotipos en $output"
