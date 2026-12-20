# MYREC

A small always-on-top bar for Windows 11 that works as a **replay buffer** ("Wiederholungsbuffer") and a **simple screen recorder**. One portable `MYREC.exe`, no install. Everything is saved as **MP4**.

## The bar (left to right)

| Element | What it does |
|---|---|
| ⤓ Save replay | Saves the last *N* seconds of the replay buffer as MP4 (**Ctrl+Shift+F9**) |
| ▌ big separator | |
| Timer | Recording time; small line below shows REC / PAUSED / buffer state |
| ↺ Restart | Throws away the current recording and starts recording again |
| ● Record | Start recording; while recording it becomes pause, then resume (**Ctrl+Shift+F10**) |
| │ small separator | |
| ✔ Confirm | Stops the recording and saves it as MP4 (**Ctrl+Shift+F11**); greyed out until a recording is running |
| │ small separator | |
| 🔊 Audio | Toggles system audio on/off for saved files (replays and recordings) |
| ▌ big separator | |
| 📁 Folder | Opens the output folder |
| │ small separator | |
| ▦ Gallery | Grid of all saved videos with thumbnails; click one to play it, right-click to show or delete |
| │ small separator | |
| ⚙ Settings | Replay buffer on/off and length (5–300 s), resolution (720p/1080p/1440p), 30/60 fps, capture source, hotkeys, output folder, live preview |
| │ small separator | |
| ⤓ To tray | Hides the bar to the tray icon (click the tray icon to bring it back; hotkeys keep working) |
| │ small separator | |
| 📌 Pin | Keep the bar on top of all windows, or let other windows cover it |
| │ small separator | |
| ✕ Close | Exits MYREC |

Hotkeys can be changed in Settings. Drag the bar by its timer or separators. Right-click the bar or the tray icon for more actions and the log. The look follows the MYSUITE style template.
Clicking the bar does not take focus away from your game.

## Customizing the bar

Settings → **Bar layout** shows a live copy of the bar. Click a button to take it off the bar or put it back, drag to reorder, and drag big or small separators onto the bar as often as you like. Pick **Default layout** or **Minimal layout** as a starting point, and **Horizontal** or **Vertical**. Everything you remove is still in the tray icon menu.

## Language, tutorial and tray

- English and German (Deutsch). The first start follows the Windows language; switch it in Settings → Language and help.
- On first start a short tutorial dims the screen and highlights each part of the bar with a short explanation ("Next step" / "Exit tutorial"). Run it again from Settings or the tray menu.
- Tray icon: click shows or hides the bar, double-click opens Settings, right-click lists every action.

## Capture source

Settings → **Capture**:

- **Whole display**: records everything on the chosen monitor.
- **Game only: detect fullscreen game automatically**: records while a fullscreen or borderless-fullscreen app is the active window (browsers, video players and other common non-games are ignored).
- **Game only: pick the game's exe**: choose from the running apps (or type the exe name). Records that game's window, fullscreen or windowed (client area only, no title bar), while it is the active window.

In both game modes, alt-tabbing out pauses capture and the buffer keeps what was already recorded; capture resumes when you go back to the game. Game-mode files are always 16:9 (720p = 1280×720 etc.), letterboxed if the game window has another shape. System audio is still everything you hear, not only the game.

The **Live preview** in Settings shows a frame from the newest buffer segment, i.e. exactly what is being recorded, updated every second. The bar and the Settings window hide themselves from captures, so they never show up in your videos.

## Games and "always in front"

The bar is a top-most window and re-asserts that every second. It shows over games running in **borderless / windowed** mode, and over most DirectX 11/12 "fullscreen" games on Windows 11 (they use fullscreen optimizations). Games in true **exclusive fullscreen** draw over everything, so the bar can't show there; the hotkeys still work.

## How it works

- Capture: FFmpeg `ddagrab` (Desktop Duplication API), falling back to `gdigrab`. Encoder: NVENC, AMF or Quick Sync when available, otherwise x264.
- System audio: WASAPI loopback (NAudio) piped into FFmpeg as raw PCM.
- FFmpeg writes 1-second MPEG-TS segments to `%LOCALAPPDATA%\MYREC\buffer`. Old segments are deleted once they fall out of the buffer window unless a recording needs them. Saving joins the segments into an MP4 without re-encoding, so saving is near instant.
- Settings are stored in `%LOCALAPPDATA%\MYREC\MYREC.settings.json`. Data from the old name (`%LOCALAPPDATA%\ReplayBar`) or a settings file next to the exe is moved there on first start. Log: `%LOCALAPPDATA%\MYREC\myrec.log`.

Disk use for the buffer is roughly bitrate × buffer length (e.g. 1440p60 at 32 Mbit/s × 300 s ≈ 1.2 GB).

## Building

CI (`.github/workflows/build.yml`) builds on `windows-latest`, appends a gzip'd FFmpeg to the exe, runs a capture self-test (`MYREC.exe --selftest <dir>`), and publishes a release whenever `<Version>` in the csproj is bumped.

Local build on Windows:

```
dotnet publish src/MYREC/MYREC.csproj -c Release -o out
python scripts/append_ffmpeg.py out/MYREC.exe path\to\ffmpeg.exe
```

FFmpeg is the GPL build from [BtbN/FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds).

## License notes

MYREC bundles FFmpeg, built by [BtbN/FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds) (GPL build). FFmpeg is licensed under the GPL; its source code is available at https://ffmpeg.org/download.html and https://github.com/FFmpeg/FFmpeg. NAudio is MIT licensed.
