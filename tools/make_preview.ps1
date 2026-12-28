# Draws src\preview.png (512x512, original artwork, no game assets) for the Workshop item.
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'src\preview.png'

$size = 512
$bmp = New-Object System.Drawing.Bitmap $size, $size
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'AntiAliasGridFit'

# Background: dark teal gradient
$rect = New-Object System.Drawing.Rectangle 0, 0, $size, $size
$bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 14, 28, 38)), ([System.Drawing.Color]::FromArgb(255, 18, 60, 66)), 90
$g.FillRectangle($bg, $rect)

# Converter box
$boxPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 120, 230, 210)), 10
$g.DrawRectangle($boxPen, 136, 70, 240, 220)
# Lightning bolt
$bolt = [System.Drawing.Point[]]@(
  (New-Object System.Drawing.Point 276, 92), (New-Object System.Drawing.Point 200, 196),
  (New-Object System.Drawing.Point 250, 196), (New-Object System.Drawing.Point 226, 272),
  (New-Object System.Drawing.Point 314, 160), (New-Object System.Drawing.Point 262, 160))
$g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 255, 214, 74))), $bolt)
# ON / OFF pill
$g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 80, 220, 120))), 150, 300, 36, 36)
$g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 230, 90, 80))), 326, 300, 36, 36)
$small = New-Object System.Drawing.Font 'Segoe UI', 18, ([System.Drawing.FontStyle]::Bold)
$white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
$g.DrawString('ON', $small, $white, 194, 302)
$g.DrawString('OFF', $small, $white, 270, 302)

$fmt = New-Object System.Drawing.StringFormat
$fmt.Alignment = 'Center'
$zh = New-Object System.Drawing.Font 'Microsoft YaHei', 34, ([System.Drawing.FontStyle]::Bold)
$en = New-Object System.Drawing.Font 'Segoe UI', 26, ([System.Drawing.FontStyle]::Bold)
$g.DrawString('自动电流转换器', $zh, $white, (New-Object System.Drawing.RectangleF 0, 360, $size, 60), $fmt)
$g.DrawString('Auto Current Converter', $en, (New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 120, 230, 210))), (New-Object System.Drawing.RectangleF 0, 420, $size, 50), $fmt)

$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
"{0} ({1} bytes)" -f $out, (Get-Item $out).Length
