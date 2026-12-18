# GogoGaga Features

## 1. Floating Desktop Island (`IslandWindow`)
- Glassmorphic pill anchored at top-center of any selected Windows monitor (multi-monitor & PerMonitorV2 DPI aware).
- Smooth morphing between Compact pill and Expanded card on hover, click, or global hotkey (`Ctrl+Alt+G`).
- Configurable width, height, corner radius, transparency, offset, auto-collapse, always-on-top, and compact widget visibility.
- Supports direct file drag-and-drop onto the island to park files in File Shelf.

## 2. Animated Mascot & Eye Studio (`GogoMascotControl`)
- **14 Eye Design Styles**: Vayli, Bubble, Honey, Jade, Galaxy, Neon, Anime, Pixel, Cyber, Crystal, Heart, Flame, Ocean, and Shadow.
- **Cursor-Following Eye Physics**: Uses mouse screen coordinates only (never camera/webcam), tracks left & right eyes independently, clamps pupils strictly inside eye boundaries, widens Honey pupils & rounds Jade slits as cursor approaches, and supports sensitivity + idle gaze.
- **Eyes ON/OFF & Collapsed Eyes-Only Notch**: When enabled and collapsed with no active live activity, the island displays only the animated cursor-following eyes; active music/timers/transfers/notifications appear temporarily and return to eyes-only when complete.
- **16 Facial Expressions**: Neutral, Happy, Excited, Curious, Surprised, Confused, Sleepy, Thinking, Focused, Relaxed, Sad, Angry, Playful, Loading, Downloading, MusicListening, NotificationReaction.
- **9 Mascot Skins** and **Preset Import/Export/Rename/Delete/Restore**.

## 3. Complete Productivity Toolkit
- **Clipboard History Manager**: Monitors text, links, and images via `AddClipboardFormatListener`, supports search, pin, category filter, delete, copy back, and sensitive-content filtering.
- **Notes & Checklists**: SQLite-backed unlimited notes & checklists with autosave, colours, pinning, categories, search, and quick-note bar in the island.
- **Links & Quick Search**: Bookmark manager with folders + quick search (Google, YouTube, GitHub, Stack Overflow, DuckDuckGo, custom).
- **Weather**: Current + hourly + 7-day forecast via Open-Meteo (or configurable provider URL/key) with offline SQLite cache.
- **Unit & Currency Converter**: 8 categories (`Currency`, `Length`, `Weight`, `Temperature`, `Data Storage`, `Volume`, `Speed`, `Time`), swap, history, and Live vs Cached currency rate indicator.
- **Calculator & Productivity Timers**: Standard/Scientific calculator + Countdown, Stopwatch with laps, and Pomodoro with break notifications.
- **Calendar & Reminders**: Monthly calendar, daily agenda, recurring reminders (`None`, `Daily`, `Weekly`, `Monthly`), and desktop notifications.

## 4. File Management & Wireless Transfer
- **File Shelf**: Genuine Windows Explorer drag-in and drag-out (`DoDragDrop`), shell file icons, image/text previews, copy/move, and missing-file detection.
- **GogoGaga Drop**: Local Wi-Fi QR file transfer powered by embedded ASP.NET Core Kestrel, random session tokens, path sanitization, size limits, multi-file upload/download, cancel/retry, and transfer history.
- **File Utilities**: Async file search, Windows recent files, folder size calculator, MD5/SHA1/SHA256/SHA512 checksum verifier.

## 5. Media, System & Smart Utilities
- **Local Music Player**: NAudio playback + TagLibSharp metadata/artwork, playlists, shuffle, repeat, seek, volume, and island mini-player.
- **Screenshot & Screen Recording**: Full-screen, active-window, and interactive region snip + screen recording (FFmpeg `gdigrab` when installed, or built-in MJPEG AVI fallback) with Pause/Resume/Stop.
- **System Monitor & Quick Windows Controls**: CPU, RAM, Disk, Battery, Network throughput, Uptime, and `ms-settings:` shortcuts.
- **Developer & Extra Utilities**: JSON formatter/validator, Base64, URL encode/decode, Case converter, UUID, Password generator, Hash generator, Text stats & cleaner, QR generator & reader (`ZXing.Net`), Screen Colour Picker, Image Metadata Viewer, App Launcher, World Clock, Local TTS (`System.Speech`), Voice Typing (explicit microphone permission opt-in), and Quick Window Switcher.
