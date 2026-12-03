# QuickTray

Lightweight, modular Windows 11/10 system tray utility built with Pure Native WPF (.NET 8).

## Architecture

- `src/QuickTray.App` — Tray host, Win32 global keyboard/mouse hook engine (`WH_KEYBOARD_LL` / `WH_MOUSE_LL`), action registry, and flyout shell
- **Modules:**
  - **Volume** — `Shift + Win + Wheel` system volume control with subtle on-screen OSD
  - **GIPHY Picker** — `Win + C` keyboard-first GIF search, favorites, collections, URL & raw GIF copy + auto-paste

## User Data

All personal favorites, collections, settings, and hotkey bindings are stored locally in `%APPDATA%\QuickTray\` (never in the repository).
