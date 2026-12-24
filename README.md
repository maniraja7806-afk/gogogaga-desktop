# GogoGaga

**Your Desktop, Your Companion.**

GogoGaga (`v3.1.0`) is a native Windows 10 and Windows 11 desktop companion inspired by Dynamic Island aesthetics and built with **C# / .NET 8 (`net8.0-windows10.0.19041.0`)**, **WPF + XAML**, **CommunityToolkit.Mvvm**, **Win32/WinRT system integrations**, **ASP.NET Core (`Kestrel`)**, **NAudio**, and **SQLite** (versioned Schema V1–V12).

Designed around **"More capability. Less clutter."**, GogoGaga pairs an expressive, cursor-following animated mascot notch with an expanded in-place command centre and a full desktop workspace suite—without replacing native Windows ergonomics, spying via webcams, or leaking data to external servers.

---

## Table of Contents

- [Core Features](#core-features)
- [Mascot & Notch Experience](#mascot--notch-experience)
- [Dashboard Navigation](#dashboard-navigation)
- [Solution Architecture](#solution-architecture)
- [Technology Stack](#technology-stack)
- [Build, Test & Package from Source](#build-test--package-from-source)
- [Installation (Windows 10 / 11)](#installation-windows-10--11)
- [Keyboard Shortcuts & Gestures](#keyboard-shortcuts--gestures)
- [Privacy & Security Commitments](#privacy--security-commitments)
- [License](#license)

---

## Core Features

### 1. Dynamic Floating Notch & Coordinated Morph Animation
- **Dual Dynamic Compact States**:
  - **Eye-Only Mode (`118 × 36` DIP)**: Minimalist compact dark pill framing only the animated mascot eyes.
  - **System Status Mode (`196 × 38` DIP)**: Clean compact bar displaying real-time clock, Windows battery percentage, battery fill gauge, and charging bolt indicator (`⚡`).
- **Coordinated 120 Hz Morph Transition (`FloatingIslandAnimationController`)**: Single synchronized `Storyboard` (`280 ms` expand / `260 ms` collapse, unified `CubicEase.EaseInOut`) animating width, height, horizontal position offset, corner radius, content opacity, and top-anchored scale together—eliminating intermediate horizontal stretching and supporting seamless mid-flight reversal.
- **Exact Notch Shape Fidelity**: `Notch` and `Line` styles attach flush to the top screen edge with sharp top corners and smooth lower corners (`CornerRadius(0, 0, R, R)`), while `Island` renders a floating capsule below the top edge (`CornerRadius(R)`).
- **Free Horizontal Multi-Monitor Positioning (`IslandPositioningService`)**: Drag directly on desktop (`0%` Far Left through `100%` Far Right) with optional edge/centre snapping (`Off`, `Gentle`, `Normal`, `Magnetic`), Position Lock, quick alignment presets in **Notch Studio**, PerMonitorV2 DPI scaling, and permanent per-monitor SQLite persistence (`monitor_positions`) across restarts, sleep, hibernation, and display unlock (`SessionSwitch`).
- **14 Animated Edge Light Effects (`NotchEdgeLightControl`)**: *Breathing, Comet, Rainbow, Running Border, Aurora, Neon Pulse, Color Cycle, Sparkle, Gradient Flow, Wave, Scanner, Twin Comets, Static Glow*, and *Color Breathing* across customizable speeds, colours, intensities, and triggers.
- **Expanded In-Place Command Centre**: Expand via single click (or optional hover) to access **Home**, **Clipboard**, **Notes**, **Focus**, **System**, **Alerts**, **Music**, **File Shelf**, **Weather**, **Settings**, and a drag-and-drop **Customizable Bottom Navigation Bar**.

### 2. Animated Mascot & 14 Eye Styles (`GogoMascotControl`)
- **Natural Cursor-Following Physics (`NaturalEyeMovementEngine`)**: Uses Win32 `GetCursorPos` screen coordinates only (never webcam/camera). Supports independent left/right pupil vectors, boundary clamping within shape geometry, smooth pursuit interpolation, velocity anticipation, fixation micro-saccades, binocular convergence, variable blinking with double-blinks, and selectable tracking presets (*Natural, Expressive, Calm, Custom*).
- **14 Distinct Procedural Eye Styles**: *Lumi, Bubble, Honey, Jade, Galaxy, Neon, Anime, Pixel, Cyber, Crystal, Heart, Flame, Ocean*, and *Shadow*.
- **Reference Mascot & Appearance Studio (`EyeAppearanceEditorControl`)**: Customize the horizontal oval container (fill, inner glow, border colour/opacity, outer glow), left/right eye outer rings, halos, gradients, pupils, highlights, and upper decorative bubbles with linked or independent colour controls, HSV/HEX/RGB pickers, built-in themes, JSON preset import/export, `Apply` live preview, and `Save Changes`.
- **8 Mascot Skins & 6 Personalities**: *Cute, Minimal, Futuristic, Robot, Neon, Cyber, Playful, Pro* skins, 17 animated expressions, and *Calm, Playful, Curious, Professional, Energetic, Sleepy* personalities that react to desktop events.

### 3. Productivity, Media, System Telemetry & File Utilities
- **Music & System-Wide Media Detection (`WindowsSystemMediaService` + `MusicPlayerService`)**: Automatic WinRT SMTC detection for Spotify, browsers, and media players alongside a local `NAudio` player—showing album artwork, source app badge, elapsed/duration progress, seek slider, volume control, and playback controls in both the expanded notch and full Music Player view.
- **Intelligent Clipboard History (`ClipboardMonitorService`)**: Native `WM_CLIPBOARDUPDATE` listener capturing text, rich text, URLs, snippets, PNG images (with `W×H` resolution), and file drop lists; includes secret/password exclusion (`SensitiveContentFilter`), pinning (`★ Pinned`), category filters, monitor pause/resume, one-click copy, and search inside both the Dashboard and expanded notch.
- **System Monitor & 6-Category Alert Engine (`SystemMonitorService` + `SystemAlertEvaluator`)**: Real-time Windows CPU, Memory, Multi-drive Disk, Wi-Fi status (SSID/signal/throughput without passwords), native Win32 `GetSystemPowerStatus` Battery telemetry, CoreAudio volume/microphone state, 60-second history charts, Top CPU/Memory/Disk process table with protected-process End Task guard, and cooldown/recovery alerts across **System, Battery, Storage, Network, Audio, and Application** categories.
- **Smart Notification Center (`SmartNotificationService`)**: Queued compact notch alerts (default `2.0 s`, configurable `1.0–15.0 s`), persistent global **Notification Sound ON/OFF** toggle (`NotificationSoundEnabled`), tone selection, Do Not Disturb, Quiet Hours, and categorized history.
- **Focus Radar & Pomodoro Timer**: Opt-in foreground app tracking (`FocusTrackingService`), manual *Productive / Distracting / Neutral* app categories, daily/weekly charts, and Countdown / Stopwatch / Pomodoro timers.
- **Smart File Shelf & GogoGaga Drop (`GogoDropServer`)**: Non-destructive file parking tray (`DragOver`/`Drop` in & out), expiration alerts, and local Wi-Fi file transfer + cross-device clipboard sync over ASP.NET Core `Kestrel` with QR pairing and SHA-256 hashed device tokens.
- **Universal File Converter (`ImageConverterService`)**: Non-destructive local batch conversions with per-source compatibility checks across:
  - **Images** (WIC): `PNG`, `JPG`, `BMP`, `TIFF`, `GIF` (decode support also includes `ICO`)
  - **Documents**: `TXT`, `MD`, `HTML`, `RTF`, plus `.docx` text extraction
  - **Structured Data**: `CSV`, `JSON`, `XML`, `HTML`, `TXT`, plus `.xlsx` sheet extraction
- **Additional Built-In Tools**: Notes & Checklists, Calendar & Reminders, Weather (Open-Meteo + cache) & Unit/Currency Converter, Scientific Calculator, Developer Utilities (JSON/Base64/JWT/Hash/Regex/UUID), Mini Widgets Studio (18 widgets), Personalization Profiles, Desktop Edge Gestures, Battery & Performance Saver, Module Manager, Desktop Integrations, Backup & Restore (`PRAGMA integrity_check` SQLite backups + JSON export), Unified Dark & Light Themes, and Edge-style Minimize/Maximize/Close window controls.

---

## Dashboard Navigation

`DashboardWindow` uses a clean, flat vertical scrollable sidebar (with collapsible icon-only toggle and explicit Dark/Light contrast):

`Overview` · `Mascot Studio` · `Notch Studio` · `Mini Widgets` · `Clipboard` · `Notes` · `Focus Radar` · `Calendar` · `File Shelf` · `GogoGaga Drop` · `File Converter` · `Music Player` · `Weather & Converter` · `Calculator & Timer` · `Developer Utilities` · `System Monitor` · `Notifications` · `Cross-Device Clip` · `Battery Saver` · `Profiles` · `Edge Gestures` · `Desktop Integrations` · `Module Manager` · `Backup & Restore` · `Settings`

---

## Solution Architecture

```text
gogogaga-desktop/
├── assets/                   # Icons, default branding & visual assets
├── docs/                     # Architecture, build, user guide & security docs
├── installer/                # WiX v4 Package.wxs, install.ps1 & uninstall.ps1
├── scripts/                  # build.ps1 & package.ps1 (win-x64 publish, ZIP, MSI)
├── src/
│   ├── GogoGaga.Domain/      # Models, enums (EyeStyle, NotchVisualStyle, CustomizationProfile)
│   ├── GogoGaga.Core/        # Paths, interfaces, ActivityBus, security filters
│   ├── GogoGaga.Data/        # SQLite repository & Schema V1–V12 migrations
│   ├── GogoGaga.Windows/     # Win32/WinRT P/Invoke, SMTC media, clipboard, metrics, file converter
│   ├── GogoGaga.Animations/  # Coordinated 120 Hz Storyboard controller & helpers
│   ├── GogoGaga.Mascot/      # NaturalEyeMovementEngine & 14-style vector/canvas renderer
│   ├── GogoGaga.FileTransfer/# Kestrel Wi-Fi Drop HTTP/QR transfer server
│   ├── GogoGaga.Modules/     # MVVM ViewModels & companion/alert/positioning services
│   ├── GogoGaga.UI/          # Shared Dark/Light themes, Edge Light control, gauges, scroll behaviors
│   └── GogoGaga.App/         # WPF host application, IslandWindow, DashboardWindow & all Views
└── tests/
    ├── GogoGaga.UnitTests/        # 74 unit & STA WPF rendering/behavior tests (xUnit)
    └── GogoGaga.IntegrationTests/ # 16 SQLite migration, persistence & service integration tests
```

---

## Technology Stack

- **Runtime & UI**: C# / .NET 8 (`net8.0` & `net8.0-windows10.0.19041.0`), WPF + XAML (`PerMonitorV2` DPI aware), `CommunityToolkit.Mvvm` `8.3.2`, `Microsoft.Extensions.DependencyInjection` `8.0.1`
- **Database**: `Microsoft.Data.Sqlite` with WAL mode & automatic Schema V1–V12 migrations + pre-upgrade snapshots
- **Networking & QR**: ASP.NET Core `Kestrel`, `QRCoder` `1.6.0`, `ZXing.Net` `0.16.9`
- **Audio & Media**: `NAudio` `2.2.1`, `TagLibSharp` `2.3.0`, `System.Speech` `8.0.0`, Windows Runtime SMTC
- **Logging & Testing**: `Serilog` `4.1.0`, `xUnit`
- **Packaging**: WiX Toolset (`installer/Package.wxs`) & self-contained `win-x64` `.zip` / `.msi` builder (`scripts/package.ps1`)

---

## Build, Test & Package from Source

### Prerequisites
- Windows 10 (build `19041+`) or Windows 11 (`x64`)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`8.0.x`)
- Optional for `.msi` creation: [WiX Toolset CLI](https://wixtoolset.org/) (`dotnet tool install --global wix`)

### Commands
```powershell
git clone https://github.com/maniraja7806-afk/gogogaga-desktop.git
cd gogogaga-desktop

dotnet restore GogoGaga.sln
dotnet restore src\GogoGaga.App\GogoGaga.App.csproj -r win-x64

# Release build (0 warnings, 0 errors)
dotnet build GogoGaga.sln -c Release --no-restore

# Run all 90 tests (74 UnitTests + 16 IntegrationTests)
dotnet test GogoGaga.sln -c Release --no-build

# Publish self-contained win-x64 binary + ZIP + MSI installer
.\scripts\package.ps1 -Version "3.1.0"
```

Outputs are generated in:
- `publish\win-x64\GogoGaga.exe`
- `installer\bin\GogoGaga-3.1.0-win-x64.zip`
- `installer\bin\GogoGaga-3.1.0-win-x64.msi` (when `wix` is installed)

---

## Installation (Windows 10 / 11)

1. Run **`GogoGaga-3.1.0-win-x64.msi`** (per-user install into `%LocalAppData%\GogoGaga` with Start Menu & Desktop shortcuts), or extract **`GogoGaga-3.1.0-win-x64.zip`** and launch `GogoGaga.exe`.
2. Right-click the floating notch or system tray icon at any time to open the full Dashboard, Studios, Settings, or Eye/Edge Light toggles.
3. Uninstall anytime via Windows **Installed Apps** or `installer\uninstall.ps1`.

---

## Keyboard Shortcuts & Gestures

| Shortcut / Gesture | Action |
|---|---|
| **Single Left-Click** (compact notch) | Smoothly expand/collapse the Dynamic Island command centre |
| **Left-Click & Drag** (compact notch) | Freely reposition horizontally across monitor (`0%–100%`) |
| **Right-Click** (notch) | Open quick context menu (Expand, Pin, Studios, Settings, Eye-Only, Eyes, Edge Light) |
| **`Ctrl + Alt + G`** | Global hotkey to show / toggle the floating notch (customizable in Settings) |
| **`Scroll Wheel`** (over compact notch) | Adjust Windows master output volume (ignored when expanded so in-panel scrolling is uninterrupted) |
| **Top-Center Edge Reveal** | Move cursor to top screen edge to reveal hidden notch when enabled |
| **Drag File onto Notch** | Drop files straight onto File Shelf or GogoGaga Drop |

---

## Privacy & Security Commitments

- **100% Local-First**: Settings, notes, clipboard history, presets, and focus logs stay in local SQLite (`PRAGMA journal_mode=WAL`)—no telemetry or hidden uploads.
- **No Camera / Biometric Tracking**: Mascot eyes read mouse screen coordinates via `GetCursorPos` only.
- **Explicit Consent Gates**: Active foreground app tracking (Focus Radar), LAN cross-device clipboard sync, voice typing, and scheduled profile switching remain opt-in.
- **Safe File & Process Controls**: Sensitive clipboard patterns are excluded automatically (`ExcludeSensitiveClipboard`), File Shelf never deletes original user files, critical OS processes are protected from End Task, and LAN pairing uses hashed session tokens (`SHA-256`).

---

## License

This software is licensed under the **MIT License**.

Permission is granted to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software subject to the copyright and permission notice included in [LICENSE](LICENSE). Copyright (c) 2026 `maniraja7806-afk`.
