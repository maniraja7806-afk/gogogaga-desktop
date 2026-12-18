# GogoGaga Architecture

GogoGaga is structured as a modular .NET 8 WPF desktop solution following MVVM (`CommunityToolkit.Mvvm`), repository persistence (`Microsoft.Data.Sqlite`), and strict separation between domain, Windows interop, mascot physics, local HTTP server, and UI layers.

## Solution Layout

| Project | Target | Responsibility |
|---|---|---|
| `GogoGaga.Domain` | `net8.0` | Entities, enums (`EyeStyle`, `MascotExpression`, `MascotSkin`), and configuration models |
| `GogoGaga.Core` | `net8.0` | Service interfaces (`IStorageRepository`, `ISettingsService`, `INotificationService`), `ActivityBus`, `SensitiveContentFilter`, `UnitConverterEngine`, `ScientificCalculatorEngine`, `DeveloperToolsEngine` |
| `GogoGaga.Data` | `net8.0` | SQLite schema migrations (`DatabaseMigrator` V1 + V2), seeded defaults (`BuiltInDefaults`), `SqliteStorageRepository`, `SettingsService` |
| `GogoGaga.Windows` | `net8.0-windows` | Win32 interop (`GetCursorPos`, `GetForegroundProcessName`, `AddClipboardFormatListener`, `RegisterHotKey` dual island/palette), `SystemMonitorService`, `WindowsAudioService`, `ScreenCaptureAndRecordingService`, `LocalSpeechService`, `WindowsControlService` |
| `GogoGaga.Animations` | `net8.0-windows` | Smooth WPF animation helpers (`AnimationHelpers`) |
| `GogoGaga.Mascot` | `net8.0-windows` | `EyeGazePhysics` (bounded elliptical cursor-following), `MascotEngineController` (blinking, expressions, reaction gating), `GogoMascotControl` (vector `DrawingContext` renderer for 14 eye styles, 17 expressions, 9 skins) |
| `GogoGaga.FileTransfer` | `net8.0` | `GogoDropServer` (ASP.NET Core Kestrel local Wi-Fi server for file upload/download, `/api/pair`, and consent-gated `/api/clipboard`) |
| `GogoGaga.Modules` | `net8.0-windows` | Feature services (`MascotReactionService`, `FocusTrackingService`, `SmartNotificationService`, `CommandPaletteService`, `DesktopActivityIntegrationService`, `ProfileManagementService`, `GestureRecognitionService`, `PerformanceOptimizationService`, `DevicePairingService`, `DesktopSearchService`, `BackupRestoreService`, `MiniWidgetService`, `WeatherService`, `CurrencyRateService`, `MusicPlayerService`) and all MVVM ViewModels |
| `GogoGaga.UI` | `net8.0-windows` | `ThemeManager` (dynamic Dark/Light + custom accent colour), `NotchEdgeLightControl`, `HistoryLineGraphControl`, shared XAML styles |
| `GogoGaga.App` | `net8.0-windows` (`WinExe`) | DI container, tray host, `IslandWindow`, `CommandPaletteWindow`, `DashboardWindow` (6 collapsible navigation groups), `RegionOverlayWindow`, and 26 modular XAML `UserControl` views |
| `GogoGaga.UnitTests` | `net8.0-windows` | 32 xUnit unit tests covering eye physics, converters, calculator, developer tools, security filters, reactions, File Drop 2.0, Command Palette, Performance Saver, and defaults |
| `GogoGaga.IntegrationTests` | `net8.0-windows` | 7 xUnit integration tests for SQLite V1/V2 migrations, DND notifications, Focus Radar, Profiles, Mini Widgets, Backup/Restore recovery snapshots, Search Exclusions, and Cross-Device Clipboard/Drop HTTP |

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
