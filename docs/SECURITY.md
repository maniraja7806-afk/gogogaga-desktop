# Security & Privacy

GogoGaga is designed as a **local-first** Windows desktop companion.

## Privacy Guarantees
1. **No Camera or Biometric Tracking**: Mascot eye tracking uses Win32 `GetCursorPos` mouse coordinates exclusively. GogoGaga never accesses any webcam or camera.
2. **Explicit Voice Opt-In**: Local Windows Speech Recognition voice typing is disabled by default and only activates when the user explicitly grants consent and clicks Start. A visible `RECORDING (Microphone Active)` status is shown whenever active.
3. **Sensitive Clipboard Exclusion**: `SensitiveContentFilter` blocks common private key blocks, API tokens, and password assignment patterns from being persisted when enabled.
4. **No Hardcoded Secrets**: Weather API keys (if a custom provider is configured) are stored locally in the user's SQLite profile and never committed to source code.
5. **Local Data Storage**: Notes, bookmarks, clipboard history, calendar events, and settings remain in `%LocalAppData%\GogoGaga\gogogaga.db`.

## GogoGaga Drop Local Transfer Security
- **Local Network Binding**: Binds to the local LAN IPv4 interface and loopback only—never exposed to external cloud servers.
- **Cryptographic Session Tokens**: Each session generates a 192-bit random URL-safe token checked with constant-time comparison (`CryptographicOperations.FixedTimeEquals`).
- **Path Traversal Prevention**: Uploaded filenames are stripped and validated via `SensitiveContentFilter.SanitizeFileName` and `IsPathInsideDirectory` before writing to `%UserProfile%\Downloads\GogoGaga Drop`.
- **Configurable File Size Limits & Expiry**: Sessions expire automatically after the configured duration or immediately when clicking Stop Sharing.
