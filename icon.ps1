# Draws sercomd.ico: a DE-9 serial connector seen from the front. Original artwork.
# The .ico is committed; rerun this only to change the icon.
param([string]$Out = "$PSScriptRoot\sercomd.ico")
Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$shell = [System.Drawing.Color]::FromArgb(0x2B, 0x7D, 0xE9)
$edge  = [System.Drawing.Color]::FromArgb(0x16, 0x4A, 0x9A)
$pin   = [System.Drawing.Color]::White

function New-Frame([int]$n) {
    $bmp = New-Object System.Drawing.Bitmap $n, $n, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $s = $n / 16.0  # design grid is 16x16

    # D-shaped shell: wide top, narrow bottom, rounded by a round-joined outline.
    $pts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF (1.0*$s), (2.5*$s)), (New-Object System.Drawing.PointF (15.0*$s), (2.5*$s)),
        (New-Object System.Drawing.PointF (12.75*$s), (13.5*$s)), (New-Object System.Drawing.PointF (3.25*$s), (13.5*$s)))
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath; $path.AddPolygon($pts)
    $pen = New-Object System.Drawing.Pen $edge, ([Math]::Max(1.0, 1.0*$s)); $pen.LineJoin = 'Round'
    $g.FillPath((New-Object System.Drawing.SolidBrush $shell), $path)
    $g.DrawPath($pen, $path)

    # Pins: 5 over 4 when there's room, else 3 over 2.
    if ($n -ge 32) { $rows = @(@(4.0, 6.0, 8.0, 10.0, 12.0), @(5.0, 7.0, 9.0, 11.0)); $r = 0.85 }
    else           { $rows = @(@(4.5, 8.0, 11.5), @(6.25, 9.75)); $r = 1.2 }
    $brush = New-Object System.Drawing.SolidBrush $pin
    $y = @(6.0, 10.0)
    for ($i = 0; $i -lt 2; $i++) {
        foreach ($x in $rows[$i]) { $g.FillEllipse($brush, [float](($x - $r) * $s), [float](($y[$i] - $r) * $s), [float](2*$r*$s), [float](2*$r*$s)) }
    }
    $g.Dispose(); $bmp
}

# .ico entries: 32-bit DIB (BGRA bottom-up + empty AND mask) up to 64 px, PNG for 256.
$images = New-Object 'Collections.Generic.List[byte[]]'
foreach ($n in $sizes) {
    $bmp = New-Frame $n
    if ($n -eq 256) {
        $ms = New-Object IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $images.Add($ms.ToArray()); continue
    }
    $data = $bmp.LockBits((New-Object System.Drawing.Rectangle 0, 0, $n, $n), 'ReadOnly', 'Format32bppArgb')
    $px = New-Object byte[] ($n * $n * 4)
    [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $px, 0, $px.Length); $bmp.UnlockBits($data)
    $maskRow = [int][Math]::Ceiling($n / 32.0) * 4
    $ms = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ms
    $w.Write([int]40); $w.Write([int]$n); $w.Write([int]($n * 2)); $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]0); $w.Write([int]($px.Length + $maskRow * $n)); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0)
    for ($row = $n - 1; $row -ge 0; $row--) { $w.Write($px, $row * $n * 4, $n * 4) }
    $w.Write((New-Object byte[] ($maskRow * $n)))
    $images.Add($ms.ToArray())
}

$ms = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ms
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $n = $sizes[$i] % 256
    $w.Write([byte]$n); $w.Write([byte]$n); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$images[$i].Length); $w.Write([int]$offset)
    $offset += $images[$i].Length
}
foreach ($img in $images) { $w.Write($img) }
[IO.File]::WriteAllBytes($Out, $ms.ToArray())
