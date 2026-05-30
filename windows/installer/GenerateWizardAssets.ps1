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
    [System.Drawing.ColorTranslator]::FromHtml($Hex)
}

function New-RoundedPath([System.Drawing.Rectangle]$Rect, [int]$Radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $diameter = [Math]::Max(2, $Radius * 2)

    $path.AddArc($Rect.X, $Rect.Y, $diameter, $diameter, 180, 90)
    $path.AddArc($Rect.Right - $diameter, $Rect.Y, $diameter, $diameter, 270, 90)
    $path.AddArc($Rect.Right - $diameter, $Rect.Bottom - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($Rect.X, $Rect.Bottom - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()

    $path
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

$bgMain = Get-Color '#1B2838'
$bgPanel = Get-Color '#16202D'
$bgSurface = Get-Color '#1F2E3F'
$accent = Get-Color '#1B75D0'
$accentSoft = Get-Color '#66C0F4'
$border = Get-Color '#2A3B52'

$sidebarPath = Join-Path $OutputDir 'wizard-sidebar.bmp'
$smallPath = Join-Path $OutputDir 'wizard-small.bmp'

$sidebarBitmap = New-Object System.Drawing.Bitmap 164, 314
$graphics = [System.Drawing.Graphics]::FromImage($sidebarBitmap)
try {
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear($bgMain)

    $panelBrush = New-Object System.Drawing.SolidBrush $bgPanel
    $surfaceBrush = New-Object System.Drawing.SolidBrush $bgSurface
    $accentBrush = New-Object System.Drawing.SolidBrush $accent
    $glowBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(42, $accentSoft))
    $lineBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(78, $border))
    $borderPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(118, $border), 1)

    $graphics.FillEllipse($glowBrush, -24, -18, 150, 90)
    $graphics.FillEllipse($glowBrush, 58, 218, 112, 74)

    Fill-RoundedRect $graphics $panelBrush ([System.Drawing.Rectangle]::new(12, 12, 140, 290)) 18
    Fill-RoundedRect $graphics $surfaceBrush ([System.Drawing.Rectangle]::new(26, 26, 112, 102)) 14
    Fill-RoundedRect $graphics $surfaceBrush ([System.Drawing.Rectangle]::new(26, 144, 112, 64)) 14
    Fill-RoundedRect $graphics $surfaceBrush ([System.Drawing.Rectangle]::new(26, 220, 112, 54)) 14

    $graphics.FillRectangle($accentBrush, 34, 36, 4, 82)
    $graphics.FillRectangle($accentBrush, 34, 154, 4, 44)
    $graphics.FillRectangle($accentBrush, 34, 230, 4, 34)

    $graphics.FillRectangle($lineBrush, 48, 54, 70, 6)
    $graphics.FillRectangle($lineBrush, 48, 68, 58, 6)
    $graphics.FillRectangle($lineBrush, 48, 162, 56, 6)
    $graphics.FillRectangle($lineBrush, 48, 244, 44, 6)

    $graphics.DrawRectangle($borderPen, 26, 26, 112, 102)
    $graphics.DrawRectangle($borderPen, 26, 144, 112, 64)
    $graphics.DrawRectangle($borderPen, 26, 220, 112, 54)

    $panelBrush.Dispose()
    $surfaceBrush.Dispose()
    $accentBrush.Dispose()
    $glowBrush.Dispose()
    $lineBrush.Dispose()
    $borderPen.Dispose()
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

    $panelBrush = New-Object System.Drawing.SolidBrush $bgPanel
    $surfaceBrush = New-Object System.Drawing.SolidBrush $bgSurface
    $accentBrush = New-Object System.Drawing.SolidBrush $accent
    $glowBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(38, $accentSoft))

    Fill-RoundedRect $smallGraphics $panelBrush ([System.Drawing.Rectangle]::new(4, 4, 47, 47)) 12
    Fill-RoundedRect $smallGraphics $surfaceBrush ([System.Drawing.Rectangle]::new(10, 10, 35, 35)) 10
    $smallGraphics.FillEllipse($glowBrush, 20, -8, 34, 26)
    $smallGraphics.FillRectangle($accentBrush, 15, 14, 4, 27)
    $smallGraphics.FillRectangle($accentBrush, 23, 18, 14, 4)
    $smallGraphics.FillRectangle($accentBrush, 23, 28, 10, 4)

    $panelBrush.Dispose()
    $surfaceBrush.Dispose()
    $accentBrush.Dispose()
    $glowBrush.Dispose()
}
finally {
    $smallGraphics.Dispose()
}

$smallBitmap.Save($smallPath, [System.Drawing.Imaging.ImageFormat]::Bmp)
$smallBitmap.Dispose()

Write-Host "Generated $sidebarPath"
Write-Host "Generated $smallPath"
