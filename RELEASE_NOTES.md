Portable replay buffer + screen recorder bar for Windows 11. Download `MYREC.exe` and run it; no install needed.

- Replay buffer up to 300 s, saved as MP4 with one click or a hotkey (default **Ctrl+Shift+F9**, changeable in Settings)
- Manual recording: start/pause (**Ctrl+Shift+F10**), restart, stop & save (**Ctrl+Shift+F11**)
- 720p / 1080p / 1440p at 30 or 60 fps, H.264 on NVIDIA / AMD / Intel GPU when available
- System audio on/off toggle
- **New in 1.4:** the app is now called **MYREC** (your settings and buffer move over automatically), English and German language (Settings → Language and help), a short tutorial on first start that highlights every part of the bar (run it again from Settings or the tray menu), double-click the tray icon to open Settings
- New in 1.3: bar layout editor in Settings (live replica: click to remove/add, drag to reorder, unlimited big/small separators, Default and Minimal presets), vertical bar, pin button to keep the bar on top or not, every action in the tray menu, settings stored in %LOCALAPPDATA%, Settings window no longer always on top
- New in 1.2: MYSUITE redesign (bar, settings, menus, toasts, new icon), video gallery, minimize-to-tray and close buttons, replay buffer on/off checkbox, custom hotkeys; settings no longer lock while recording
- New in 1.1: game-only capture (automatic fullscreen game detection, or pick the game's exe from running apps), live capture preview in Settings, and the bar no longer appears in recordings

The first start takes a few seconds while the bundled FFmpeg is unpacked to `%LOCALAPPDATA%\MYREC`.
Windows SmartScreen may warn because the exe is not code-signed: click "More info" → "Run anyway".

Bundles FFmpeg (GPL build from https://github.com/BtbN/FFmpeg-Builds); FFmpeg source: https://ffmpeg.org/download.html
