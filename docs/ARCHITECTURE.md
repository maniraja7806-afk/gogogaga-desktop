# GogoGaga Architecture

GogoGaga is structured as a modular .NET 8 WPF desktop solution following MVVM (`CommunityToolkit.Mvvm`), repository persistence (`Microsoft.Data.Sqlite`), and strict separation between domain, Windows interop, mascot physics, local HTTP server, and UI layers.

## Solution Layout

| Project | Target | Responsibility |
|---|---|---|
| `GogoGaga.Domain` | `net8.0` | Entities, enums (`EyeStyle`, `MascotExpression`, `MascotSkin`), and configuration models |
| `GogoGaga.Core` | `net8.0` | Service interfaces (`IStorageRepository`, `ISettingsService`, `INotificationService`), `ActivityBus`, `SensitiveContentFilter`, `UnitConverterEngine`, `ScientificCalculatorEngine`, `DeveloperToolsEngine` |
| `GogoGaga.Data` | `net8.0` | SQLite schema migrations (`DatabaseMigrator`), seeded defaults (`BuiltInDefaults`), `SqliteStorageRepository`, `SettingsService` |
| `GogoGaga.Windows` | `net8.0-windows` | Win32 interop (`GetCursorPos`, `AddClipboardFormatListener`, `RegisterHotKey`, `EnumWindows`, `GetSystemTimes`, `SHGetFileInfo`), `ScreenCaptureAndRecordingService`, `LocalSpeechService`, `WindowsControlService` |
| `GogoGaga.Animations` | `net8.0-windows` | Smooth WPF animation helpers (`AnimationHelpers`) |
| `GogoGaga.Mascot` | `net8.0-windows` | `EyeGazePhysics` (bounded elliptical cursor-following), `MascotEngineController` (blinking, expressions, activity reactions), `GogoMascotControl` (vector `DrawingContext` renderer for 15 eye styles, 16 expressions, 9 skins) |
| `GogoGaga.FileTransfer` | `net8.0` | `GogoDropServer` (ASP.NET Core Kestrel local Wi-Fi HTTP server, token auth, QR generation via `QRCoder`, upload/download progress, cancellation) |
| `GogoGaga.Modules` | `net8.0-windows` | Feature services (`WeatherService`, `CurrencyRateService`, `MusicPlayerService`, `QrCodeUtility`, `NotificationService`) and all MVVM ViewModels |
| `GogoGaga.UI` | `net8.0-windows` | `ThemeManager` (dynamic Dark/Light + custom accent colour), shared XAML styles, value converters |
| `GogoGaga.App` | `net8.0-windows` (`WinExe`) | DI container, `NotifyIcon` tray host, `IslandWindow`, `DashboardWindow`, `RegionOverlayWindow`, and 15 modular XAML `UserControl` views |
| `GogoGaga.UnitTests` | `net8.0-windows` | xUnit unit tests for mascot physics, converters, calculator, developer tools, and security filters |
| `GogoGaga.IntegrationTests` | `net8.0-windows` | xUnit integration tests for SQLite migrations/backup, GogoGaga Drop HTTP endpoints, and weather/currency offline caching |

## Event & Reaction Flow

```
User / Windows Event (Clipboard, Timer, Music, Drop Transfer)
        │
        ▼
   IActivityBus.Publish(AppActivityEvent)
        │
        ▼
MascotEngineController ──▶ State.ActiveExpression ──▶ GogoMascotControl.OnRender
```
