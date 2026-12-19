# ReplayBar

A small always-on-top bar for Windows 11 that works as a **replay buffer** ("Wiederholungsbuffer") and a **simple screen recorder**. One portable `ReplayBar.exe`, no install. Everything is saved as **MP4**.

## The bar (left to right)

| Element | What it does |
|---|---|
| ⤓ Save replay | Saves the last *N* seconds of the replay buffer as MP4 (**Ctrl+Shift+F9**) |
| ▌ big separator | |
| Timer | Recording time; small line below shows REC / PAUSED / buffer state |
| ⏪ Restart | Throws away the current recording and starts recording again |
| ● Record | Start recording; while recording it becomes pause, then resume (**Ctrl+Shift+F10**) |
| │ small separator | |
| ✔ Confirm | Stops the recording and saves it as MP4 (**Ctrl+Shift+F11**) |
| │ small separator | |
| 🔊 Audio | Toggles system audio on/off for saved files (replays and recordings) |
| ▌ big separator | |
| 📁 Folder | Opens the output folder |
| │ small separator | |
| ⚙ Settings | Buffer length (0–300 s, 0 = off), resolution (720p/1080p/1440p), 30/60 fps, capture display, output folder |

Drag the bar by its timer or separators. Right-click the bar or the tray icon for Exit and the log.
Clicking the bar does not take focus away from your game.

## Games and "always in front"

The bar is a top-most window and re-asserts that every second. It shows over games running in **borderless / windowed** mode, and over most DirectX 11/12 "fullscreen" games on Windows 11 (they use fullscreen optimizations). Games in true **exclusive fullscreen** draw over everything, so the bar can't show there; the hotkeys still work.

## How it works

- Capture: FFmpeg `ddagrab` (Desktop Duplication API), falling back to `gdigrab`. Encoder: NVENC, AMF or Quick Sync when available, otherwise x264.
- System audio: WASAPI loopback (NAudio) piped into FFmpeg as raw PCM.
- FFmpeg writes 1-second MPEG-TS segments to `%LOCALAPPDATA%\ReplayBar\buffer`. Old segments are deleted once they fall out of the buffer window unless a recording needs them. Saving joins the segments into an MP4 without re-encoding, so saving is near instant.
- Settings are stored in `ReplayBar.settings.json` next to the exe (or in `%LOCALAPPDATA%\ReplayBar` if that folder isn't writable). Log: `%LOCALAPPDATA%\ReplayBar\replaybar.log`.

Disk use for the buffer is roughly bitrate × buffer length (e.g. 1440p60 at 32 Mbit/s × 300 s ≈ 1.2 GB).

## Building

CI (`.github/workflows/build.yml`) builds on `windows-latest`, appends a gzip'd FFmpeg to the exe, runs a capture self-test (`ReplayBar.exe --selftest <dir>`), and publishes a release whenever `<Version>` in the csproj is bumped.

Local build on Windows:

```
dotnet publish src/ReplayBar/ReplayBar.csproj -c Release -o out
python scripts/append_ffmpeg.py out/ReplayBar.exe path\to\ffmpeg.exe
```

FFmpeg is the GPL build from [BtbN/FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds).
