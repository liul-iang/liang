Add-Type -AssemblyName System.Drawing
$bitmap = New-Object System.Drawing.Bitmap 128,128
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
function New-MistBrush([string]$Color) {
    return [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($Color))
}
$outline = [Drawing.Drawing2D.GraphicsPath]::new()
$outline.AddArc(2,2,52,52,180,90)
$outline.AddArc(74,2,52,52,270,90)
$outline.AddArc(74,74,52,52,0,90)
$outline.AddArc(2,74,52,52,90,90)
$outline.CloseFigure()
$graphics.FillPath((New-MistBrush '#0B796B'),$outline)
$graphics.FillEllipse((New-MistBrush '#FDD690'),76,24,25,25)
$graphics.FillPolygon((New-MistBrush '#91DFCF'),[Drawing.Point[]]@('14,96','48,39','81,96'))
$graphics.FillPolygon((New-MistBrush '#FFFFFF'),[Drawing.Point[]]@('40,96','79,55','115,96'))
$stream = [IO.MemoryStream]::new()
$bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
$writer = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'mist.ico')))
$writer.Write([byte[]]@(0,0,1,0,1,0,128,128,0,0,1,0,32,0))
$writer.Write([int]$stream.Length)
$writer.Write([int]22)
$writer.Write($stream.ToArray())
$writer.Dispose()
$stream.Dispose()
$bitmap.Dispose()
$graphics.Dispose()
