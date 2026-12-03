# QuickTray Domain Glossary

Canonical terms used across QuickTray's codebase, specs, and discussions.

- **Flyout**: The frameless, topmost, resizable popup window (`Win+C` by default) that hosts QuickTray's active picker or settings view.
- **Explore**: The primary GIPHY search tab, driven by the header search box and recent search chips (falling back to trending when the search box is empty).
- **GIF Ideas**: The discovery tab showing What's Trending alongside clickable topic chips, independent of whatever was typed in Explore.
- **Favorites**: The user's quick-access list of starred GIFs (`F` or `Ctrl+D`), always shown in full without filtering by Explore's search box.
- **My Collection**: The user's curated, persistent GIF library (including imported v1 collections), always shown in full without filtering by Explore's search box.
- **Auto-Paste**: The toggleable behavior that restores focus to the previous foreground window after picking a GIF and sends `Ctrl+V`.
- **Raw GIF Copy**: Downloading the `.gif` binary and placing it on the Windows clipboard as a `FileDrop` list (`Shift+Enter` / `Shift+Click` / hover `GIF` button), rather than copying the `.gif` URL string.
- **Action**: A named, category-grouped capability registered in `ActionRegistry` (e.g., `giphy.toggle`, `volume.mute`, `settings.open`) that can be bound to a hotkey or triggered from the tray menu.
- **Hotkey Binding**: A persisted trigger in `hotkeys.json` mapping a modifier-qualified key or mouse-wheel input (`WheelUp`/`WheelDown`) to an Action.
