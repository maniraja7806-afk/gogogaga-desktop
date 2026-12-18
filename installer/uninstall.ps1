param(
    [string]$InstallDir = "$env:LOCALAPPDATA\Programs\GogoGaga"
)

$ErrorActionPreference = "SilentlyContinue"
Get-Process -Name "GogoGaga" -ErrorAction SilentlyContinue | Stop-Process -Force

# Remove Startup entry if enabled
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
Remove-ItemProperty -Path $runKey -Name "GogoGaga" -ErrorAction SilentlyContinue

# Remove Add/Remove Programs entry
Remove-Item -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GogoGaga" -Recurse -Force -ErrorAction SilentlyContinue

# Remove Shortcuts
$startMenuDir = Join-Path ([Environment]::GetFolderPath("Programs")) "GogoGaga"
Remove-Item -Path $startMenuDir -Recurse -Force -ErrorAction SilentlyContinue
$desktopLink = Join-Path ([Environment]::GetFolderPath("Desktop")) "GogoGaga.lnk"
Remove-Item -Path $desktopLink -Force -ErrorAction SilentlyContinue

if (Test-Path $InstallDir) {
    Remove-Item -Path $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "GogoGaga uninstalled."
