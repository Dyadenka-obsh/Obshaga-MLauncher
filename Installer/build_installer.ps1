$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$CsprojPath = Join-Path $ProjectRoot "LauncherC.csproj"
$PublishDir = Join-Path $ProjectRoot "publish\ApertureLauncher"
$ReleaseDir = Join-Path $ProjectRoot "release"
$IssPath = Join-Path $PSScriptRoot "ApertureLauncher.iss"

# Извлекаем текущую версию из LauncherC.csproj
[xml]$csproj = Get-Content $CsprojPath
$Version = $csproj.Project.PropertyGroup.Version | Select-Object -First 1
if (-not $Version) { $Version = "2.1.0" }

Write-Host "=== Aperture Launcher Release Builder v$Version ===" -ForegroundColor Cyan

# 1. Очистка предыдущих артефактов
if (Test-Path $PublishDir) { Remove-Item $PublishDir -Recurse -Force }
if (-not (Test-Path $ReleaseDir)) { New-Item -ItemType Directory -Path $ReleaseDir | Out-Null }

# 2. Публикация self-contained x64 сборки
Write-Host "[1/3] Running dotnet publish (win-x64, self-contained)..." -ForegroundColor Yellow
dotnet publish $CsprojPath -c Release -r win-x64 --self-contained true -o $PublishDir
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
