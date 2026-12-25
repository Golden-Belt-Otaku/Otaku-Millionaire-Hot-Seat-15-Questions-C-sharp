# Makes the square pictures of the MSIX package (the Images folder beside this script) from the
# program's logo. The pictures are checked in; run this again only when the logo changes:
#   powershell -ExecutionPolicy Bypass -File Package\Make-Images.ps1
#
# The logo is 3840 x 2160. Its middle part (the badge, 2200 wide) is put on a square in the logo's
# own yellow, so that nothing of the badge is cut off.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$logoPath = Join-Path $root 'Otaku Millionaire Hot Seat\Resources\Otaku Millionaire Hot Seat.png'
$images = Join-Path $PSScriptRoot 'Images'
New-Item -ItemType Directory -Force $images | Out-Null

$logo = [System.Drawing.Bitmap]::FromFile($logoPath)
try {
    $side = 2240
    $partWidth = 2200
    $square = New-Object System.Drawing.Bitmap $side, $side
    $g = [System.Drawing.Graphics]::FromImage($square)
    $g.Clear($logo.GetPixel(8, 8))
    $from = New-Object System.Drawing.Rectangle (($logo.Width - $partWidth) / 2), 0, $partWidth, $logo.Height
    $to = New-Object System.Drawing.Rectangle (($side - $partWidth) / 2), (($side - $logo.Height) / 2), $partWidth, $logo.Height
    $g.DrawImage($logo, $to, $from, [System.Drawing.GraphicsUnit]::Pixel)
    $g.Dispose()

    # File name -> size in pixels. The "targetsize" pictures are the ones the taskbar, the Start menu
    # list and Explorer use; "altform-unplated" shows them without a coloured plate behind them.
    $sizes = [ordered]@{
        'StoreLogo.png'                                    = 50
        'StoreLogo.scale-200.png'                          = 100
        'Square150x150Logo.png'                            = 150
        'Square150x150Logo.scale-200.png'                  = 300
        'Square44x44Logo.png'                              = 44
        'Square44x44Logo.scale-200.png'                    = 88
    }
    foreach ($size in 16, 24, 32, 48, 256) {
        $sizes["Square44x44Logo.targetsize-$size.png"] = $size
        $sizes["Square44x44Logo.targetsize-${size}_altform-unplated.png"] = $size
    }

    foreach ($name in $sizes.Keys) {
        $size = $sizes[$name]
        $picture = New-Object System.Drawing.Bitmap $size, $size
        $g = [System.Drawing.Graphics]::FromImage($picture)
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $attributes = New-Object System.Drawing.Imaging.ImageAttributes
        $attributes.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)
        $g.DrawImage($square, (New-Object System.Drawing.Rectangle 0, 0, $size, $size), 0, 0, $side, $side,
            [System.Drawing.GraphicsUnit]::Pixel, $attributes)
        $g.Dispose()
        $picture.Save((Join-Path $images $name), [System.Drawing.Imaging.ImageFormat]::Png)
        $picture.Dispose()
    }
    $square.Dispose()
    "Wrote $($sizes.Count) pictures to $images"
}
finally {
    $logo.Dispose()
}
