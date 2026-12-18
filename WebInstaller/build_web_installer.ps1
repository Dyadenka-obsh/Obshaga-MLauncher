$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$cscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

if (-not (Test-Path $cscPath)) {
    throw "csc.exe not found at $cscPath"
}

$sourceFile = Join-Path $PSScriptRoot "ApertureSetup.cs"
$iconFile = Join-Path $projectRoot "Assets\icon.ico"
$outWeb = Join-Path $PSScriptRoot "ApertureSetup.exe"
$outPublish = Join-Path $projectRoot "publish\ApertureSetup.exe"

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/win32icon:$iconFile",
    "/out:$outWeb",
    "/r:$fwDir\System.Windows.Forms.dll",
    "/r:$fwDir\System.Drawing.dll",
    "/r:$fwDir\System.Net.Http.dll",
    "/r:$fwDir\System.IO.Compression.dll",
    "/r:$fwDir\System.IO.Compression.FileSystem.dll",
    "/r:$fwDir\System.Web.Extensions.dll",
    $sourceFile
)

Write-Host "Compiling ApertureSetup.exe..."
& $cscPath @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$publishDir = Split-Path -Parent $outPublish
if (-not (Test-Path $publishDir)) {
    New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
}
Copy-Item -Path $outWeb -Destination $outPublish -Force

$sizeKb = [Math]::Round((Get-Item $outPublish).Length / 1KB, 1)
Write-Host "SUCCESS: $outPublish ($sizeKb KB)"
