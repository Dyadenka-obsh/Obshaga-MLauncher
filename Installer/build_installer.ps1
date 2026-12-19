$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$CsprojPath = Join-Path $ProjectRoot "LauncherC.csproj"
$PublishDir = Join-Path $ProjectRoot "publish\ApertureLauncher"
$ReleaseDir = Join-Path $ProjectRoot "release"
$IssPath = Join-Path $PSScriptRoot "ApertureLauncher.iss"

# Извлекаем текущую версию из LauncherC.csproj
[xml]$csproj = Get-Content $CsprojPath
$Version = $csproj.Project.PropertyGroup.Version | Select-Object -First 1
if (-not $Version) { $Version = "2.1.1" }

Write-Host "=== Aperture Launcher Release Builder v$Version ===" -ForegroundColor Cyan

# 0. Генерация фирменных баннеров установщика из logo_m.png
Write-Host "[0/3] Generating custom dark installer banners..." -ForegroundColor Yellow
Add-Type -AssemblyName System.Drawing

$LogoPath = Join-Path $ProjectRoot "Assets\logo_m.png"
$BannerPath = Join-Path $PSScriptRoot "wizard_banner.bmp"
$SmallBannerPath = Join-Path $PSScriptRoot "wizard_small.bmp"

function New-InstallerBanner {
    param([int]$W, [int]$H, [string]$OutFile, [bool]$IsLarge)
    $bmp = New-Object System.Drawing.Bitmap($W, $H)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic

    $cTop = [System.Drawing.Color]::FromArgb(255, 11, 16, 24)
    $cBot = [System.Drawing.Color]::FromArgb(255, 18, 34, 56)
    $rect = New-Object System.Drawing.Rectangle(0, 0, $W, $H)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, $cTop, $cBot, 90)
    $g.FillRectangle($grad, $rect)

    if ($IsLarge) {
        $accentPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(180, 56, 189, 248), 2)
        $g.DrawLine($accentPen, $W - 2, 0, $W - 2, $H)
        $accentPen.Dispose()
    }

    if (Test-Path $LogoPath) {
        $logo = [System.Drawing.Image]::FromFile($LogoPath)
        $pad = if ($IsLarge) { 26 } else { 8 }
        $maxW = $W - ($pad * 2)
        $maxH = if ($IsLarge) { $maxW } else { $H - ($pad * 2) }
        $ratio = [Math]::Min($maxW / $logo.Width, $maxH / $logo.Height)
        $dw = [int]($logo.Width * $ratio)
        $dh = [int]($logo.Height * $ratio)
        $dx = [int](($W - $dw) / 2)
        $dy = if ($IsLarge) { [int]($H * 0.25) } else { [int](($H - $dh) / 2) }
        $g.DrawImage($logo, $dx, $dy, $dw, $dh)
        $logo.Dispose()
    }

    if ($IsLarge) {
        $fontTitle = New-Object System.Drawing.Font("Segoe UI", 11, [System.Drawing.FontStyle]::Bold)
        $fontSub = New-Object System.Drawing.Font("Segoe UI", 8, [System.Drawing.FontStyle]::Regular)
        $brushWhite = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 248, 250, 252))
        $brushBlue = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 56, 189, 248))
        $sf = New-Object System.Drawing.StringFormat
        $sf.Alignment = [System.Drawing.StringAlignment]::Center

        $g.DrawString("APERTURE", $fontTitle, $brushWhite, [float]($W / 2), [float]($H * 0.66), $sf)
        $g.DrawString("OBSHAGA v$Version", $fontSub, $brushBlue, [float]($W / 2), [float]($H * 0.74), $sf)

        $fontTitle.Dispose(); $fontSub.Dispose()
        $brushWhite.Dispose(); $brushBlue.Dispose(); $sf.Dispose()
    }

    $grad.Dispose()
    $g.Dispose()
    $bmp.Save($OutFile, [System.Drawing.Imaging.ImageFormat]::Bmp)
    $bmp.Dispose()
}

New-InstallerBanner -W 164 -H 314 -OutFile $BannerPath -IsLarge $true
New-InstallerBanner -W 55 -H 58 -OutFile $SmallBannerPath -IsLarge $false

# 1. Очистка предыдущих артефактов
if (Test-Path $PublishDir) { Remove-Item $PublishDir -Recurse -Force }
if (-not (Test-Path $ReleaseDir)) { New-Item -ItemType Directory -Path $ReleaseDir | Out-Null }

# 2. Публикация автономной self-contained single-file x64 сборки со встроенным .NET 10
Write-Host "[1/3] Running dotnet publish (win-x64, self-contained single-file with embedded .NET 10)..." -ForegroundColor Yellow
dotnet publish $CsprojPath -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o $PublishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed!" }

# 3. Упаковка portable .zip для автообновления (UpdateChecker)
$ZipPath = Join-Path $ReleaseDir "ApertureLauncher_v$Version.zip"
if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
Write-Host "[2/3] Creating auto-update archive: $ZipPath" -ForegroundColor Yellow
Compress-Archive -Path $PublishDir -DestinationPath $ZipPath -CompressionLevel Optimal

# 4. Сборка установщика Inno Setup 6
$IsccCandidates = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
)
$Iscc = $IsccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $Iscc) {
    throw "ISCC.exe (Inno Setup 6) not found! Please install Inno Setup 6."
}

Write-Host "[3/3] Compiling Inno Setup installer..." -ForegroundColor Yellow
& $Iscc "/DMyAppVersion=$Version" $IssPath
if ($LASTEXITCODE -ne 0) { throw "ISCC.exe compilation failed!" }

Write-Host "`nDONE! Release files ready in: $ReleaseDir" -ForegroundColor Green
Get-ChildItem $ReleaseDir | Format-Table Name, @{Label="Size (MB)"; Expression={[math]::Round($_.Length / 1MB, 2)}}
