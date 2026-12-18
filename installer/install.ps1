param(
    [string]$InstallDir = "$env:LOCALAPPDATA\Programs\GogoGaga",
    [switch]$Silent
)

$ErrorActionPreference = "Stop"
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$zipPath = Join-Path $scriptRoot "GogoGaga-1.0.0-win-x64.zip"
$localExe = Join-Path $scriptRoot "GogoGaga.exe"

Write-Host "Installing GogoGaga to $InstallDir ..."
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null

if (Test-Path $zipPath) {
    Expand-Archive -Path $zipPath -DestinationPath $InstallDir -Force
} elseif (Test-Path $localExe) {
    Copy-Item -Path "$scriptRoot\*" -Destination $InstallDir -Recurse -Force
} else {
    throw "Neither payload archive ($zipPath) nor GogoGaga.exe ($localExe) was found."
}

Copy-Item -Path (Join-Path $scriptRoot "uninstall.ps1") -Destination (Join-Path $InstallDir "uninstall.ps1") -Force

$exePath = Join-Path $InstallDir "GogoGaga.exe"
$wsh = New-Object -ComObject WScript.Shell

$startMenuDir = Join-Path ([Environment]::GetFolderPath("Programs")) "GogoGaga"
New-Item -ItemType Directory -Path $startMenuDir -Force | Out-Null
$scStart = $wsh.CreateShortcut((Join-Path $startMenuDir "GogoGaga.lnk"))
$scStart.TargetPath = $exePath
$scStart.WorkingDirectory = $InstallDir
$scStart.Description = "GogoGaga — Your Desktop, Your Companion"
$scStart.Save()

$scUninst = $wsh.CreateShortcut((Join-Path $startMenuDir "Uninstall GogoGaga.lnk"))
$scUninst.TargetPath = "powershell.exe"
$scUninst.Arguments = "-ExecutionPolicy Bypass -File `"$InstallDir\uninstall.ps1`""
$scUninst.Save()

$desktop = [Environment]::GetFolderPath("Desktop")
$scDesk = $wsh.CreateShortcut((Join-Path $desktop "GogoGaga.lnk"))
$scDesk.TargetPath = $exePath
$scDesk.WorkingDirectory = $InstallDir
$scDesk.Description = "GogoGaga — Your Desktop, Your Companion"
$scDesk.Save()

$arpKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GogoGaga"
New-Item -Path $arpKey -Force | Out-Null
Set-ItemProperty -Path $arpKey -Name "DisplayName" -Value "GogoGaga Desktop Companion"
Set-ItemProperty -Path $arpKey -Name "DisplayVersion" -Value "1.0.0"
Set-ItemProperty -Path $arpKey -Name "Publisher" -Value "maniraja7806-afk"
Set-ItemProperty -Path $arpKey -Name "InstallLocation" -Value $InstallDir
Set-ItemProperty -Path $arpKey -Name "UninstallString" -Value "powershell.exe -ExecutionPolicy Bypass -File `"$InstallDir\uninstall.ps1`""
Set-ItemProperty -Path $arpKey -Name "DisplayIcon" -Value $exePath
Set-ItemProperty -Path $arpKey -Name "NoModify" -Value 1
Set-ItemProperty -Path $arpKey -Name "NoRepair" -Value 1

Write-Host "GogoGaga installed successfully!"
if (-not $Silent) {
    Start-Process $exePath
}
