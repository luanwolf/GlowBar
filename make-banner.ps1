# Gera assets/banner.png do README: ícone do app, nome e uma linha sobre o que ele faz.
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$w = 1040; $h = 300
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.InterpolationMode = 'HighQualityBicubic'

function Col([string]$hex, [int]$a = 255) { [System.Drawing.Color]::FromArgb($a, [System.Drawing.ColorTranslator]::FromHtml($hex)) }
function Round([float]$x, [float]$y, [float]$cw, [float]$ch, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath; $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $cw - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $cw - $d, $y + $ch - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $ch - $d, $d, $d, 90, 90)
    $p.CloseFigure(); $p
}

# fundo escuro com um brilho azul-violeta atrás do ícone, cantos arredondados
$card = Round 0 0 $w $h 28
$g.FillPath((New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point $w, $h), (Col '#1A242B'), (Col '#10161C')), $card)
$glow = New-Object System.Drawing.Drawing2D.GraphicsPath; $glow.AddEllipse(-60, -90, 460, 480)
$pb = New-Object System.Drawing.Drawing2D.PathGradientBrush $glow
$pb.CenterColor = Col '#5A6CF5' 95; $pb.SurroundColors = @((Col '#5A6CF5' 0))
$g.SetClip($card); $g.FillPath($pb, $glow); $g.ResetClip()

# o .ico em 256 px vem em PNG e o System.Drawing cai para um tamanho menor: desenha direto pelo gerador do ícone
$tmp = Join-Path ([IO.Path]::GetTempPath()) 'glowbar-icon256.png'
& (Join-Path $PSScriptRoot 'make-icon.ps1') -Preview $tmp | Out-Null
$iconImg = [System.Drawing.Image]::FromFile($tmp)
$g.DrawImage($iconImg, 54, 50, 200, 200)
$iconImg.Dispose(); Remove-Item $tmp

$title = New-Object System.Drawing.Font 'Segoe UI Variable Display Semibold', 54
$sub = New-Object System.Drawing.Font 'Segoe UI Variable Text', 17
$g.DrawString('GlowBar', $title, (New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)), 290, 70)
$g.DrawString("Avisos de teclado, volume, brilho e modo avião`nno estilo do Windows 11 e um mini player na barra de tarefas", $sub, (New-Object System.Drawing.SolidBrush (Col '#B8C7D1')), 296, 160)

$dir = Join-Path $PSScriptRoot 'assets'; New-Item -ItemType Directory -Force $dir | Out-Null
$bmp.Save((Join-Path $dir 'banner.png'), [System.Drawing.Imaging.ImageFormat]::Png)
"ok: assets\banner.png"
