$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$ruta = Join-Path $PSScriptRoot 'MiTiempo\MiTiempo.ico'
$tamanos = @(16,24,32,48,64,128,256)
$writer = [IO.BinaryWriter]::new([IO.File]::Create($ruta))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$tamanos.Count)
    $offset = 6 + 16 * $tamanos.Count
    $imagenes = @()
    foreach ($n in $tamanos) {
        $bmp = [Drawing.Bitmap]::new($n,$n)
        $g = [Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.ScaleTransform($n/64.0,$n/64.0)
        $fondo = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#06665E'))
        $aro = [Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#7FE9CB'),5)
        $aguja = [Drawing.Pen]::new([Drawing.Color]::White,5)
        $aguja.StartCap = $aguja.EndCap = [Drawing.Drawing2D.LineCap]::Round
        $g.FillEllipse($fondo,0,0,64,64)
        $g.DrawEllipse($aro,8,8,48,48)
        $g.DrawLine($aguja,32,17,32,32)
        $g.DrawLine($aguja,32,32,43,39)
        $mem = [IO.MemoryStream]::new()
        $bmp.Save($mem,[Drawing.Imaging.ImageFormat]::Png)
        $data = $mem.ToArray()
        $imagenes += ,$data
        $writer.Write([byte]($n % 256))
        $writer.Write([byte]($n % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$data.Length)
        $writer.Write([uint32]$offset)
        $offset += $data.Length
        foreach($recurso in $mem,$fondo,$aro,$aguja,$g,$bmp){ $recurso.Dispose() }
    }
    foreach ($image in $imagenes) { $writer.Write([byte[]]$image) }
} finally { $writer.Dispose() }
