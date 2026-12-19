# GogoGaga

**Your Desktop, Your Companion.**

GogoGaga is a native Windows 10/11 desktop companion inspired by Dynamic Island and crafted with C#, .NET 8 (`net8.0-windows10.0.19041.0`), WinRT SMTC, WPF, SQLite (schema v7), NAudio, and ASP.NET Core. It combines a vertical portrait Mascot Notch, optional slim horizontal Status Notch, automatic system-wide media detection & direct external media controls, native `WM_CLIPBOARDUPDATE` monitoring (text, rich text, links, images, files), 13-category Settings, `NaturalEyeMovementEngine` cursor-following mascot, free horizontal multi-monitor positioning, Custom Message Banners, Screen Time with OS idle detection, Image File Converter, Game Mode click-through HUD, opt-in AI Coding Activity Monitor, Analytics & Revenue Connectors, Module Manager, GogoGaga Drop, and verified SQLite backup/restore.

---

## Core & Ultimate Companion Features

1. **Free Horizontal Island Positioning (`IslandPositioningService`)**: Drag the floating island horizontally anywhere on screen (`0%` Far Left through `100%` Far Right) with zero-jump relative cursor offset, optional smart edge/centre snapping (`Off/Gentle/Normal/Magnetic`), Position Lock, quick alignment buttons & slider in **Notch Studio → Display & Position**, and permanent per-monitor SQLite persistence (`monitor_positions`) restored before window show across restarts, sleep, hibernate, and display changes.
2. **Natural Eye Movement Engine (`NaturalEyeMovementEngine`) & Calibration Studio**: Smooth pursuit, velocity-based anticipation, controlled saccades, fixation micro-saccades, binocular convergence on near targets, shape-specific pupil clipping (`Pill`, `Circle`, `Oval`, `Almond`, `CatSlit`, `RoundedRect`, `Hexagon`), realistic variable blinking with double-blinks, `Natural / Expressive / Calm / Custom` presets, and a live 60 FPS `CompositionTarget.Rendering` calibration visualizer.
3. **Intelligent Desktop Companion**: Cursor-following animated mascot (`GetCursorPos`), 14 unique procedural eye styles (*Lumi, Bubble, Honey, Jade, Galaxy, Neon, Anime, Pixel, Cyber, Crystal, Heart, Flame, Ocean, Shadow*), 17 expressions, 6 selectable personalities (*Calm, Playful, Curious, Professional, Energetic, Sleepy*), cursor-approach awareness, and per-event reaction filters (webcam/camera never used).
4. **Focus Radar**: Opt-in local active foreground app tracking (`GetForegroundProcessName`), daily & weekly summaries, manual app categorization (*Productive, Distracting, Neutral*), Pomodoro/custom focus sessions, daily goals, and optional DND suppression.
5. **App-Specific System & Resource Monitor**: Real Windows readings for **CPU, Memory, Multi-Drive Disk, Wi-Fi (SSID/signal/speeds, no passwords), Battery, CoreAudio Volume & Microphone**, 60-second scrolling history graphs (Min/Max/Avg/Current), **Top 10 CPU / Memory / Disk Processes**, Browser process grouping banner, and protected-process safe End Task confirmation.
6. **Smart Notification Center**: Per-app notification history, category filters (*System, Applications, Reminders, Downloads, FileTransfer, Battery, Performance, Calendar, Timer, Task*), Do Not Disturb with priority bypass, selectable notification sounds, and mark-read/delete controls.
7. **Universal Command Palette (`Ctrl+Space`)**: Floating launcher searching installed Windows apps, custom shortcuts, files/folders (respecting private exclusions), notes, bookmarks, GogoGaga modules, `ms-settings:` pages, live math calculations, and instant commands (`open downloads`, `timer 25 minutes`, `volume 50`, `note ...`, `search github ...`, `cpu status`, `battery status`) with favorites & recents.
8. **Smart File Drop 2.0 (File Shelf)**: Windows Explorer drag-in & drag-out, named collections, configurable expiration policies (`Never, 1h, 6h, 24h, 7d, Custom`) with warnings, missing-file detection, and one-click Share to Phone via GogoGaga Drop without ever deleting original disk files.
9. **Dynamic Island Application Integrations**: Real-time island integrations for Music (with album artwork & controls), Windows Downloads folder watcher, GogoGaga Drop progress & cancel, Timer Pause/Resume/Stop, Battery alerts, Notifications banner, and Screen Capture/Recording pills—each toggleable independently.
10. **Personalization Profiles**: Built-in **Default, Study, Gaming, Work, Relax, Presentation** profiles plus custom create/duplicate/rename/delete, instant switching, and optional opt-in time-based schedule switching.
11. **Desktop Edge Gestures & Single-Click Island**: Single left-click compact notch expansion with drag-threshold movement separation, smooth 300ms ease-out expansion and 500ms ease-in collapse, right-click context menu, top-center cursor reveal, optional double-click expand, scroll-wheel master volume adjustment over the island, drag-file-to-open-File-Shelf, press-and-hold quick actions, and an interactive **Gesture Testing Pad**.
12. **Battery & Performance Saver**: Automatic battery/AC detection plus manual **Performance / Balanced / Battery Saver** modes throttling GogoGaga's own mascot FPS, monitoring polling intervals, and decorative edge light effects without altering Windows power plans.
13. **Cross-Device Clipboard & Trusted Device Pairing**: Extends GogoGaga Drop over local Wi-Fi (`Kestrel`) with QR pairing, hashed session tokens in SQLite (`paired_devices`), expiration/revocation, and explicit opt-in consent before syncing PC↔Phone text, links, images, or files.
14. **Custom Mascot Creator**: Full 14-style eye customization (size, spacing, iris/pupil ratios, brightness, glow, highlights, reflection, animation speed, blink frequency), mascot shell skins, personality selector, duplicate preset, JSON import/export, and live preview.
15. **Smart Desktop Search**: Instant local search across Documents, PDFs, Images, Videos, Downloads, Folders, Notes, Bookmarks, and Apps with type/date/folder filters, sorting, previews, and **Private Folder Exclusions** that are never read or indexed.
16. **Backup & Restore Centre**: Verified SQLite database backups (`PRAGMA integrity_check`), selective JSON export/restore (Settings/Profiles, Mascots, Notes, Bookmarks, Calendar Reminders), automatic pre-restore recovery snapshots, scheduled backups, history tracking, and confirmation prompts.
17. **GogoGaga Mini Widgets Studio**: 18 configurable live mini widgets (*Digital Clock, World Clock, CPU, Memory, Disk, Wi-Fi, Battery, Volume, Calendar, Focus Timer, Stopwatch, Weather, Music Player, Quick Notes, Clipboard, Network Speed, System Uptime, Upcoming Reminders*) rendered dynamically inside the expanded floating island.
18. **Complete Desktop Utility Suite & Live Studio Preview**: Real-time live preview for all Floating Island settings (compact width/height, corner radius, transparency, horizontal/vertical offsets, monitor index, mascot eyes, topmost, hover expand, auto-collapse, and compact widgets) with Save/Cancel/Reset transactions, **14 animated Edge Light effects** (*Breathing, Comet, Rainbow, Running Border, Aurora, Neon Pulse, Color Cycle, Sparkle, Gradient Flow, Wave, Scanner, Double Comet, Static Glow, Color Breathing*) across 4 speeds and 5 triggers, unified Dark & Light themes for all controls/popups, Clipboard History Manager, Notes & Checklists, Bookmarks & Search, Weather (offline cached), Unit & Currency Converter, Scientific Calculator, Calendar & Reminders, Local Music Player, Screenshot & Screen Recorder, Developer Utilities, File Hash Checker, World Clock, TTS, and Voice Typing (opt-in).

---

## Navigation Structure

`DashboardWindow` organizes all workspaces into 6 collapsible sidebar groups:
- **Home**: Overview, Mascot Studio, Mini Widgets, Additional Modules
- **Productivity**: Clipboard, Notes, Links & Search, Focus Radar, Calendar, Command Palette
- **Files**: File Shelf, GogoGaga Drop, Cross-Device Clip, Smart Search, Backup & Restore
- **System**: System Monitor, Notifications, Battery Saver, Desktop Integrations
- **Personalization**: Notch Studio, Profiles, Edge Gestures, Settings & Studio
- **Utilities**: Music Player, Weather & Converter, Calculator & Timer, Developer Utilities, Capture & System, Files, Apps & Extras

---

## Technology Stack

- **Language & Framework**: C# / .NET 8 (`net8.0` & `net8.0-windows`)
- **UI**: WPF + XAML + `CommunityToolkit.Mvvm`
- **Database**: SQLite (`Microsoft.Data.Sqlite`) with versioned migrations (Schema V1–V7 + pre-V7 auto-backup) and repository pattern
- **Networking & QR**: ASP.NET Core Minimal API (`Kestrel`), `QRCoder`, `ZXing.Net`
- **Audio & Media**: `NAudio`, `TagLibSharp`, `System.Speech`
- **Logging & Testing**: `Serilog`, `xUnit`
- **Packaging**: WiX Toolset (`installer/Package.wxs`) & self-contained `win-x64` bundle (`scripts/package.ps1`)

---

## Installation & Launch

### From Local Package / MSI Installer
1. Build or locate `installer/bin/GogoGaga-2.4.0-win-x64.msi` (or portable `installer/bin/GogoGaga-2.4.0-win-x64.zip`).
2. Run the `.msi` installer (per-user install to `%LocalAppData%\GogoGaga` with Start Menu & Desktop shortcuts), or extract the `.zip` and run `GogoGaga.exe`.
3. To uninstall, remove **GogoGaga** via Windows Installed Apps or run `uninstall.ps1`.

### Build & Test from Source
```powershell
git clone https://github.com/maniraja7806-afk/gogogaga-desktop.git
cd gogogaga-desktop
dotnet restore GogoGaga.sln
dotnet restore src\GogoGaga.App\GogoGaga.App.csproj -r win-x64
dotnet build GogoGaga.sln -c Release --no-restore
dotnet test GogoGaga.sln -c Release --no-build
```

Create the Release `.zip` and `.msi`:
```powershell
.\scripts\package.ps1 -Version "2.2.0"
```

---

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl + Alt + G` | Toggle / expand floating desktop island (customizable in Settings) |
| `Ctrl + Space` | Open Universal Command Palette anywhere on Windows |
| `Scroll Wheel` (over Island) | Adjust Windows master output volume (when Edge Gestures volume scroll is enabled) |
| `Enter` / `Up` / `Down` | Navigate and execute results inside Command Palette |
| `Esc` | Dismiss Command Palette or Screenshot/Color Picker overlay |

---

## Privacy & Security

- **100% Local-First**: No hidden telemetry or cloud uploads.
- **No Camera / Biometric Tracking**: Mascot eyes track Windows mouse cursor coordinates (`GetCursorPos`) only.
- **Explicit Consent Gates**: Active foreground app tracking (Focus Radar), cross-device LAN clipboard sync, microphone Voice Typing, and scheduled profile switching are all disabled by default until explicitly enabled by the user.
- **Private Folder Exclusions**: Smart Desktop Search and Command Palette skip user-excluded folders completely.
- **Safe File & Process Handling**: Clearing File Shelf never deletes original user files on disk; End Task requires explicit confirmation and protects critical Windows processes; paired device tokens are stored as SHA-256 hashes (`TokenHash`); Wi-Fi passwords are never read or exposed.

---

## License

This project is licensed under the **MIT License** — see [LICENSE](LICENSE) for full terms. Copyright (c) 2026 `maniraja7806-afk`.
