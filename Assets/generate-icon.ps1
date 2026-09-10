$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$brandSource = Join-Path $repositoryRoot 'public\assets\img\brand\legasys-2026\png\isotipo-blanco.png'
$publicOutput = Join-Path $repositoryRoot 'public\assets\img\brand\legasys-2026\productos\print-bridge'

if (-not (Test-Path -LiteralPath $brandSource)) {
    throw "No se encontró el isotipo oficial de Legasys: $brandSource"
}

[System.IO.Directory]::CreateDirectory($publicOutput) | Out-Null
$source = [System.Drawing.Image]::FromFile($brandSource)

function New-RoundedPath {
    param(
        [float] $X,
        [float] $Y,
        [float] $Width,
        [float] $Height,
        [float] $Radius
    )

    $diameter = $Radius * 2
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc($X, $Y, $diameter, $diameter, 180, 90)
    $path.AddArc($X + $Width - $diameter, $Y, $diameter, $diameter, 270, 90)
    $path.AddArc($X + $Width - $diameter, $Y + $Height - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($X, $Y + $Height - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()

    return $path
}

function New-LegasysIconPng {
    param([int] $Size)

    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([System.Drawing.Color]::Transparent)

    $scale = $Size / 512.0
    $tile = New-RoundedPath (10 * $scale) (10 * $scale) (492 * $scale) (492 * $scale) (112 * $scale)
    $tileBrush = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.RectangleF]::new(0, 0, $Size, $Size),
        [System.Drawing.ColorTranslator]::FromHtml('#102D52'),
        [System.Drawing.ColorTranslator]::FromHtml('#286770'),
        135.0
    )
    $graphics.FillPath($tileBrush, $tile)
    $graphics.DrawImage($source, 66 * $scale, 66 * $scale, 380 * $scale, 380 * $scale)

    $stream = [System.IO.MemoryStream]::new()
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $stream.ToArray()

    $stream.Dispose()
    $tileBrush.Dispose()
    $tile.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()

    return ,$bytes
}

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$images = @($sizes | ForEach-Object { New-LegasysIconPng $_ })

[System.IO.File]::WriteAllBytes(
    (Join-Path $PSScriptRoot 'Legasys.PrintBridge-256.png'),
    $images[$images.Count - 1]
)

foreach ($publicSize in @(32, 64, 256, 512)) {
    [System.IO.File]::WriteAllBytes(
        (Join-Path $publicOutput "legasys-print-bridge-icon-$publicSize.png"),
        (New-LegasysIconPng $publicSize)
    )
}

$iconPath = Join-Path $PSScriptRoot 'Legasys.PrintBridge.ico'
$stream = [System.IO.File]::Create($iconPath)
$writer = [System.IO.BinaryWriter]::new($stream)

$writer.Write([uint16] 0)
$writer.Write([uint16] 1)
$writer.Write([uint16] $images.Count)
$offset = 6 + (16 * $images.Count)

for ($index = 0; $index -lt $images.Count; $index++) {
    $size = $sizes[$index]
    $writer.Write([byte] $(if ($size -eq 256) { 0 } else { $size }))
    $writer.Write([byte] $(if ($size -eq 256) { 0 } else { $size }))
    $writer.Write([byte] 0)
    $writer.Write([byte] 0)
    $writer.Write([uint16] 1)
    $writer.Write([uint16] 32)
    $writer.Write([uint32] $images[$index].Length)
    $writer.Write([uint32] $offset)
    $offset += $images[$index].Length
}

foreach ($image in $images) {
    $writer.Write($image)
}

$writer.Dispose()
$stream.Dispose()
$source.Dispose()

Write-Host "Icono oficial generado: $iconPath" -ForegroundColor Green
Write-Host "Recursos públicos generados: $publicOutput" -ForegroundColor Green
