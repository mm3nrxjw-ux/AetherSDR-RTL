Add-Type -AssemblyName System.Drawing

$outDir = Join-Path $PSScriptRoot '..\src\AetherSdr.App\Assets'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $scale = $size / 256.0
    $g.ScaleTransform($scale, $scale)

    $bgPath = New-RoundedRectPath 8 8 240 240 52
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)),
        (New-Object System.Drawing.PointF(256, 256)),
        [System.Drawing.Color]::FromArgb(255, 20, 62, 86),
        [System.Drawing.Color]::FromArgb(255, 6, 15, 28))
    $g.FillPath($bgBrush, $bgPath)

    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 58, 142, 168), 8)
    $borderPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($borderPen, $bgPath)

    $glowBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 40)),
        (New-Object System.Drawing.PointF(0, 220)),
        [System.Drawing.Color]::FromArgb(70, 77, 232, 255),
        [System.Drawing.Color]::FromArgb(0, 77, 232, 255))
    $g.FillEllipse($glowBrush, 28, 44, 200, 168)

    $wave = New-Object System.Drawing.Drawing2D.GraphicsPath
    $points = @(
        (New-Object System.Drawing.PointF(36, 150)),
        (New-Object System.Drawing.PointF(66, 150)),
        (New-Object System.Drawing.PointF(88, 92)),
        (New-Object System.Drawing.PointF(112, 190)),
        (New-Object System.Drawing.PointF(140, 62)),
        (New-Object System.Drawing.PointF(166, 168)),
        (New-Object System.Drawing.PointF(186, 122)),
        (New-Object System.Drawing.PointF(220, 122))
    )
    $wave.AddLines($points)

    $wavePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 77, 232, 255), 15)
    $wavePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $wavePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $wavePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawPath($wavePen, $wave)

    $peakBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 180, 84))
    $g.FillEllipse($peakBrush, 128, 50, 24, 24)
    $peakRing = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 255, 226, 180), 4)
    $g.DrawEllipse($peakRing, 128, 50, 24, 24)

    $g.Dispose()
    return $bmp
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngs = @()
foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,@($size, $ms.ToArray())
    if ($size -eq 256) {
        $bmp.Save((Join-Path $outDir 'aether-256.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    }
    $bmp.Dispose()
    $ms.Dispose()
}

$icoPath = Join-Path $outDir 'aether.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$pngs.Count)
$offset = 6 + 16 * $pngs.Count
foreach ($entry in $pngs) {
    $size = $entry[0]
    $bytes = $entry[1]
    $bw.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
    $bw.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$bytes.Length)
    $bw.Write([uint32]$offset)
    $offset += $bytes.Length
}
foreach ($entry in $pngs) {
    $bw.Write($entry[1])
}
$bw.Flush()
$bw.Dispose()
$fs.Dispose()
Write-Output "Wrote $icoPath ($((Get-Item $icoPath).Length) bytes)"
