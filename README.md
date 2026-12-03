<p align="center">
  <img src="docs/images/logo.png" alt="QuickTray" width="72" />
</p>

<h1 align="center">QuickTray</h1>

<p align="center">
  Lightweight, native WPF (.NET 8) Windows tray utility for instant GIFs &amp; volume control.
  <br />
  <a href="https://github.com/JWCow/QuickTray/releases/latest"><strong>Download Standalone EXE</strong></a>
</p>

<p align="center">
  <img src="docs/images/picker.jpg" alt="QuickTray GIPHY Picker" width="440" />
</p>

## Features

- **GIPHY Masonry Picker (`Win + C`)** — Explore, GIF Ideas, Favorites, and My Collection with true aspect-ratio tiling and low-RAM viewport animation.
- **Instant Paste** — Click / `Enter` copies `.gif` URL and auto-pastes (`Ctrl+V`). `Shift+Click` / `Shift+Enter` copies the raw `.gif` file.
- **Volume Control (`Shift + Win + Wheel`)** — Smooth system volume steps with a minimal OSD.
- **In-App Settings & Keybinder (`⚙`)** — Rebind any hotkey live, toggle near-cursor popup, and enable Windows startup.

<p align="center">
  <img src="docs/images/hover-actions.png" alt="Hover Actions" width="240" />
</p>

## Shortcuts

| Key | Action |
| --- | --- |
| `Win + C` | Toggle QuickTray flyout |
| `Shift + Win + Wheel` | Adjust system volume |
| `← ↑ ↓ →` | Navigate GIF grid |
| `Enter` / `Click` | Copy GIF URL & auto-paste |
| `Shift + Enter` / `Shift + Click` | Copy raw GIF file & auto-paste |
| `F` / `Ctrl + D` | Toggle favorite |
| `Ctrl + Tab` / `Alt + 1..4` | Switch tabs |
| `Esc` | Clear search / hide flyout |

## Build from Source

```powershell
dotnet build QuickTray.sln
dotnet run --project src/QuickTray.App
```

User data (`data.json`, `hotkeys.json`) is stored locally in `%APPDATA%\QuickTray\`.
