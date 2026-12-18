# Build & Packaging Guide

## Prerequisites
- Windows 10 (19041+) or Windows 11 (x64)
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Optional for `.msi` packaging: WiX Toolset (`dotnet tool install --global wix`)
- Optional for MP4/WebM screen recording: `ffmpeg` on `PATH` (built-in AVI recorder is used if absent)

## Build from CLI
```powershell
dotnet restore GogoGaga.sln
dotnet restore src\GogoGaga.App\GogoGaga.App.csproj -r win-x64
dotnet build GogoGaga.sln -c Release --no-restore
```

## Run Tests
```powershell
dotnet test GogoGaga.sln -c Release --no-build
```

## Publish & Package
```powershell
powershell -ExecutionPolicy Bypass -File scripts\package.ps1 -Version 1.0.0
```
Outputs are written to `installer\bin\`.
- Portable archive: `installer\bin\GogoGaga-1.0.0-win-x64.zip`
- WiX MSI installer (when `wix` runs on host): `installer\bin\GogoGaga-1.0.0-win-x64.msi`

## Windows 11 Smart App Control Note
If Windows 11 Smart App Control is enforced (`VerifiedAndReputablePolicyState = 1`), unsigned locally compiled binaries will require either Authenticode code-signing with a trusted certificate or running on a machine where Smart App Control is in Evaluation/Off mode.
