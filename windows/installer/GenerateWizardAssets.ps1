[CmdletBinding()]
param(
    [string]$OutputDir = $PSScriptRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Split-Path -Parent $PSCommandPath
}

Add-Type -AssemblyName System.Drawing

function Get-Color([string]$Hex) {
    return [System.Drawing.ColorTranslator]::FromHtml($Hex)
}

function New-RoundedPath([System.Drawing.Rectangle]$Rect, [int]$Radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $diameter = [Math]::Max(2, $Radius * 2)

    $path.AddArc($Rect.X, $Rect.Y, $diameter, $diameter, 180, 90)
    $path.AddArc($Rect.Right - $diameter, $Rect.Y, $diameter, $diameter, 270, 90)
    $path.AddArc($Rect.Right - $diameter, $Rect.Bottom - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($Rect.X, $Rect.Bottom - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()

    return $path
}

function Fill-RoundedRect($Graphics, $Brush, [System.Drawing.Rectangle]$Rect, [int]$Radius) {
    $path = New-RoundedPath -Rect $Rect -Radius $Radius
    try {
        $Graphics.FillPath($Brush, $path)
    }
    finally {
        $path.Dispose()
    }
}

function Stroke-RoundedRect($Graphics, $Pen, [System.Drawing.Rectangle]$Rect, [int]$Radius) {
    $path = New-RoundedPath -Rect $Rect -Radius $Radius
    try {
        $Graphics.DrawPath($Pen, $path)
    }
    finally {
        $path.Dispose()
    }
}

$bgMain = Get-Color '#1B2838'
$bgPanel = Get-Color '#16202D'
$bgSurface = Get-Color '#1F2E3F'
$accent = Get-Color '#1B75D0'
$accentSoft = Get-Color '#66C0F4'
$textPrimary = Get-Color '#C7D5E0'
$textSecondary = Get-Color '#8F98A0'
$stroke = Get-Color '#2E435B'

$sidebarPath = Join-Path $OutputDir 'wizard-sidebar.bmp'
$smallPath = Join-Path $OutputDir 'wizard-small.bmp'

$sidebarBitmap = New-Object System.Drawing.Bitmap 164, 314
$graphics = [System.Drawing.Graphics]::FromImage($sidebarBitmap)
try {
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::ClearTypeGridFit
    $graphics.Clear($bgMain)

    $glow1 = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(70, $accentSoft))
    $glow2 = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(40, $accent))
    $glow3 = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(26, $accentSoft))
    $panelBrush = New-Object System.Drawing.SolidBrush $bgPanel
    $cardBrush = New-Object System.Drawing.SolidBrush $bgSurface
    $lineBrush = New-Object System.Drawing.SolidBrush $accent
    $chipBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(35, $accentSoft))
    $strokePen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(95, $stroke), 1)
    $chipPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(110, $accent), 1)
    $textBrush = New-Object System.Drawing.SolidBrush $textPrimary
    $mutedBrush = New-Object System.Drawing.SolidBrush $textSecondary
    $accentTextBrush = New-Object System.Drawing.SolidBrush $accentSoft
    $circleBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(235, $accent))
    $circleInnerBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(150, $accentSoft))
    $circlePen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(130, $accentSoft), 2)

    $titleFont = New-Object System.Drawing.Font('Segoe UI Semibold', 18, [System.Drawing.FontStyle]::Bold)
    $subtitleFont = New-Object System.Drawing.Font('Segoe UI', 10.25, [System.Drawing.FontStyle]::Regular)
    $chipFont = New-Object System.Drawing.Font('Segoe UI Semibold', 8.25, [System.Drawing.FontStyle]::Bold)
    $metaFont = New-Object System.Drawing.Font('Segoe UI', 8.5, [System.Drawing.FontStyle]::Regular)
    $logoFont = New-Object System.Drawing.Font('Segoe UI Semibold', 24, [System.Drawing.FontStyle]::Bold)
    $logoBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)

    $graphics.FillEllipse($glow1, -24, -18, 188, 132)
    $graphics.FillEllipse($glow2, 56, 198, 124, 124)
    $graphics.FillEllipse($glow3, -12, 210, 116, 90)

    Fill-RoundedRect $graphics $panelBrush ([System.Drawing.Rectangle]::new(12, 12, 140, 290)) 16
    Fill-RoundedRect $graphics $cardBrush ([System.Drawing.Rectangle]::new(22, 142, 120, 122)) 14
    Stroke-RoundedRect $graphics $strokePen ([System.Drawing.Rectangle]::new(22, 142, 120, 122)) 14

    $graphics.FillRectangle($lineBrush, 28, 150, 4, 98)
    $graphics.FillEllipse($circleBrush, 38, 28, 88, 88)
    $graphics.FillEllipse($circleInnerBrush, 50, 40, 64, 64)
    $graphics.DrawEllipse($circlePen, 38, 28, 88, 88)
    $graphics.DrawString('PC', $logoFont, $logoBrush, 53, 49)

    $graphics.DrawString('PC Remote', $titleFont, $textBrush, 24, 126)
    $graphics.DrawString('Secure PC control', $subtitleFont, $mutedBrush, [System.Drawing.RectangleF]::new(24, 168, 110, 32))

    Fill-RoundedRect $graphics $chipBrush ([System.Drawing.Rectangle]::new(24, 214, 38, 18)) 9
    Fill-RoundedRect $graphics $chipBrush ([System.Drawing.Rectangle]::new(66, 214, 42, 18)) 9
    Fill-RoundedRect $graphics $chipBrush ([System.Drawing.Rectangle]::new(24, 236, 48, 18)) 9
    Stroke-RoundedRect $graphics $chipPen ([System.Drawing.Rectangle]::new(24, 214, 38, 18)) 9
    Stroke-RoundedRect $graphics $chipPen ([System.Drawing.Rectangle]::new(66, 214, 42, 18)) 9
    Stroke-RoundedRect $graphics $chipPen ([System.Drawing.Rectangle]::new(24, 236, 48, 18)) 9

    $graphics.DrawString('TLS', $chipFont, $accentTextBrush, 34, 217)
    $graphics.DrawString('PAIR', $chipFont, $accentTextBrush, 74, 217)
    $graphics.DrawString('WOL', $chipFont, $accentTextBrush, 36, 239)

    $graphics.DrawString('Trusted devices', $metaFont, $mutedBrush, 24, 276)
    $graphics.DrawString('Windows + Android', $metaFont, $mutedBrush, 24, 289)

    $titleFont.Dispose()
    $subtitleFont.Dispose()
    $chipFont.Dispose()
    $metaFont.Dispose()
    $logoFont.Dispose()
    $circlePen.Dispose()
    $strokePen.Dispose()
    $chipPen.Dispose()
    $panelBrush.Dispose()
    $cardBrush.Dispose()
    $lineBrush.Dispose()
    $chipBrush.Dispose()
    $textBrush.Dispose()
    $mutedBrush.Dispose()
    $accentTextBrush.Dispose()
    $circleBrush.Dispose()
    $circleInnerBrush.Dispose()
    $logoBrush.Dispose()
    $glow1.Dispose()
    $glow2.Dispose()
    $glow3.Dispose()
}
finally {
    $graphics.Dispose()
}

$sidebarBitmap.Save($sidebarPath, [System.Drawing.Imaging.ImageFormat]::Bmp)
$sidebarBitmap.Dispose()

$smallBitmap = New-Object System.Drawing.Bitmap 55, 55
$smallGraphics = [System.Drawing.Graphics]::FromImage($smallBitmap)
try {
    $smallGraphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $smallGraphics.Clear($bgMain)

    $smallGlow = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(54, $accentSoft))
    $smallCircle = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(230, $accent))
    $smallInner = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(135, $accentSoft))
    $smallPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(105, $accentSoft), 1.5)

    $smallGraphics.FillEllipse($smallGlow, -6, -2, 66, 40)
    $smallGraphics.FillEllipse($smallCircle, 5, 5, 45, 45)
    $smallGraphics.FillEllipse($smallInner, 12, 12, 31, 31)
    $smallGraphics.DrawEllipse($smallPen, 5, 5, 45, 45)
    $smallLogoFont = New-Object System.Drawing.Font('Segoe UI Semibold', 15.5, [System.Drawing.FontStyle]::Bold)
    $smallLogoBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
    $smallGraphics.DrawString('PC', $smallLogoFont, $smallLogoBrush, 13, 15)

    $smallGlow.Dispose()
    $smallCircle.Dispose()
    $smallInner.Dispose()
    $smallPen.Dispose()
    $smallLogoFont.Dispose()
    $smallLogoBrush.Dispose()
}
finally {
    $smallGraphics.Dispose()
}

$smallBitmap.Save($smallPath, [System.Drawing.Imaging.ImageFormat]::Bmp)
$smallBitmap.Dispose()

Write-Host "Generated $sidebarPath"
Write-Host "Generated $smallPath"
