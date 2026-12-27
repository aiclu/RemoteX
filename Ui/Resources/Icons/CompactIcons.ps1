param(
    [Parameter(Mandatory)] [string] $OutputRoot,
    [Parameter(Mandatory, ValueFromRemainingArguments)] [string[]] $Icons
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore

# The largest icon preview is 144 DIP. Keep enough pixels for 200% scaling.
$maxWidth = 288
foreach ($icon in $Icons) {
    $source = (Resolve-Path -LiteralPath $icon).Path
    $destination = Join-Path $OutputRoot $icon
    $bitmap = [Windows.Media.Imaging.BitmapFrame]::Create([uri]$source)
    if ($bitmap.PixelWidth -gt $maxWidth) {
        $scale = $maxWidth / $bitmap.PixelWidth
        $transform = [Windows.Media.ScaleTransform]::new($scale, $scale)
        $bitmap = [Windows.Media.Imaging.TransformedBitmap]::new($bitmap, $transform)
    }

    # Embed only the image data, without the editor's XML metadata or thumbnails.
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap, $null, $null, $null))
    $buffer = [IO.MemoryStream]::new()
    try {
        $encoder.Save($buffer)
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
        [IO.File]::WriteAllBytes($destination, $buffer.ToArray())
    } finally {
        $buffer.Dispose()
    }
}
