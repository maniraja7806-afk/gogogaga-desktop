param(
    [string]$Version = "3.1.0",
    [switch]$SkipPublish
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) { "dotnet" } else { "C:\Users\ELCOT\.dotnet\dotnet.exe" }
if (-not $env:DOTNET_ROOT -and (Test-Path "C:\Users\ELCOT\.dotnet\dotnet.exe")) {
    $env:DOTNET_ROOT = "C:\Users\ELCOT\.dotnet"
    $env:PATH = "C:\Users\ELCOT\.dotnet;$env:PATH"
}
$publishDir = Join-Path $root "publish\win-x64"
$outDir = Join-Path $root "installer\bin"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

if (-not $SkipPublish) {
    Write-Host "Publishing self-contained win-x64 package..."
    & $dotnet publish src\GogoGaga.App\GogoGaga.App.csproj -c Release -r win-x64 --self-contained true --no-restore -p:UseSharedCompilation=false -m:1 --disable-build-servers -o $publishDir
}

Copy-Item (Join-Path $root "installer\install.ps1") -Destination (Join-Path $publishDir "install.ps1") -Force
Copy-Item (Join-Path $root "installer\uninstall.ps1") -Destination (Join-Path $publishDir "uninstall.ps1") -Force

$zipOut = Join-Path $outDir "GogoGaga-$Version-win-x64.zip"
if (Test-Path $zipOut) { Remove-Item $zipOut -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($publishDir, $zipOut, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Write-Host "Created self-contained package: $zipOut"

$wixCmd = Get-Command wix -ErrorAction SilentlyContinue
if ($wixCmd) {
    $msiOut = Join-Path $outDir "GogoGaga-$Version-win-x64.msi"
    Push-Location (Join-Path $root "installer")
    try {
        & wix build Package.wxs -arch x64 -o $msiOut
        if ($LASTEXITCODE -ne 0) { throw "WiX MSI build failed with exit code $LASTEXITCODE" }
    }
    finally { Pop-Location }
    Write-Host "Created MSI installer: $msiOut"
}
