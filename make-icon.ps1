# Gera app.ico (16..256 px) do GlowBar: bloco azul-violeta, nota musical e uma barra que brilha embaixo.
# Tudo é desenhado numa grade de 256 e escalado para cada tamanho.
param([string]$Preview)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot 'app.ico'

function RoundPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); $p
}
function Col([string]$h, [int]$a = 255) { [System.Drawing.Color]::FromArgb($a, [System.Drawing.ColorTranslator]::FromHtml($h)) }
function Grad([float]$y1, [float]$y2, $c1, $c2) {
    New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0, $y1), (New-Object System.Drawing.PointF 0, $y2), $c1, $c2
}

function Render([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($s / 256, $s / 256)
    $small = $s -lt 32

    # sombra suave
    if (-not $small) {
        for ($i = 10; $i -ge 1; $i--) {
            $g.FillPath((New-Object System.Drawing.SolidBrush (Col '#1A1040' 8)), (RoundPath (18 - $i) (24 - $i * 0.2) (220 + 2 * $i) (220 + 2 * $i) (56 + $i)))
        }
    }
    # bloco com degradê diagonal azul -> violeta
    $tile = if ($small) { RoundPath 8 8 240 240 56 } else { RoundPath 18 16 220 220 56 }
    $tb = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 18, 16), (New-Object System.Drawing.PointF 238, 236), (Col '#3FB4FF'), (Col '#6A3DF0')
    $g.FillPath($tb, $tile)
    # brilho no alto do bloco
    if (-not $small) {
        $g.SetClip($tile)
        $g.FillEllipse((Grad 0 130 (Col '#FFFFFF' 70) (Col '#FFFFFF' 0)), -40, -90, 336, 220)
        $g.ResetClip()
        $g.DrawPath((New-Object System.Drawing.Pen (Col '#FFFFFF' 60), 3), (RoundPath 20 18 216 216 54))
    }

    # nota musical dupla (colcheias ligadas), desenhada à mão
    if ($small) { $g.TranslateTransform(128, 110); $g.ScaleTransform(1.15, 1.15); $g.TranslateTransform(-128, -110) }
    $white = [System.Drawing.Brushes]::White
    $sw = if ($small) { 16 } else { 12 }
    foreach ($h in @(@(78, 148), @(150, 132))) {
        $st = $g.Save()
        $g.TranslateTransform($h[0] + 22, $h[1] + 15); $g.RotateTransform(-22)
        $g.FillEllipse($white, -26, -17, 52, 34)
        $g.Restore($st)
        $g.FillRectangle($white, $h[0] + 44 - $sw, $h[1] - 86, $sw, 100)   # haste
    }
    $beam = New-Object System.Drawing.Drawing2D.GraphicsPath
    $beam.AddPolygon([System.Drawing.PointF[]]@((New-Object System.Drawing.PointF (122 - $sw), 58), (New-Object System.Drawing.PointF 194, 42), (New-Object System.Drawing.PointF 194, 70), (New-Object System.Drawing.PointF (122 - $sw), 86)))
    $g.FillPath($white, $beam)
    $g.ResetTransform(); $g.ScaleTransform($s / 256, $s / 256)

    # a barra que brilha, embaixo
    if (-not $small) {
        $glow = New-Object System.Drawing.Drawing2D.GraphicsPath
        $glow.AddEllipse(30, 178, 196, 56)
        $pb = New-Object System.Drawing.Drawing2D.PathGradientBrush $glow
        $pb.CenterColor = Col '#8FF3FF' 190; $pb.SurroundColors = @((Col '#8FF3FF' 0))
        $g.FillPath($pb, $glow)
    }
    $bar = if ($small) { RoundPath 44 196 168 30 15 } else { RoundPath 58 198 140 18 9 }
    $g.FillPath((Grad 196 226 (Col '#FFFFFF') (Col '#BDF6FF')), $bar)
    $g.Dispose()
    $bmp
}
if ($Preview) { (Render 256).Save($Preview); return }

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$pngs = foreach ($s in $sizes) {
    $bmp = Render $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}

# monta o .ico com as imagens PNG
$fs = [System.IO.File]::Create($out)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $d = $pngs[$i]
    $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$d.Length); $bw.Write([UInt32]$offset)
    $offset += $d.Length
}
foreach ($d in $pngs) { $bw.Write($d) }
$bw.Close()
"ok: $out"
