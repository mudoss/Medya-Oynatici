# Medya Oynatici (Media Player)

A lightweight, fast, dark-themed video player built on **libmpv**. It plays everything K-Lite plays without installing
codecs — H.264, HEVC/H.265, AV1, VP9, MPEG-2, VC-1 and more; MKV, MP4, AVI, MOV, WebM, TS — with hardware acceleration.
The window follows the Windows 10 or Windows 11 style and your accent colour; the interface is Turkish or English.

![Medya Oynatici](screenshot.png)

## Features

- Hardware-accelerated playback of everything libmpv plays
- Control bar: seek bar on top; subtitles, sharpen, info, time, previous / play / next, volume
- Subtitles with track menu and **Download subtitle** (OpenSubtitles.com); drag a subtitle file onto the window
- Sharpen (`S`) with strength 5%–200% and HDR **Exposure** (0–400 nits)
- Audio tracks, speed, rotation, frame stepping, media info (`I`), remappable shortcuts (F4)
- Windows 10 / Windows 11 style, accent colour from Windows, music mode, shaders
- Explorer thumbnails via Icaros and subtitle file icons (optional, installer)
- Weekly background engine update check (libmpv from shinchiro/mpv-winbuild-cmake)

## Download

From the [Releases](https://github.com/mudoss/Medya-Oynatici/releases) page:

| File | What it is |
| --- | --- |
| `MedyaOynatici-Setup.exe` | Installer: Program Files, Start menu shortcut, *Open with* / *Default apps* registration, uninstall entry. `/S` = silent. |
| `MedyaOynatici-Portable.exe` | Single file, no installation; the engine is extracted to `MedyaOynatici-Veri` next to it on first run. |

After installing, pick *Medya Oynatici* under **Settings > Apps > Default apps** (the installer opens that page).
Requires 64-bit Windows 10/11, .NET Framework 4.5+ and a GPU driver with `vulkan-1.dll`.

## Build

```bat
build.bat
```

(Double-click on Windows.) The first run needs internet: `libmpv-2.dll` (~30 MB) is downloaded; `7zr.exe` unpacks it.
Results: `dist\MedyaOynatici-Setup.exe` and `dist\MedyaOynatici-Portable.exe`.

- To pin the engine: rename `engine-surum.txt.ornek` to `engine-surum.txt`, write one mpv-winbuild-cmake tag in it, rebuild.
- OpenSubtitles API key: put it in `opensubtitles-anahtar.txt` next to `build.bat` and rebuild, or type it in the sign-in window.

## Notes

- The engine is not part of the source: libmpv and FFmpeg come from github.com/shinchiro/mpv-winbuild-cmake (GPL/LGPL). This project's own code is MIT.
- Logs: `%APPDATA%\MedyaOynatici` (installed) or `MedyaOynatici-Veri` (portable).

## License

[MIT](LICENSE)
