#Requires -Version 7
<#
.SYNOPSIS
  icon.svg から icon.ico を作り直す。icon.svg を変えたときだけ手元で実行し、両方をコミットする。
  読めるのは、viewBox が 256×256 の <path> と、縦方向の <linearGradient> だけ。
#>
param([string]$Output = (Join-Path $PSScriptRoot 'icon.ico'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase

[xml]$svg = Get-Content (Join-Path $PSScriptRoot 'icon.svg') -Raw
$gradients = @{}
foreach ($g in $svg.svg.defs.linearGradient) {
    $brush = [Windows.Media.LinearGradientBrush]::new()
    $brush.EndPoint = [Windows.Point]::new(0, 1)
    foreach ($stop in $g.stop) {
        $color = [Windows.Media.ColorConverter]::ConvertFromString($stop.'stop-color')
        $brush.GradientStops.Add([Windows.Media.GradientStop]::new($color, [double]$stop.offset))
    }
    $gradients["url(#$($g.id))"] = $brush
}

function Get-Frame([int]$size) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size / 256, $size / 256))
    foreach ($path in $svg.svg.path) {
        $brush = $gradients[$path.fill] ?? [Windows.Media.BrushConverter]::new().ConvertFromString($path.fill)
        $dc.DrawGeometry($brush, $null, [Windows.Media.Geometry]::Parse($path.d))
    }
    $dc.Close()
    $target = [Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $target.Render($visual)
    $stream = [IO.MemoryStream]::new()
    if ($size -ge 256) {
        $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($target))
        $encoder.Save($stream)
    }
    else {
        # 小さいサイズは、古い読み込み側でも扱える 32bit BMP にする（下の行から並べ、最後に透過マスク）
        $image = [Windows.Media.Imaging.FormatConvertedBitmap]::new($target, [Windows.Media.PixelFormats]::Bgra32, $null, 0)
        $pixels = [byte[]]::new($size * $size * 4)
        $image.CopyPixels($pixels, $size * 4, 0)
        $w = [IO.BinaryWriter]::new($stream)
        $w.Write([int]40); $w.Write($size); $w.Write($size * 2)
        $w.Write([int16]1); $w.Write([int16]32)
        1..6 | ForEach-Object { $w.Write([int]0) }
        for ($y = $size - 1; $y -ge 0; $y--) { $w.Write($pixels, $y * $size * 4, $size * 4) }
        $w.Write([byte[]]::new([Math]::Ceiling($size / 32) * 4 * $size))
    }
    , $stream.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$frames = $sizes | ForEach-Object { , (Get-Frame $_) }
$file = [IO.MemoryStream]::new()
$w = [IO.BinaryWriter]::new($file)
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    # 256 は 1 バイトに入らないので 0 と書く決まり
    $byte = [byte]($sizes[$i] % 256)
    $w.Write($byte); $w.Write($byte); $w.Write([int16]0)
    $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]$frames[$i].Length); $w.Write([int]$offset)
    $offset += $frames[$i].Length
}
foreach ($frame in $frames) { $w.Write([byte[]]$frame) }
[IO.File]::WriteAllBytes($Output, $file.ToArray())
Get-Item $Output | Select-Object Name, Length
