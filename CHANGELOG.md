# Changelog

All notable changes to **GogoGaga** will be documented in this file.

## [2.1.0] - 2026-12-18

### Added (Free Horizontal Positioning & Natural Eye Movement Engine)
- **Free Horizontal Multi-Monitor Positioning**: Added `IslandPositioningService` + SQLite v3 migration (`monitor_positions`) enabling zero-jump horizontal dragging anywhere on screen (`0%–100%`), optional edge/centre snapping preview (`SnapStrength`), `Position Lock`, alignment controls in Notch Studio, PerMonitorV2 DPI scaling, primary fallback on monitor disconnect, sleep/resume listeners, and pre-show startup restoration.
- **NaturalEyeMovementEngine**: Upgraded all 14 eye styles with smooth pursuit, saccades, velocity anticipation, fixation micro-saccades, binocular convergence, shape-specific pupil boundary clipping, expression-aware eyelid dynamics, realistic variable/double blinking, `Natural / Expressive / Calm / Custom` presets, and a live `CompositionTarget.Rendering` Eye Calibration Visualizer in Mascot Studio.

## [2.0.0] - 2026-12-18

### Added (Ultimate Desktop Companion — 15 Advanced Upgrades)
- **Intelligent Desktop Companion**: `MascotReactionService` with 6 selectable personalities, per-reaction toggle filters, and cursor-proximity expression reactions.
- **Focus Radar**: Opt-in local active-window app usage tracking, daily/weekly summaries, manual app categorization (`Productive`, `Distracting`, `Neutral`), Pomodoro focus sessions, and daily goals.
- **App-Specific Resource Monitor**: Upgraded `SystemMonitorDashboardViewModel` with Top 10 CPU/Memory/Disk process breakdown, browser process grouping summary, and process search.
- **Smart Notification Center**: `SmartNotificationService` with Do Not Disturb + priority override, sound selector, category/app filters, and individual read/delete actions.
- **Universal Command Palette (`Ctrl+Space`)**: Instant search & action execution across installed apps, files, notes, bookmarks, GogoGaga views, Windows Settings, live math evaluation, and built-in quick commands.
- **Smart File Drop 2.0**: Upgraded File Shelf with named collections, expiration policies, expiration warnings, restore checks, and one-click Share to Phone via GogoGaga Drop.
- **Dynamic Island Integrations**: Toggles for 7 integrations, Windows Downloads folder watcher, expanded album art thumbnail, interactive Timer Pause/Resume/Stop, and Drop transfer cancel.
- **Personalization Profiles**: `ProfileManagementService` with built-in Study/Gaming/Work/Relax/Presentation profiles, custom create/duplicate/rename/delete, and opt-in scheduled switching.
- **Desktop Edge Gestures**: `GestureRecognitionService` supporting top-center reveal, double-click expand, scroll-wheel volume adjustment, hold-for-quick-actions, file drop to File Shelf, move-away collapse, and an interactive Gesture Testing Pad.
- **Battery & Performance Saver**: `PerformanceOptimizationService` with automatic battery throttling and manual `Performance`/`Balanced`/`BatterySaver` modes for GogoGaga animations and polling.
- **Cross-Device Clipboard & Trusted Device Pairing**: LAN QR pairing, hashed SQLite device tokens, expiration/revocation, and explicit consent clipboard sync for text, links, images, and files.
- **Custom Mascot Creator**: Added duplicate preset, personality binding, and skin/shell controls.
- **Smart Desktop Search**: Multi-type/date/folder file search with preview and Private Folder Exclusions.
- **Backup & Restore Centre**: Verified SQLite backups (`PRAGMA integrity_check`), selective JSON backups, automatic pre-restore recovery snapshots, history, and confirmation prompts.
- **Mini Widget Studio & Collapsible Navigation**: 18 live expanded-island mini widgets and 6 collapsible navigation groups in `DashboardWindow`.

## [1.0.0] - 2026-12-18

### Added
- Dynamic Island floating pill, Notch Studio (6 shapes, 4 visibility modes, 3 styles, 3 Edge Light effects), 14 procedural cursor-following eye styles, Live System Monitor with 60s history graphs, complete productivity toolkit, File Shelf, GogoGaga Drop, Music Player, Screenshot/Recorder, Developer/Extra utilities, SQLite storage, xUnit tests, and WiX MSI installer.
