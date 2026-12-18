param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) { "dotnet" } else { "C:\Users\ELCOT\.dotnet\dotnet.exe" }

Write-Host "Restoring GogoGaga.sln..."
& $dotnet restore GogoGaga.sln
& $dotnet restore src\GogoGaga.App\GogoGaga.App.csproj -r win-x64

Write-Host "Building GogoGaga.sln ($Configuration)..."
& $dotnet build GogoGaga.sln -c $Configuration --no-restore

Write-Host "Running xUnit test suites..."
& $dotnet test GogoGaga.sln -c $Configuration --no-build
