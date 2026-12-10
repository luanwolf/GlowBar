# Gera app.ico (16..256 px) do GlowBar: uma tecla de Caps Lock ocupando o ícone todo, com a luz acesa no canto.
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

    # o ícone é a própria tecla: corpo escuro embaixo (a borda que dá altura) e a face por cima
    $m = if ($small) { 4 } else { 10 }
    $lip = if ($small) { 14 } else { 20 }
    $body = RoundPath $m $m (256 - 2 * $m) (256 - 2 * $m) 52
    $g.FillPath((Grad $m (256 - $m) (Col '#2A2F3D') (Col '#14161D')), $body)
    $fx = $m + 8; $fy = $m + 4; $fw = 256 - 2 * $fx; $fh = 256 - 2 * $m - $lip - 4
    $face = RoundPath $fx $fy $fw $fh 44
    $g.FillPath((Grad $fy ($fy + $fh) (Col '#5E6680') (Col '#3B4154')), $face)
    if (-not $small) {
        $g.DrawPath((New-Object System.Drawing.Pen (Col '#FFFFFF' 55), 3), (RoundPath ($fx + 2) ($fy + 2) ($fw - 4) ($fh - 4) 42))
    }

    # a luz do Caps Lock, acesa no canto da tecla
    $lx = $fx + $fw - 74; $ly = $fy + 26; $lw = 44; $lh = 16
    if ($small) { $lx = $fx + $fw - 84; $ly = $fy + 18; $lw = 58; $lh = 26 }
    if (-not $small) {
        $glow = New-Object System.Drawing.Drawing2D.GraphicsPath
        $glow.AddEllipse($lx - 26, $ly - 24, $lw + 52, $lh + 48)
        $pb = New-Object System.Drawing.Drawing2D.PathGradientBrush $glow
        $pb.CenterColor = Col '#5AC8FA' 150; $pb.SurroundColors = @((Col '#5AC8FA' 0))
        $g.SetClip($face); $g.FillPath($pb, $glow); $g.ResetClip()
    }
    $g.FillPath((Grad $ly ($ly + $lh) (Col '#E6FAFF') (Col '#5AC8FA')), (RoundPath $lx $ly $lw $lh ($lh / 2)))

    # seta do Caps Lock, grande, um pouco abaixo do centro
    $cx = $fx + $fw / 2; $top = $fy + $fh * 0.24; $mid = $fy + $fh * 0.58; $bot = $fy + $fh * 0.86
    $half = $fw * 0.32; $stem = $fw * 0.135
    if ($small) { $top = $fy + $fh * 0.3; $mid = $fy + $fh * 0.62; $bot = $fy + $fh * 0.9; $half = $fw * 0.36; $stem = $fw * 0.16 }
    $arrow = New-Object System.Drawing.Drawing2D.GraphicsPath
    $arrow.AddPolygon([System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF $cx, $top), (New-Object System.Drawing.PointF ($cx + $half), $mid),
        (New-Object System.Drawing.PointF ($cx + $stem), $mid), (New-Object System.Drawing.PointF ($cx + $stem), $bot),
        (New-Object System.Drawing.PointF ($cx - $stem), $bot), (New-Object System.Drawing.PointF ($cx - $stem), $mid),
        (New-Object System.Drawing.PointF ($cx - $half), $mid)))
    $g.FillPath((New-Object System.Drawing.SolidBrush (Col '#F2F5FA')), $arrow)
    $g.Dispose()
    $bmp
}if ($Preview) { (Render 256).Save($Preview); return }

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
# o mesmo ícone para a extensão do navegador
(Render 128).Save((Join-Path $PSScriptRoot 'extension\icon128.png'), [System.Drawing.Imaging.ImageFormat]::Png)
"ok: $out"
