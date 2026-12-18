# Contributing to GogoGaga

Thank you for your interest in contributing to **GogoGaga**!

## Development Setup

1. Install [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10 or Windows 11.
2. Clone the repository:
   ```bash
   git clone https://github.com/maniraja7806-afk/gogogaga-desktop.git
   cd gogogaga-desktop
   ```
3. Restore and build:
   ```powershell
   dotnet restore GogoGaga.sln
   dotnet build GogoGaga.sln -c Release
   ```
4. Run all tests:
   ```powershell
   dotnet test GogoGaga.sln -c Release
   ```

## Guidelines

- Follow the modular architecture (`Domain`, `Core`, `Data`, `Windows`, `Mascot`, `FileTransfer`, `Modules`, `App`).
- Keep UI logic in ViewModels (`CommunityToolkit.Mvvm`) and views clean.
- Never hardcode API keys or secrets.
- Never add webcam/biometric tracking or silent file uploads.
- Include unit or integration tests for new features or bug fixes.
- Ensure `dotnet test` passes before opening a pull request.

## License

By contributing, you agree that your contributions will be licensed under the MIT License (`LICENSE`).
