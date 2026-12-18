# Monta un tráiler de PRISM a partir de las capturas de docs/screenshots.
# Requiere ffmpeg (winget install Gyan.FFmpeg). Salida: build/trailer/PRISM-trailer-<idioma>.mp4
# -Music: pista de audio propia (si se omite, se genera un fondo ambiental sintético).
param(
    [ValidateSet('es', 'en')][string]$Language = 'es',
    [string]$Music = '',
    [string]$Output = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$shots = Join-Path $root 'docs\screenshots'
if (-not $Output) { $Output = Join-Path $root "build\trailer\PRISM-trailer-$Language.mp4" }

$ffmpeg = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
if (-not $ffmpeg) {
    $ffmpeg = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter ffmpeg.exe -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $ffmpeg) { throw 'No se encontró ffmpeg. Instálalo con: winget install Gyan.FFmpeg' }

$fps = 30
$xf = 0.6   # duración de cada fundido entre escenas

$t = @{
    es = @{
        intro = @('Juegos. Música. Vídeo.', 'Todo en un solo lugar.')
        grid = @('Cuadrícula', 'Tu biblioteca de un vistazo')
        shelf = @('Librero 3D', 'Tus juegos en una estantería de verdad')
        case = @('Cada caja, en 3D', 'Ábrela, gírala y saca el disco')
        xmb = @('XMB', 'Navega con el mando, como en una consola')
        turntable = @('Tu música, en vinilo', 'Un tocadiscos para tus bandas sonoras')
        avatars = @('Tu perfil, tu estilo', 'Avatares de tus sagas favoritas')
        end = 'Para Windows 10 y 11'
        boot = 'prism-boot.png'
    }
    en = @{
        intro = @('Games. Music. Video.', 'All in one place.')
        grid = @('Grid', 'Your whole library at a glance')
        shelf = @('3D Shelf', 'Your games on a real shelf')
        case = @('Every case in 3D', 'Open it, spin it, take the disc out')
        xmb = @('XMB', 'Navigate with a controller, console-style')
        turntable = @('Your music on vinyl', 'A turntable for your soundtracks')
        avatars = @('Your profile, your style', 'Avatars from your favorite series')
        end = 'For Windows 10 and 11'
        boot = 'prism-boot-en.png'
    }
}[$Language]

# Escenas: imagen, duración, zoom inicial/final, foco horizontal y vertical (0..1) inicial/final.
$scenes = @(
    @{ kind = 'intro'; dur = 3.5 }
    @{ kind = 'logo'; img = $t.boot; dur = 4.0; z = 1.00, 1.12; fx = 0.5, 0.5; fy = 0.5, 0.5 }
    @{ kind = 'feature'; key = 'grid'; img = 'grid.png'; dur = 4.5; z = 1.04, 1.18; fx = 0.3, 0.2; fy = 0.4, 0.25 }
    @{ kind = 'feature'; key = 'shelf'; img = 'shelf.png'; dur = 4.5; z = 1.00, 1.20; fx = 0.5, 0.62; fy = 0.5, 0.5 }
    @{ kind = 'feature'; key = 'case'; img = 'case.png'; dur = 4.5; z = 1.20, 1.02; fx = 0.42, 0.5; fy = 0.55, 0.5 }
    @{ kind = 'feature'; key = 'xmb'; img = 'xmb.png'; dur = 4.5; z = 1.02, 1.16; fx = 0.5, 0.75; fy = 0.4, 0.45 }
    @{ kind = 'feature'; key = 'turntable'; img = 'turntable.png'; dur = 4.5; z = 1.16, 1.03; fx = 0.55, 0.5; fy = 0.55, 0.5 }
    @{ kind = 'feature'; key = 'avatars'; img = 'avatars.png'; dur = 4.5; z = 1.22, 1.22; fx = 0.0, 1.0; fy = 0.25, 0.35 }
    @{ kind = 'end'; img = $t.boot; dur = 5.0; z = 1.14, 1.00; fx = 0.5, 0.5; fy = 0.5, 0.5 }
)

$work = Join-Path $env:TEMP "prism-trailer-$Language"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory $work | Out-Null
Copy-Item "$env:WINDIR\Fonts\segoeuib.ttf", "$env:WINDIR\Fonts\segoeuisl.ttf" $work
$utf8 = New-Object System.Text.UTF8Encoding($false)
$inv = [Globalization.CultureInfo]::InvariantCulture

function Invoke-Ff([string[]]$ffArgs) {
    Push-Location $work
    try {
        & $ffmpeg -hide_banner -loglevel error -y @ffArgs
        if ($LASTEXITCODE -ne 0) { throw "ffmpeg falló ($LASTEXITCODE)" }
    } finally { Pop-Location }
}
function F([double]$v) { $v.ToString('0.###', $inv) }

# Expresión de opacidad: aparece en [start, start+0.6] y desaparece antes del final de la escena.
function Get-Alpha([double]$start, [double]$dur) {
    "min(1,max(0,(t-$(F $start))/0.6))*min(1,max(0,($(F ($dur - 0.45))-t)/0.5))"
}
function Get-Text([string]$name, [string]$text, [string]$font, [int]$size, [string]$color, [string]$x, [string]$y, [string]$alpha) {
    [IO.File]::WriteAllText((Join-Path $work $name), $text, $utf8)
    "drawtext=fontfile=${font}:textfile=${name}:fontsize=${size}:fontcolor=${color}:x='$x':y='$y':alpha='$alpha':shadowcolor=black@0.6:shadowx=0:shadowy=3"
}

# Degradado oscuro inferior para que los textos se lean sobre cualquier captura.
Invoke-Ff @('-f', 'lavfi', '-i', 'color=black:s=1920x1080,format=rgba',
    '-vf', "geq=r=0:g=0:b=0:a='if(gt(Y,H*0.5),255*min(1,1.6*pow((Y-H*0.5)/(H*0.5),1.1)),0)'",
    '-frames:v', '1', 'grad.png')

$clips = @()
for ($i = 0; $i -lt $scenes.Count; $i++) {
    $s = $scenes[$i]
    $d = $s.dur
    $n = [int]($d * $fps)
    $clip = "clip$i.mp4"
    $filters = @()

    if ($s.kind -eq 'intro') {
        $a1 = Get-Alpha 0.3 $d; $a2 = Get-Alpha 1.1 $d
        $filters += Get-Text "t${i}a.txt" $t.intro[0] 'segoeuib.ttf' 84 'white' '(w-text_w)/2' "(h/2-110)+30*(1-$a1)" $a1
        $filters += Get-Text "t${i}b.txt" $t.intro[1] 'segoeuisl.ttf' 46 '0xB9A6FF' '(w-text_w)/2' "(h/2+10)+20*(1-$a2)" $a2
        $graph = "[0]format=yuv420p," + ($filters -join ',') + '[v]'
        [IO.File]::WriteAllText((Join-Path $work "g$i.txt"), $graph, $utf8)
        Invoke-Ff @('-f', 'lavfi', '-i', "color=0x13111C:s=1920x1080:r=${fps}:d=$(F $d)",
            '-/filter_complex', "g$i.txt", '-map', '[v]', '-c:v', 'libx264', '-crf', '16', '-preset', 'medium', '-pix_fmt', 'yuv420p', $clip)
    } else {
        Copy-Item (Join-Path $shots $s.img) (Join-Path $work "img$i.png")
        $p = "on/$($n - 1)"
        $z = "$(F $s.z[0])+($(F ($s.z[1] - $s.z[0])))*$p"
        $x = "(iw-iw/zoom)*($(F $s.fx[0])+($(F ($s.fx[1] - $s.fx[0])))*$p)"
        $y = "(ih-ih/zoom)*($(F $s.fy[0])+($(F ($s.fy[1] - $s.fy[0])))*$p)"
        # Las capturas son 16:10; se recorta a 16:9 y se amplía para que el movimiento sea suave.
        $bg = "[0]crop=1680:945:0:52,scale=3840:2160:flags=lanczos,zoompan=z='$z':x='$x':y='$y':d=${n}:s=1920x1080:fps=$fps,setsar=1"

        if ($s.kind -eq 'feature') {
            $a1 = Get-Alpha 0.5 $d; $a2 = Get-Alpha 0.75 $d
            $txt = $t[$s.key]
            $filters += "drawbox=x=96:y=ih-232:w=7:h=128:color=0x8F6CF0@0.95:t=fill:enable='between(t,0.55,$(F ($d - 0.45)))'"
            $filters += Get-Text "t${i}a.txt" $txt[0] 'segoeuib.ttf' 76 'white' "130+40*(1-$a1)" 'h-240' $a1
            $filters += Get-Text "t${i}b.txt" $txt[1] 'segoeuisl.ttf' 40 '0xD9CEFF' "130+40*(1-$a2)" 'h-150' $a2
            $graph = "$bg[bg];[bg][1]overlay=format=auto," + ($filters -join ',') + ',format=yuv420p[v]'
            $inputs = @('-i', "img$i.png", '-i', 'grad.png')
        } elseif ($s.kind -eq 'end') {
            $a1 = Get-Alpha 1.2 ($d + 1)
            $filters += Get-Text "t${i}a.txt" $t.end 'segoeuisl.ttf' 34 '0x8F86A8' '(w-text_w)/2' 'h-64' $a1
            $graph = "$bg," + ($filters -join ',') + ',format=yuv420p[v]'
            $inputs = @('-i', "img$i.png")
        } else {
            $graph = "$bg,format=yuv420p[v]"
            $inputs = @('-i', "img$i.png")
        }
        [IO.File]::WriteAllText((Join-Path $work "g$i.txt"), $graph, $utf8)
        Invoke-Ff ($inputs + @('-/filter_complex', "g$i.txt", '-map', '[v]', '-frames:v', "$n",
            '-c:v', 'libx264', '-crf', '16', '-preset', 'medium', '-pix_fmt', 'yuv420p', $clip))
    }
    $clips += $clip
    Write-Host "Escena $($i + 1)/$($scenes.Count) lista"
}

# Encadena las escenas con fundidos cruzados.
$total = ($scenes | ForEach-Object { $_.dur } | Measure-Object -Sum).Sum - $xf * ($scenes.Count - 1)
$chain = @(); $prev = '[0:v]'; $offset = 0.0
for ($i = 1; $i -lt $clips.Count; $i++) {
    $offset += $scenes[$i - 1].dur - $xf
    $label = if ($i -eq $clips.Count - 1) { '[xv]' } else { "[x$i]" }
    $chain += "$prev[${i}:v]xfade=transition=fade:duration=$(F $xf):offset=$(F $offset)$label"
    $prev = $label
}
$chain += "[xv]fade=t=in:st=0:d=0.8,fade=t=out:st=$(F ($total - 1.2)):d=1.2[v]"

$inputs = @(); foreach ($c in $clips) { $inputs += @('-i', $c) }
$ai = $clips.Count
if ($Music) {
    $inputs += @('-i', (Resolve-Path $Music).Path)
    $chain += "[${ai}:a]atrim=0:$(F $total),afade=t=in:d=1.5,afade=t=out:st=$(F ($total - 2.5)):d=2.5[a]"
} else {
    # Fondo ambiental: acorde suave con pulsación lenta y eco.
    $expr = '0.09*(sin(2*PI*110*t)+0.55*sin(2*PI*164.81*t)+0.45*sin(2*PI*220*t)*(0.6+0.4*sin(2*PI*0.25*t))+0.3*sin(2*PI*261.63*t)*(0.5+0.5*sin(2*PI*0.13*t))+0.25*sin(2*PI*329.63*t)*(0.5+0.5*sin(2*PI*0.17*t+1)))'
    $inputs += @('-f', 'lavfi', '-i', "aevalsrc='$expr':s=48000:d=$(F $total)")
    $chain += "[${ai}:a]aecho=0.8:0.6:450|900:0.25|0.15,lowpass=f=2200,afade=t=in:d=2,afade=t=out:st=$(F ($total - 3)):d=3,aformat=channel_layouts=stereo[a]"
}
[IO.File]::WriteAllText((Join-Path $work 'final.txt'), ($chain -join ";`n"), $utf8)

New-Item -ItemType Directory (Split-Path $Output) -Force | Out-Null
Invoke-Ff ($inputs + @('-/filter_complex', 'final.txt', '-map', '[v]', '-map', '[a]',
    '-c:v', 'libx264', '-crf', '18', '-preset', 'slow', '-pix_fmt', 'yuv420p', '-r', "$fps",
    '-c:a', 'aac', '-b:a', '192k', '-movflags', '+faststart', '-t', "$(F $total)", $Output))
Write-Host "Tráiler: $Output ($(F $total) s)"
