# GogoGaga

**Your Desktop, Your Companion.**

GogoGaga is a native Windows 10/11 desktop companion inspired by the convenience of Dynamic Island, built with C#, .NET 8, WPF, SQLite, NAudio, and ASP.NET Core. It combines a customizable floating desktop island, an expressive animated mascot with cursor-following eyes, a full productivity toolkit, File Shelf drag-and-drop, local Wi-Fi QR file sharing (**GogoGaga Drop**), media playback, system monitoring, and developer utilities.

---

## Key Features

- **Notch Studio, Visibility Modes & Edge Light**:
  - **6 Notch Shapes** (`Default`, `Compact`, `Wide`, `Circular`, `Minimal`, `Dynamic`) + **3 Styles** (`Line`, `Notch`, `Island`) + **5 Resting Layouts** (`EyesOnly`, `Corners`, `Centered`, `ClockOnly`, `Custom`).
  - **4 Visibility Modes** (`Always`, `Smart` over maximized/fullscreen apps, `Minimal` top indicator, `Hidden` with tray/hotkey restore) + multi-display selection (`Primary`, `Secondary`, `All`, `FollowActive`).
  - **Edge Light Effects**: Real animated `Comet`, `Twin Comets`, and `Breathe` outline lighting with 9 preset colours + custom hex picker, `0–100%` intensity, `Slow/Normal/Fast` speed, and `Always` vs `Events & Hover` trigger.
- **Live System Monitor & 60s History**:
  - Real Windows monitoring for **CPU** (total %, model, logical processors), **Memory** (used/available/total GB & %), **Disk** (multi-drive capacity + real-time Read/Write KB/s), **Wi-Fi** (SSID, signal strength, connected/disconnected, down/up KB/s—no passwords exposed), **Battery** (charge %, remaining time, or `"No battery detected"` on desktops), and **Volume** (real Windows CoreAudio master volume slider, mute/unmute, output & microphone devices).
  - **60-Second Scrolling History Graphs** (bounded in-memory ring buffer) with hover tooltips, Min/Max/Avg/Current stats, and **Top Processes** panel (CPU/Memory sort + safe End Task with confirmation).
- **Floating Desktop Island**: Compact black pill eyes-only resting mode with cursor-following eyes, hover (`HoverDelayMs`) or click expansion, `Ctrl+Alt+G` hotkey, Dark/Light themes, custom accent colours, multi-monitor & PerMonitorV2 DPI support, configurable compact system indicators & alerts, and direct file drag-and-drop.
- **Animated Mascot & Eye Studio**:
  - **14 distinct eye styles**: Vayli, Bubble, Honey, Jade, Galaxy, Neon, Anime, Pixel, Cyber, Crystal, Heart, Flame, Ocean, and Shadow — rendered live on both the floating island mascot and interactive 2-column preview cards.
  - **Collapsed eyes-only mode & Eyes ON/OFF**: Displays pure cursor-following eyes in the collapsed notch when idle, switches temporarily for live activities (music, timers, transfers, notifications), and restores the classic compact bar when Eyes are turned OFF.
  - **Cursor-following eye physics**: Smooth, boundary-clamped pupil tracking using mouse coordinates only (no webcam/camera).
  - **16 facial expressions & 9 mascot skins**: Reacts live to real app events (clipboard copy, notes saved, downloads, music playback, timers, notifications).
  - **Live Studio**: Real-time preview, preset creation, rename, delete, JSON import/export, and restore defaults.
- **Complete Productivity Toolkit**:
  - **Clipboard History Manager**: Text, links, and image snapshots with search, pinning, categories, and sensitive-content filtering.
  - **Notes & Checklists**: Autosave while typing, colours, pinning, categories, search, and quick-note entry from the island.
  - **Bookmarks & Quick Search**: Bookmark folders plus Google, YouTube, GitHub, Stack Overflow, DuckDuckGo, and custom search engines.
  - **Weather**: Current, hourly, and 7-day forecast via Open-Meteo (or configurable provider) with SQLite offline fallback cache.
  - **Unit & Currency Converter**: 8 categories with live vs cached currency rate indicator and history.
  - **Calculator, Timers & Calendar**: Scientific calculator, Countdown/Stopwatch/Pomodoro, monthly calendar with recurring reminders.
- **File Management & Wireless Sharing**:
  - **File Shelf**: Drag files in and out of Windows Explorer, shell icons, previews, copy/move, and missing-file detection.
  - **GogoGaga Drop**: QR-paired local Wi-Fi HTTP server (ASP.NET Core Kestrel) with cryptographic tokens, multi-file upload/download, cancel/retry, and history.
  - **File Utilities**: Async search, Windows recent files, folder size calculator, and MD5/SHA1/SHA256/SHA512 hash checker.
- **Media, System & Smart Utilities**:
  - **Local Music Player**: NAudio playback, TagLibSharp album art/metadata, playlists, shuffle, repeat, and island mini-player.
  - **Screenshot & Screen Recording**: Full-screen, active window, interactive region snip, plus FFmpeg / built-in AVI screen recording with Pause/Resume/Stop.
  - **System Monitor & Quick Windows Controls**: CPU, RAM, Disk, Battery, Network, Uptime, and `ms-settings:` shortcuts.
  - **Developer & Extra Utilities**: JSON formatter/validator, Base64, URL, Case converter, UUID, Password, Hash, QR generator & reader, Screen Colour Picker, Image Metadata Viewer, App Launcher, World Clock, Local TTS, Voice Typing (explicit microphone opt-in), Scratchpad, Text Cleaner, and Quick Window Switcher.

---

## Technology Stack

- **Language & Framework**: C# / .NET 8 (`net8.0` & `net8.0-windows`)
- **UI**: WPF + XAML + `CommunityToolkit.Mvvm`
- **Database**: SQLite (`Microsoft.Data.Sqlite`) with versioned migrations and repository pattern
- **Networking & QR**: ASP.NET Core Minimal API (`Kestrel`), `QRCoder`, `ZXing.Net`
- **Audio & Media**: `NAudio`, `TagLibSharp`, `System.Speech`
- **Logging & Testing**: `Serilog`, `xUnit`
- **Packaging**: WiX Toolset (`installer/Package.wxs`) & self-contained `win-x64` bundle (`scripts/package.ps1`)

---

## Architecture

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the full project dependency map and event flow, [docs/FEATURES.md](docs/FEATURES.md) for module details, and [docs/SECURITY.md](docs/SECURITY.md) for privacy guarantees.

---

## Installation & Launch

### From Release / Local Package
1. Download or locate the `win-x64` package (`installer/bin/GogoGaga-1.0.0-win-x64.zip`) or `.msi` installer (`GogoGaga-1.0.0-win-x64.msi` when built on a signing/CI host).
2. Extract the archive and run `installer/install.ps1` (or launch `GogoGaga.exe` directly for portable usage).
3. To uninstall, run `installer/uninstall.ps1` or remove via Windows Installed Apps.

### Build from Source
```powershell
git clone https://github.com/maniraja7806-afk/gogogaga-desktop.git
cd gogogaga-desktop
dotnet restore GogoGaga.sln
dotnet restore src\GogoGaga.App\GogoGaga.App.csproj -r win-x64
dotnet build GogoGaga.sln -c Release --no-restore
dotnet test GogoGaga.sln -c Release --no-build
```

Run the application:
```powershell
.\src\GogoGaga.App\bin\Release\net8.0-windows\win-x64\GogoGaga.exe
```

---

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl + Alt + G` | Toggle / expand floating desktop island (customizable in Settings) |
| `Enter` (Calculator) | Evaluate current mathematical expression |
| `Esc` (Region/Color Overlay) | Cancel screenshot region selection or screen colour picker |

---

## Known Limitations

- **Windows 11 Smart App Control**: Unsigned locally compiled binaries are blocked from execution on systems where Windows 11 Smart App Control is enforced (`0x800711C7`) unless signed with a trusted Authenticode certificate or run in Evaluation/Off mode.
- **Voice Typing**: Requires an active microphone, Windows Speech Recognition language pack, and explicit user consent toggle in Smart Utilities.
- **MP4/WebM Screen Recording**: Uses `ffmpeg` on `PATH` when available; falls back to an uncompressed/MJPEG `.avi` recorder when `ffmpeg` is absent.

---

## Roadmap

- Code-signed MSIX/MSI releases via CI (`GitHub Actions` workflow included in `.github/workflows/release.yml`).
- Plugin system for community island widgets and custom mascot animations.
- Additional localization packs.

---

## Contributing

Contributions are welcome! Please read [CONTRIBUTING.md](CONTRIBUTING.md) before opening a pull request.

---

## License

This project is licensed under the **MIT License** — see [LICENSE](LICENSE) for full terms. Copyright (c) 2026 `maniraja7806-afk`.
