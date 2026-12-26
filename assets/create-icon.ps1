$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$images = foreach ($size in @(16, 32, 48, 256)) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.ScaleTransform($size / 256.0, $size / 256.0)
    $background = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(15, 27, 44))
    $blue = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(80, 167, 255))
    $orange = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 164, 83))
    $pivot = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(235, 245, 255))
    $arm = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(220, 232, 244), 11)
    $arm.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $arm.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $graphics.FillEllipse($background, 4, 4, 248, 248)
    $graphics.DrawLine($arm, 106, 45, 154, 119)
    $graphics.DrawLine($arm, 154, 119, 105, 187)
    $graphics.FillEllipse($pivot, 97, 36, 18, 18)
    $graphics.FillEllipse($blue, 132, 97, 44, 44)
    $graphics.FillEllipse($orange, 88, 170, 34, 34)
    $stream = [System.IO.MemoryStream]::new()
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    ,@{ Size = $size; Data = $stream.ToArray() }
    $stream.Dispose()
    $arm.Dispose()
    $pivot.Dispose()
    $orange.Dispose()
    $blue.Dispose()
    $background.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
}

$writer = [System.IO.BinaryWriter]::new([System.IO.File]::Create((Join-Path $PSScriptRoot 'pendulum.ico')))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($image in $images) {
        $dimension = if ($image.Size -eq 256) { 0 } else { $image.Size }
        $writer.Write([byte]$dimension)
        $writer.Write([byte]$dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$image.Data.Length)
        $writer.Write([uint32]$offset)
        $offset += $image.Data.Length
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image.Data) }
}
finally {
    $writer.Dispose()
}