# Medya Oynatıcı (Media Player)

**Medya Oynatıcı** is a lightweight, fast, dark-themed video player built on **libmpv** (the engine behind the mpv
player). It plays everything K-Lite plays without installing any codecs — H.264, HEVC/H.265, AV1, VP9, MPEG-2, VC-1
and more; MKV, MP4, AVI, MOV, WebM, TS … with hardware acceleration.

The window, control bar, menus and dialogs are drawn in the Windows 10 or Windows 11 style and use **your Windows
accent colour**. The interface and the on-screen messages (OSD) follow the Windows language: Turkish or English.

![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D4)
![.NET](https://img.shields.io/badge/.NET%20Framework-4.5%2B-512BD4)
![Engine](https://img.shields.io/badge/engine-libmpv-3B7A57)
![License](https://img.shields.io/badge/license-MIT-green)

## Download

Grab **`Medya Oynatıcı.zip`** from the [Releases](https://github.com/mudoss/Medya-Oynatici/releases) page.

| File | What it is |
| --- | --- |
| `MedyaOynatici-Setup.exe` | Installer: installs to Program Files, Start menu (+ optional desktop) shortcut, *Open with* and *Default apps* registration, uninstall entry in *Settings > Apps*. `/S` = silent install. |
| `MedyaOynatici-Portable.exe` | Single file, no installation. The engine is inside the EXE and extracted next to it into `MedyaOynatici-Veri` on first run. Settings live in `MedyaOynatici.ini` there. |

Windows does not let programs change the default player silently: after installing, pick *Medya Oynatıcı* under
**Settings > Apps > Default apps** (the installer opens that page).

Requirements: 64-bit Windows 10 or 11, .NET Framework 4.5+ (already present), and a GPU driver that provides
`vulkan-1.dll`.

## Screenshot

![Medya Oynatici](screenshot.png)

## Features

- **Plays everything libmpv plays** — hardware-accelerated decoding, MKV/MP4/AVI/MOV/WebM/TS and more.
- **Control bar** — full-width seek bar on top; subtitles, sharpen and info buttons plus time on the left;
  previous / play / next in the middle; volume on the right (mute turns the speaker and slider soft red; maximum 100%).
- **Subtitles** — the CC button toggles subtitles; right-click opens the track menu with **Download subtitle**
  (OpenSubtitles.com). Drag a subtitle file onto the window to open it. V show/hide, J next track,
  F2 / F3 = 250 ms earlier / later, D = download.
- **Subtitle download** — searches by file hash first, then by name; default language Turkish, others can be added;
  the subtitle is saved next to the video as `Video.tr.srt` and loaded at once. Sign in with your OpenSubtitles.com
  username and password (the password is stored encrypted with your Windows account).
- **Sharpen / HDR** — S toggles sharpening; the sparkle button opens strength (5%–200%) and **Exposure**
  (HDR brightness, 0–400 nits) for tone-mapped HDR content.
- **Audio tracks, speed, rotation, frame stepping** — A next track, Ctrl+Up/Down delay, `[` / `]` speed,
  Backspace 1×, R / Shift+R rotate, `.` / `,` frame step.
- **Media info** — I or the (i) button: resolution, container, fps, codecs, channels.
- **Keyboard shortcuts are remappable** — settings window (F4) > *Shortcuts* tab: change, add, clear, reset;
  saved as `KeyMap`. Letter keys match the produced character (works on Turkish ğ / ü as well).
- **Video size** — ğ smaller, ü larger (or `-` / `+` on other keyboards), Ctrl+0 reset; double-click, F, F11 or Enter
  for full screen, Esc leaves. The bar hides when the mouse rests.
- **File handling** — drag one or more videos (or a subtitle) onto the window; O = open, Ctrl+S = screenshot,
  T = always on top.
- **Music mode** and **shaders** support (`MusicMode.cs`, `Shaders.cs`), media-key support, subtitle style settings.
- **Style** — right-click > Style: **Windows 11** (filled Fluent icons, round play button, ring sliders, rounded
  menu, Segoe UI Variable) or **Windows 10** (thin MDL2 icons, native sliders, square menus). Defaults to your
  Windows version; the accent colour is read from Windows and applied live.
- **Explorer thumbnails (Icaros)** — the installer can register Icaros' thumbnail provider (`redist\Icaros`, 64-bit,
  unmodified, see `redist\README.txt`) so MKV and other formats get thumbnails; an existing Icaros (K-Lite) is not
  touched. Removed on uninstall.
- **Subtitle file icons** — the installer gives `.srt .ass .ssa .sub .vtt .sup .idx` the `altyazi.ico` icon (icon
  only, the associated program is not changed) and restores the old one on uninstall.
- **Engine updates** — once a week the player checks the libmpv engine on GitHub
  (shinchiro/mpv-winbuild-cmake) in the background and uses a newer build on the next start. The current engine
  lives in `%APPDATA%\MedyaOynatici\engine` (portable: `MedyaOynatici-Veri\engine`); a broken engine is deleted on
  the next start and the built-in one is used. Turn it off with `EngineAutoUpdate=0`.

## Keyboard shortcuts (defaults)

| Action | Key |
| --- | --- |
| Play / pause | Space, P, play button |
| Seek | Left / Right = 5 s, Shift = 1 s, Ctrl = 30 s, Home = start |
| Volume | Up / Down, mouse wheel, M = mute |
| Previous / next video | B / N (other videos in the folder are queued) |
| Full screen | double-click, F, F11, Enter; Esc leaves |
| Subtitles | V show/hide, J next track, F2 / F3 timing, D download |
| Sharpen / HDR | S, sparkle button |
| Media info | I |
| Video size | ğ / ü (or - / +), Ctrl+0 reset |
| Rotate | R right, Shift+R left |
| Audio track / delay | A, Ctrl+Up / Ctrl+Down |
| Speed | `[` slow, `]` fast, Backspace 1× |
| Frame step | `.` forward, `,` back |
| Open / screenshot / always on top | O, Ctrl+S, T |
| Subtitle and OSD settings | F4 or right-click menu |

All of these can be changed in F4 > *Shortcuts*.

## Build

Double-click `build.bat`. The first run needs internet (the player engine `libmpv-2.dll`, ~30 MB, is downloaded;
`7zr.exe` is fetched to unpack the engine archive). It uses the C# compiler that ships with Windows — no Visual
Studio needed. Results land in `dist`:

| File | Purpose |
| --- | --- |
| `MedyaOynatici-Setup.exe` | Installer (see above) |
| `MedyaOynatici-Portable.exe` | Single-file portable build |

A GitHub Actions workflow (`.github/workflows/build.yml`) runs the same build on every push to `main`.

To pin the engine to a specific version, rename `engine-surum.txt.ornek` to `engine-surum.txt` and write one
mpv-winbuild-cmake release tag (e.g. `20261201`) in it, then delete `build\libmpv-2.dll` and rebuild.

**OpenSubtitles API key:** OpenSubtitles.com asks every program for an API key. Either type it into the *API key*
field of the sign-in window (free: https://www.opensubtitles.com/consumers > New consumer), or put it as a single
line in `opensubtitles-anahtar.txt` next to `build.bat` and rebuild — then the key is embedded in the EXE and the
user is never asked. The file is git-ignored; see `opensubtitles-anahtar.ornek`.

## Notes

- The engine is not part of the source: `libmpv-2.dll` is downloaded during the build from
  github.com/shinchiro/mpv-winbuild-cmake (mpv and FFmpeg builds, GPL/LGPL). This project's own code is MIT.
- Logs: installed build `%APPDATA%\MedyaOynatici`, portable build `MedyaOynatici-Veri` (`app.log`, `mpv.log`,
  `errors.log`).
- Old "Video Player Dark" settings are imported on first run; the installer also cleans the old key.
- Independent open-source project, not affiliated with Microsoft, mpv or OpenSubtitles.

## Project layout

| Path | Purpose |
| --- | --- |
| `src/` | The player: `PlayerForm.cs`, `PlayerBar.cs`, `Mpv.cs`, `Loc.cs`, `Settings.cs`, `Theme.cs`, `Shaders.cs`, `OpenSubtitles.cs`, `SubtitleForm.cs`, `ShortcutPanel.cs`, `MusicMode.cs`, `InfoForm.cs`, `AboutForm.cs`, `Keymap.cs`, `MediaKeys.cs`, `Controls.cs`, `Icons.cs`, `EngineUpdater.cs`, `Native.cs`, `Program.cs` |
| `setup/` | Installer (`Setup.cs`, manifest) |
| `redist/Icaros/` | Icaros thumbnail provider (unmodified) + license |
| `build.bat`, `build.ps1` | Build scripts |
| `opensubtitles-anahtar.ornek` | Example OpenSubtitles API key file |

## License

[MIT](LICENSE) — free to use, modify and redistribute.
