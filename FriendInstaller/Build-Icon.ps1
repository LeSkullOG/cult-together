$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$images = [Collections.Generic.List[byte[]]]::new()
$sizes = @(16, 32, 48, 256)
foreach ($size in $sizes) {
    $bitmap = [Drawing.Bitmap]::new($size, $size)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.ScaleTransform($size / 256.0, $size / 256.0)
    $shape = [Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc(0, 0, 72, 72, 180, 90)
    $shape.AddArc(184, 0, 72, 72, 270, 90)
    $shape.AddArc(184, 184, 72, 72, 0, 90)
    $shape.AddArc(0, 184, 72, 72, 90, 90)
    $shape.CloseFigure()
    $brush = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(20, 31, 49))
    $white = [Drawing.Pen]::new([Drawing.Color]::White, 19)
    $mint = [Drawing.Pen]::new([Drawing.Color]::FromArgb(108, 223, 188), 19)
    $stream = [IO.MemoryStream]::new()
    try {
        $graphics.FillPath($brush, $shape)
        $graphics.DrawEllipse($white, 44, 78, 107, 100)
        $graphics.DrawEllipse($mint, 105, 78, 107, 100)
        $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
        $images.Add($stream.ToArray())
    } finally { $stream.Dispose(); $white.Dispose(); $mint.Dispose(); $brush.Dispose(); $shape.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }
}
$file = [IO.File]::Create((Join-Path $PSScriptRoot 'Setup.ico'))
$writer = [IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dimension = if ($sizes[$i] -eq 256) { 0 } else { $sizes[$i] }
        $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
        $writer.Write([byte]0); $writer.Write([byte]0); $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
        $offset += $images[$i].Length
    }
    foreach ($image in $images) { $writer.Write($image) }
} finally { $writer.Dispose(); $file.Dispose() }
