# Draw the same terminal glyph as the header, at shell and window icon sizes.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$scales=16,20,24,32,40,48,64,96,128,256
$stream=[System.IO.MemoryStream]::new()
$out=[System.IO.BinaryWriter]::new($stream)
$out.Write([uint16]0);$out.Write([uint16]1);$out.Write([uint16]$scales.Count)
$offset=6+16*$scales.Count
$bytes=[System.Collections.Generic.List[byte[]]]::new()
foreach($n in $scales){
    $png=[System.IO.MemoryStream]::new()
    $bitmap=[System.Drawing.Bitmap]::new($n,$n)
    $g=[System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.ScaleTransform(($n/32),($n/32))
    $shape=[System.Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc(1,1,14,14,180,90);$shape.AddArc(17,1,14,14,270,90)
    $shape.AddArc(17,17,14,14,0,90);$shape.AddArc(1,17,14,14,90,90);$shape.CloseFigure()
    $mint=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(105,241,187))
    $p=[System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(6,40,29),2.8)
    $p.StartCap=$p.EndCap='Round'
    $g.FillPath($mint,$shape)
    $g.DrawLine($p,9,10,15,16);$g.DrawLine($p,15,16,9,22);$g.DrawLine($p,18,22,24,22)
    $bitmap.Save($png,[System.Drawing.Imaging.ImageFormat]::Png)
    $raw=$png.ToArray()
    $bytes.Add($raw)
    $out.Write([byte]($n%256));$out.Write([byte]($n%256));$out.Write([uint16]0)
    $out.Write([uint16]1);$out.Write([uint16]32);$out.Write([uint32]$raw.Length);$out.Write([uint32]$offset)
    $offset+=$raw.Length
    $p.Dispose();$mint.Dispose();$shape.Dispose();$g.Dispose();$bitmap.Dispose();$png.Dispose()
}
foreach($raw in $bytes){$out.Write($raw)}
$out.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '../src/Terminal.ico'),$stream.ToArray())
$out.Dispose();$stream.Dispose()
