# Changelog

All notable changes to **GogoGaga** will be documented in this file.

## [3.1.0] - 2026-12-23

### Upgraded (Phase 3–15 Polish: Coordinated Notch Morph Animation, Smooth Native Scrolling, Unclipped Mascot Outline, Exact Notch Shape, Skin Customization, In-Place Music & Clipboard, Notification Sound Toggle, Universal File Converter & Flat Sidebar)
- **Coordinated Top-Centre Dynamic Notch Morph Animation (`FloatingIslandAnimationController` + `IslandWindow`)**: Replaced multi-HWND per-frame resizing with one single 120 Hz synchronized `Storyboard` (`280 ms` expand / `260 ms` collapse, unified `CubicEase.EaseInOut`) animating `IslandShell` width, height, horizontal anchor offset, corner radius, top-anchored content scale, and cross-fade simultaneously without stretching into an elongated horizontal capsule or mid-flight jumps.
- **Unblocked Expanded Notch & Nested List Native Scrolling (`IslandWindow` + `SharedStyles.xaml`)**: Stopped root `OnIslandMouseWheel` volume gesture from intercepting mouse-wheel events while expanded, enabled automatic `BubbleNestedWheel` on all `ListBox` and `ListView` styles globally so nested cards never trap page scrolling, and switched `IslandShell` shadow to `RenderingBias="Performance"`.
- **Mascot Eye Outline, Skin Rendering & Eye-Only Fixes (`GogoMascotControl` + `MascotStudioView` + `IslandWindow`)**: Reserved outer stroke/bubble breathing room in `ComputeReferenceScale` and removed `CompactView` vertical clipping (`Margin="10,2"`, `ClipToBounds` removed) so rose/pink/cyan oval outlines stay symmetrical top and bottom when Edge Lighting is OFF; applied `EyeBrightness` and `EyeSpacing` in reference rendering; wired `MascotSkin` enum selector (`Cute`, `Minimal`, `Futuristic`, `Robot`, `Neon`, `Cyber`, `Playful`, `Pro`) and live `Apply` / `Cancel` / `Save Changes` / `Reset Default` actions; and hid `CompactMascot` unconditionally across all layouts when `EyeOnlyMode` is disabled.
- **Exact Top-Edge Notch Shape Symmetry (`IslandWindow` + `NotchEdgeLightControl` + `NotchStudioView`)**: Shared `NotchEdgeLightControl.BuildRoundedRectPath` between the live studio preview and desktop `IslandWindow` so `NotchVisualStyle.Notch` and `Line` render crisp flush `CornerRadius(0, 0, R, R)` top edges matching Preview while `Island` renders uniform rounded corners.
- **Expanded Music Dock & Full In-Place Clipboard Manager (`IslandWindow`)**: Added elapsed/duration labels and volume control slider inside the expanded `Music` page alongside live SMTC artwork/controls, and added **Pin/Unpin**, **Category filtering**, **Monitor Pause/Resume**, **Hide Secrets**, and relative timestamp badges directly inside the expanded `Clipboard` page.
- **Dedicated Notification Sound Toggle (`CustomizationProfile` + Schema V12 + `SmartNotificationService`)**: Added global persistent `NotificationSoundEnabled` setting respected across `SmartNotificationService`, `MascotReactionService`, `TimerProductivityViewModel`, Settings, Notification Center, and inline notch Settings.
- **Minimalist Flat Navigation & Focused Toolset (`DashboardWindow` + `App` + `ModuleManagerViewModel`)**: Replaced 6 nested `<Expander>` categories with one clean vertical scrollable sidebar and removed unused modules (*Links & Search*, *Command Palette*, *Game Mode*, *Custom Banners*, *Settings & Studio* duplicate hub, *AI Coding Monitor*, *Analytics & Revenue*, *Capture & System*, *Files, Apps & Extras*).
- **Universal File Converter (`ImageConverterService` + `FileConverterView`)**: Expanded real non-destructive conversion across **Images** (`PNG`, `JPG`, `BMP`, `TIFF`, `GIF`), **Documents** (`TXT`, `MD`, `HTML`, `RTF`, `DOCX` extraction), and **Structured Data** (`CSV`, `JSON`, `XML`, `XLSX` extraction) with per-source compatibility validation, folder browser, and output opener.

## [3.0.0] - 2026-12-23

### Upgraded (Complete Desktop Companion Reliability, Telemetry, Dynamic Compact Modes & In-Place Navigation)
- **Top-Centre Unlock Positioning & Single-Instance Guard (`App` + `IslandPositioningService` + `IslandWindow`)**: Added single-instance `Mutex` preventing duplicate notch windows on startup/unlock, subscribed to `SystemEvents.SessionSwitch` (`SessionUnlock`/`SessionLock`), debounced display/resume/unlock re-layout (`200 ms`), and aligned flush top notch margins (`0 px` top gap) cleanly across DPI and multi-monitor setups.
- **Anti-Flicker Interaction State Machine (`FloatingIslandInteractionController` + `FloatingIslandAnimationController` + `IslandWindow`)**: Eliminated hover/click expand-collapse flicker by replacing `75 ms` exit grace with `340 ms`, adding explicit click-collapse hover suppression until pointer exits, preventing mid-collapse bounce loops, keeping expanded interior clicks non-collapsing, and collapsing cleanly when clicking outside (`Deactivated`).
- **Real-Time Native OS Battery Monitoring (`Win32Native.GetSystemPowerStatus` + `SystemMonitorService` + `SystemMonitorDashboardViewModel`)**: Replaced static/cached status with native Win32 `GetSystemPowerStatus` parsing exact battery percentage (`0–100%` or graceful `Unavailable` / `AC`), charging/discharging/full/Power Saver states, live `PowerModeChanged` (`StatusChange`) triggers, and immediate refresh on notch expansion.
- **Native Responsive Scrolling & List Virtualization (`SharedStyles.xaml` + `SmoothScrollBehavior` + `ClipboardView` / `NotesView` / `NotificationsCenterView` / `CustomizationStudioView`)**: Restored hardware-composited native Precision Touchpad and mouse-wheel scrolling (disabling global blocking software scroll loop and `CanContentScroll="False"`), enabled `VirtualizingPanel.IsVirtualizing` recycling across lists, eliminated per-second `Drives` UI rebuild thrash, and preserved per-category scroll positions.
- **Expanded Island System Alert Menu (`SystemAlertEvaluator` + Schema V11 + `CustomizationStudioView`)**: Added 6 organized alert categories (**System**, **Battery**, **Storage**, **Network**, **Audio**, **Application**) with per-alert toggles, customizable thresholds, priority & notification behaviour controls, hardware sensor capability checks, cooldowns + hysteresis recovery notices, and a live Alerts feed inside the expanded notch.
- **Dual Dynamic Compact Modes (`Eye Mode` 118×36 vs `System Status Mode` 196×38) & In-Place Navigation Dock**: Tightened Eye Mode compact pill around centered animated mascot eyes with smooth animated transition into System Status Mode (`Clock + Battery % + Icon + ⚡`), and upgraded the expanded Dynamic Island panel into an in-place control centre supporting **Home, Clipboard, Notes, Focus, System, Alerts, Music, File Shelf, Weather, Settings**, and a **drag-and-drop Customizable Bottom Navigation Bar** persisted in SQLite.

## [2.9.0] - 2026-12-19

### Added & Upgraded (Ultra-Smooth Scrolling, Exclusive Eye-Only Notch Mode & Smart Queued Notifications)
- **Ultra-Smooth 60/120 Hz Scrolling & Transitions (`SmoothScrollBehavior` + `AnimationHelpers`)**: Attached frame-rate-independent damped exponential inertia scrolling synced to `CompositionTarget.Rendering` across all application `ScrollViewer`s (`MouseWheel` + precision touchpad panning, excluding text/dropdown popups) plus subtle fade/slide entrance transitions (`AnimatePageEntrance`) when switching Dashboard sections or Settings categories.
- **Exclusive `Eye-Only` Notch Mode (Default ON)**: Added `CustomizationProfile.EyeOnlyMode` (default `true` and enabled via SQLite Schema Migration V10) so the resting `196 × 38` compact notch displays ONLY centered animated mascot eyes — hiding clock, battery, music, timer, weather, CPU, file drop, and notification dot widgets — controllable via **Settings → Mascot & Eyes**, **Notch Studio**, and the **Notch Context Menu**.
- **Smart Temporary Notification Priority Queue (`SmartNotchNotificationQueue` + `IslandWindow`)**: Incoming notifications smoothly replace the animated eyes via fade/slide/scale animations inside `CompactTempNotifHost` (keeping the fixed `196 × 38` notch dimensions constant), stay visible for a customizable duration (**2.0 s default**, configurable **1.0–15.0 s** in **Settings → Notifications** and auto-saved), queue sequentially without overlapping or flickering, and automatically restore the selected animated eyes once the queue drains.

## [2.8.0] - 2026-12-19

### Fixed (Smooth Rounded Notch Corners & Instant 14-Style Eye Design Switching)
- **Eliminated Notch Corner Cuts & Clipped Edge Borders (`IslandWindow` + `NotchEdgeLightControl`)**: Removed the protruding `NotchLeftEar`/`NotchRightEar` triangles and sharp `0,0` top corners, applied uniform continuous `CornerRadius(19)` with unbroken `1 px` `BorderThickness` and matched rounded `IslandShell.Clip`, and clipped `NotchEdgeLightControl` inside its exact rounded inset outline so all four corners render smoothly without gaps, sharp edges, or double-border cuts.
- **Fixed Unchangeable Eye Designs (`GogoMascotControl` + `MascotStudioView` + `CustomizationStudioView`)**: Decoupled the reference oval/bubbles body frame from the interior eye style renderer so selecting any of the **14 animated eye designs** (`Lumi`, `Bubble`, `Honey`, `Jade`, `Galaxy`, `Neon`, `Anime`, `Pixel`, `Cyber`, `Crystal`, `Heart`, `Flame`, `Ocean`, `Shadow`), custom eye shapes, eye colours, glow intensity, or animation styles immediately updates all Studio previews AND the live floating notch without restarting.
- **Clean Idle Compact Layout (`IslandWindow`)**: Stopped displaying idle inactive `Timer`/`Transfer`/`Music` pills simultaneously in Custom layout so the compact `196 × 38` notch never truncates overlapping labels.

## [2.7.0] - 2026-12-19

### Added (Microsoft Edge-Style Dashboard Window Controls)
- **Custom Edge-Inspired Title Bar (`DashboardWindow`)**: Replaced system chrome with `WindowChrome` (`38 px` draggable title bar, native Windows resize borders and Snap support) and three top-right caption buttons in standard order (**Minimize | Maximize / Restore | Close**):
  - **Minimize**: Minimizes only the Dashboard while keeping GogoGaga, the floating mascot notch, SMTC media detection, clipboard listener, and notifications running.
  - **Maximize / Restore**: Uses Win32 `WM_GETMINMAXINFO` (`HandleMaximizeMinMaxInfo`) so maximizing strictly respects the active monitor's Windows taskbar working area across single/multi-monitor DPI setups, switches cleanly between single-square Maximize and twin-square Restore Down icons, and restores exact previous window bounds clamped within visible work areas.
  - **Close**: Displays subtle Windows red hover (`#E81123`) and safely persists valid unsaved Studio changes before hiding only `DashboardWindow` without exiting GogoGaga (`Application.Shutdown` is never called).

## [2.6.0] - 2026-12-19

### Added & Upgraded (Reference-Accurate Mascot Design & Live Colour Customization)
- **Exact Reference Mascot Rendering (`GogoMascotControl`)**: Implemented pixel-accurate fixed-proportion vector rendering matching the reference mascot silhouette: dark horizontal pill/oval container with inner depth radial gradient, subtle cyan outer halo & border, two symmetrical upper-left/upper-right decorative circular bubbles, and two large circular glowing eyes with white outer ring, sky-blue rim halo, blue gradient iris, curved glossy upper sheen, dark cursor-tracking pupil, and dual catchlights.
- **Settings → Mascot → Eye Appearance (`EyeAppearanceEditorControl` + `ColorPickerField`)**: Added an interactive HSV 2D spectrum + Hue bar + HEX + RGB (`0–255`) + Swatch preset colour picker supporting real-time zero-restart customization of:
  - **Main Oval**: Background colour, inner tint, border colour/opacity, glow colour/intensity/radius/opacity.
  - **Left & Right Circular Eyes**: Linked or independent Left/Right outer ring, halo rim, primary & deep iris, pupil, highlight colour, and eye glow settings.
  - **Upper Decorative Bubbles**: Linked or independent Left/Right bubble fill, border colour, and bubble glow settings.
- **Colour Presets & Preset Management (`MascotAppearanceViewModel` + SQLite Schema V9)**: Added 10 colour tint swatches (*Ice Blue*, *Electric Blue*, *Cyan*, *Purple*, *Violet*, *Neon Pink*, *Emerald*, *Gold*, *White*, *Custom*), 5 built-in reference presets (*Original Ice Blue*, *Purple Galaxy*, *Neon Cyan*, *Emerald Glow*, *Golden Eyes*), custom Save/Rename/Delete/Restore defaults, and SQLite Schema Migration V9 persistence across restarts.

## [2.5.0] - 2026-12-19

### Fixed & Polished (Fixed Compact Horizontal Notch Size & Proportion Correction)
- **Fixed Compact Horizontal Notch Dimensions (`196 × 38` DIP, `18 px` corner radius)**: Restored the top-centre compact notch to a slim, non-resizable horizontal pill matching the hardware Dynamic Island silhouette (`CustomizationProfile.FixedCompactWidth = 196`, `FixedCompactHeight = 38`, `FixedCompactCornerRadius = 18`), eliminating the oversized vertical `146×340` resting notch.
- **Window Bounds Lock & Separate Expanded Dimensions**: `IslandWindow` enforces compact `MinWidth`/`MaxWidth`/`MinHeight`/`MaxHeight` locks once collapsed (while unlocking smoothly for `300 ms` expand and `500 ms` collapse animations into the `760 × 384` Bento Expanded View), preventing layout children or notifications from enlarging the compact notch.
- **Compact Live-Activity Truncation**: Music playback, clipboard alerts, timers, file transfers, and recordings inside the compact notch display tight contextual indicators with artwork thumbnails/icons and truncated labels strictly within `196 × 38` without resizing.
- **Removed Obsolete Size Controls & Added Migration V8**: Removed all notch Width, Height, Scale, Shape preset size sliders, and Vertical Mascot toggles from `NotchStudioView`, `CustomizationStudioView`, and context menus while preserving all Free Horizontal Positioning, Edge Snapping, Position Locking, and Multi-Monitor features. SQLite Schema Migration V8 automatically upgrades existing profiles off legacy oversized dimensions while preserving saved positions, themes, and presets.

## [2.4.0] - 2026-12-19

### Added & Upgraded (Ultimate Premium Desktop Companion Release)
- **Windows System-Wide Media Detection (`WindowsSystemMediaService` + Unified `MusicPlayerViewModel`)**: Native WinRT SMTC (`GlobalSystemMediaTransportControlsSessionManager`) automatically detects Spotify, Windows Media Player, Microsoft Edge, Chrome, and any SMTC-compatible media app, displaying live album artwork, title, artist, album, source app badge, extrapolated timeline progress, and real external Play/Pause/Next/Previous/Seek controls with multi-session selection. Preserves the internal `NAudio` player through `MediaControlMode` without playback interference.
- **Native Clipboard Format Upgrades & Notifications (`ClipboardMonitorService`)**: Upgraded `WM_CLIPBOARDUPDATE` listener with File Drop list detection (`File copied` / `N files copied`), Rich Text (`RTF`) capture, shortened domain previews for URLs, inline thumbnails + `Save Image` + `Open Folder` in `ClipboardView`, and privacy-safe notifications that highlight the captured item when clicked.
- **Smart Notification Centre Upgrades**: Added Quiet Hours schedule enforcement (`QuietHoursEnabled`), per-category notification filtering, rapid duplicate coalescing, and configurable display durations (`NotificationToastDurationSeconds`).
- **Screen Time Idle Detection & Sensor Extensions**: Added `GetLastInputInfo` user idle tracking (`ScreenTimeIncludeIdleDetection`) persisted daily in SQLite (`screen_time_daily`) with Pause/Resume controls, plus honest optional Windows GPU Engine & Thermal Zone telemetry in `SystemMonitorService` (`Unavailable` when not exposed by hardware).
- **Custom Message Banner, Image File Converter, AI Coding Monitor, Game Mode HUD, Analytics/Revenue Dashboard & Module Manager**: Added floating non-focus-stealing `CustomBannerWindow`, atomic WIC `ImageConverterService` (PNG ↔ JPG, WebP → PNG/JPG, BMP → PNG), local `AiCodingMonitorService`, anti-cheat-safe click-through `GameModeOverlayWindow`, JSON API + manual SQLite `AnalyticsAndRevenueView`, `ModuleManagerView`, SQLite Schema Migration V7 (with automatic `.pre_v7.bak` snapshot), and all 13 Settings categories in `CustomizationStudioView`.

## [2.3.0] - 2026-12-19

### Redesigned (Premium Minimalist UI/UX Redesign)
- **Vertical Compact Mascot Notch (Primary Resting State)**: Transformed the compact resting notch into a portrait rounded-rectangle dark floating pill (`146×340` px default, `28 px` corner radius) displaying only the centered animated cursor-tracking mascot eyes with zero idle text/button clutter, plus a discreet footer badge only when live events arrive.
- **Optional Slim Horizontal Status Notch**: Added `CompactNotchMode` (`VerticalMascot` / `HorizontalStatus`) with one-click switching in Notch Studio, Settings, and the island context menu for a slim translucent top status pill (`time`, `battery`, and up to 1–2 essential live indicators).
- **Minimalist Expanded Command Centre**: Replaced crowded cards with a slim header (`GogoGaga` + date/time + Pin + Dashboard), single combined System telemetry strip, contextual Music/Timer/Transfer/Alert strips shown only when active, quick note + latest clipboard capture, Weather/Focus snapshot, and a sleek vector icon dock.
- **Minimalist Overview Dashboard & Additional Modules Hub**: Redesigned `OverviewView` with combined System Overview, customizable Quick Access launcher, Live Context cards, and a dedicated `ModulesHubView` (`Additional Modules`) with search filtering across all 26 companion tools and modules.
- **Unified Visual Design System & Animations**: Updated `ThemeManager` & `SharedStyles` to refined Dark (`#080B12`, `#10151F`, `#171E2B`, `#202938`, `#F5F7FC`, `#A4AFC0`, `#293447`, `#8585FF`) and Light (`#F5F7FA`, `#FFFFFF`, `#F0F2F7`, `#172033`, `#657084`, `#DFE4EC`, `#6865E8`) palettes with `ReducedMotion` support and SQLite Migration V6.
- **10-Category Settings Layout**: Organized `CustomizationStudioView` into 10 clean categories (`Appearance`, `Floating Notch`, `Mascot & Eyes`, `Animations`, `Edge Lighting`, `Dashboard`, `Modules`, `Behaviour`, `Privacy`, `About`) while keeping instant live preview, `Save Changes`, `Cancel`, and `Reset Default`.

## [2.2.0] - 2026-12-19

### Fixed & Upgraded (Complete Bug Fix, UI Polish & Interaction Release)
- **Dark & Light Mode Text/Input Visibility**: Added complete, theme-synchronized WPF control templates (`ComboBox`, `ComboBoxItem`, `TextBox`, `PasswordBox`, `CheckBox`, `RadioButton`, `Slider`, `ListBox`, `ListView`, `DataGrid`, `MenuItem`, `ContextMenu`, `ToolTip`, `Calendar`, `DatePicker`) and `SystemColors` popup overrides in `ThemeManager` & `SharedStyles.xaml`.
- **Single-Click Notch Opening & Drag Separation**: Implemented `FloatingIslandInteractionController` so a normal single left-click immediately expands/collapses the island, horizontal drag past system drag threshold repositions without triggering expansion, right-click opens context menu, and double-click deduplicates cleanly.
- **Renamed Eye Style Vayli -> Lumi**: Added `EyeStyleRegistry` and SQLite Migration V4 renaming built-in `Vayli` to **Lumi** while keeping full backward compatibility with saved `builtin-vayli` / `Vayli` presets and profiles.
- **Real-Time Floating Island Live Preview & Save/Cancel/Reset**: Added `ApplyLivePreview`/`CancelPreview` to `SettingsService` and `FloatingIslandSettingsService` so every slider/toggle (`CompactWidth`, `CompactHeight`, `CornerRadius`, `Transparency`, `OffsetX`, `OffsetY`, `MonitorIndex`, `EyesEnabled`, `AlwaysOnTop`, `ExpandOnHover`, `AutoCollapse`, and all 7 compact widgets) updates the live `IslandWindow` immediately without writing to SQLite until Save.
- **14 Animated Edge Light Effects**: Implemented `EdgeLightAnimationService` + `NotchEdgeLightControl` rendering all 14 effects (`Breathing`, `Comet`, `Rainbow`, `Running Border`, `Aurora`, `Neon Pulse`, `Color Cycle`, `Sparkle`, `Gradient Flow`, `Wave`, `Scanner`, `Double Comet`, `Static Glow`, `Color Breathing`), 4 speeds (`Slow`, `Normal`, `Fast`, `Very Fast`), 5 triggers (`Always`, `Hover & Activity`, `Hover`, `Interaction`, `Activity`), hex validation, and all 9 preset colours.
- **Smooth 500 ms Collapse & Hover Boundary Detection**: Added `FloatingIslandAnimationController` with 300 ms Cubic Ease-Out expansion, 500 ms Cubic Ease-In collapse, pointer-bounds grace checking (`HoverExitGraceMs = 75ms`), smooth re-entry reversal, and Pin support.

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
