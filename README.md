# Media Player (Windows 10 / 11)

A light, fast, dark-themed video player built on **libmpv** (the engine of the mpv player). It plays everything K-Lite plays without installing codecs:
H.264, HEVC/H.265, AV1, VP9, MPEG-2, VC-1 and others; MKV, MP4, AVI, MOV, WebM, TS... Hardware acceleration is supported.
The window, control bar, menus and dialogs are drawn in the Windows 10 or Windows 11 style with **your system accent colour**.
The interface and on-screen messages (OSD) are in Turkish or English according to the Windows language.

## Download

Get the latest version from the [Releases](https://github.com/mudoss/Medya-Oynatici/releases) page:

| File | What it does |
|---|---|
| `MedyaOynatici-Setup.exe` | Installer: installs to Program Files, adds Start menu (+ optional desktop) shortcut, registers for "Open with" and Default apps, uninstalls from Settings > Apps. `/S` = silent install. |
| `MedyaOynatici-Portable.exe` | No installation: a single file that keeps its settings in a `MedyaOynatici-Veri` folder next to it (produced by the build and present in older releases). |

Requirements: 64-bit Windows 10 or 11.

---

## Build: setup and portable exe

Double-click `build.bat`. The first time needs internet (the player engine `libmpv-2.dll`, ~30 MB, is downloaded).
It uses the C# compiler that ships with Windows; Visual Studio is not needed. The output is in the `dist` folder:

| File | What it does |
|---|---|
| `MedyaOynatici-Setup.exe` | Installer: Program Files, Start menu (+ optional desktop) shortcut, "Open with" and "Default apps" registration, uninstall from Settings > Apps. `/S` = silent install. |
| `MedyaOynatici-Portable.exe` | Single file, no install. The engine is inside the exe; on first start it is extracted to a `MedyaOynatici-Veri` folder next to it. Settings are kept in `MedyaOynatici.ini` there. |

Windows does not let programs silently change the default player: after installing, choose *Media Player* on the
**Settings > Apps > Default apps** page (the installer opens that page).

Requirements: 64-bit Windows 10 or 11, .NET Framework 4.5+ (already part of Windows 10/11) and a graphics driver that provides `vulkan-1.dll`.

## Shortcuts

The **Shortcuts** tab of the settings window (F4) lists every keyboard shortcut. Select a row and press **Change** (press new keys instead of the old ones) or
**Add** (one more key); Esc cancels. **Clear** removes the row's keys, **Default** resets that row, **Reset all** resets everything to defaults. A key that is used by another action is taken from it (the window says so). Changes apply immediately; saved as `KeyMap`.
Letter keys match the typed character (works on any keyboard, including Turkish ğ / ü).

## Engine update (libmpv)

The program checks the player engine (libmpv-2.dll) in the background **once a week** (GitHub: shinchiro/mpv-winbuild-cmake). If a newer version exists it
downloads it and uses it **on the next start of the program** (a loaded DLL cannot be replaced); a short message appears when it is downloaded.
The current engine lives in `%APPDATA%\MedyaOynatici\engine` (portable: `MedyaOynatici-Veri\engine`). If the updated engine cannot open the video
window at startup, it is deleted on the next start and the built-in engine is used again; that version is not downloaded again.
To turn it off set `EngineAutoUpdate=0` (installed: `HKCU\Software\MedyaOynatici`, portable: `MedyaOynatici.ini`).
During the build 7zr.exe (the official 7-Zip console tool) is downloaded and embedded in the exe; the engine archive is unpacked with it.

## Control bar

A full-width seek bar at the top; below it, on the left the **subtitle**, **sharpen** and **info** buttons with the time, in the middle previous / play / next,
on the far right volume. When muted, the cross next to the speaker and the volume bar turn a soft red. Volume is at most 100%.

## Shortcuts

| Action | Key / mouse |
|---|---|
| Play / pause | Space, P, play button |
| Seek forward / back | Left / Right = 5 s, Shift = 1 s (exact), Ctrl = 30 s, Home = start (Page Up / Page Down slow) |
| Volume | Up / Down, mouse wheel, M = mute |
| Previous / next video | **B / N** (other videos in the folder are queued) |
| Full screen | double-click, F, F11, Enter; Esc leaves. The bar hides when the mouse stops |
| Subtitles | CC button on the bar: **click toggles subtitles on / off**, **right-click** opens the track menu (the selected one is ticked; below it **Download subtitles**). To open a subtitle file, drag it onto the window; the main menu (right-click > Subtitles) also has "open from file". V show/hide, J next track, F2 / F3 = 250 ms earlier / later, D = download |
| Sharpen / HDR | S = on / off. The button with the focus icon on the bar: on / off and **strength** (5% - 200%); below it in the same window is the **Exposure** (HDR brightness) setting |
| Media info | I or the (i) button on the bar: resolution, extension, fps, codecs, audio channels (stereo / 5.1 / 7.1) |
| Video size | ğ smaller, ü bigger (on other keyboards `-` and `+`), Ctrl+0 reset |
| Rotate | R right, Shift+R left |
| Audio track / delay | A next track, Ctrl+Up / Ctrl+Down |
| Speed | `[` slower, `]` faster, Backspace = 1x |
| Frame by frame | `.` forward, `,` back |
| Open / screenshot / always on top | O, Ctrl+S, T |
| Subtitle and OSD settings | F4 or the right-click menu |

To open a file, **drag and drop** the video (several videos or a subtitle file also work) onto the window.

## Default audio and subtitle language

When a video has more than one audio or subtitle track, the order is **Turkish first, then English** (`alang` / `slang` = `tr,tur,en,eng`). If neither exists the video's own default track is used. You can still change the track from the CC menu or with the **A** and **J** keys.

## Subtitle file icons

The installer gives `.srt .ass .ssa .sub .vtt .sup .idx` files the `altyazi.ico` (SRT) icon. The program that opens them stays the same. Because "Always open with" overrides the icon, the installer removes that choice and moves the same open command to its own file type (Notepad for Store apps). Uninstalling restores the old entries.

## Exposure (HDR content)

HDR videos are converted to SDR on an SDR screen automatically (tone mapping). The **Exposure** box and **Brightness** slider (0 - 400 nits) below the sharpen button's window set the brightness of that conversion: when the box is off the player uses its own value, moving the slider turns the box on by itself. The value behaves like your screen's peak brightness: **the lower it is the brighter the picture**, the higher the darker (the engine accepts at least 10 nits; the 0 end of the slider applies 10 nits). The faint round arrow icon at the bottom left turns the setting off and returns to the default (200 nits). Saved as `HdrOn` and `HdrNits`; SDR videos are not affected.

So that sliders do not stutter while a video plays, exposure and sharpen changes are sent to the engine in the background (asynchronously) and at most ~5 times a second; the last value is always applied when the slider is released.

## Audio track button

The talking-head button next to the subtitle button lists the audio tracks in the video (the playing one is ticked). Clicking it again closes the menu. The A key keeps cycling through tracks.

## Subtitle download (OpenSubtitles.com / TürkçeAltyazı)

The **source** button in the window switches between two sources: **OpenSubtitles.com** and **turkcealtyazi.org**.
With TürkçeAltyazı selected, type the film or series name (or paste the page link / IMDb id `tt...`), double-click the film or series in the results,
pick the episode and the subtitle. The downloaded file is saved next to the video and loaded immediately. If the site rejects the program with bot
protection, the **Open in browser** button opens the page in your browser.

CC button > **Download subtitles**, right-click > Subtitles > Download subtitles or **D**. When the window opens a search text is taken from the file name and
the search starts by itself: first exact matches for the file itself (hash), then matches by name. The default language is **Turkish** only;
others can be added from the "Languages" button. The downloaded subtitle is saved next to the video as `Video.tr.srt` and loaded right away.
The user only signs in with their OpenSubtitles.com **username and password** (the password is stored encrypted, tied to your Windows account).

**API key:** OpenSubtitles.com requires an API key for each program. Enter the key in the "API key" field of the sign-in window
(free: https://www.opensubtitles.com/consumers > New consumer) or write it as a single line into `opensubtitles-anahtar.txt` next to `build.bat` and
rebuild; then the key is embedded in the exe and the user is never asked for it.

## Style

Right-click > Style: **Windows 11** (filled Fluent icons, round play button, ring sliders, rounded icon right-click menu,
Segoe UI Variable) or **Windows 10** (thin MDL2 icons, 2 px lines + rectangular-handle native sliders, square plain menus).
By default it follows your Windows version. The accent colour is read from Windows and applied instantly when it changes.

## Notes

- The engine is not part of the source; `libmpv-2.dll` is downloaded during the build from github.com/shinchiro/mpv-winbuild-cmake (mpv and FFmpeg builds, GPL/LGPL).
  This project's own code is licensed under the **PolyForm Noncommercial License 1.0.0** (see [LICENSE](LICENSE)).
- Logs: `%APPDATA%\MedyaOynatici` in the installed version, the `MedyaOynatici-Veri` folder in the portable one (`app.log`, `mpv.log`, `errors.log`).
- Old "Video Player Dark" settings are picked up automatically on first start; the installer cleans the old registry entry too.
- An independent, open-source project not affiliated with Microsoft, mpv or OpenSubtitles.

## Explorer thumbnails (Icaros)

Windows cannot produce thumbnails for formats such as mkv. The program contains Icaros's thumbnail provider (`redist\Icaros`, unmodified 64-bit files and their licences; see `redist\README.txt`). `build.ps1` puts it into the setup. If "thumbnails" is ticked in the setup, the files are copied to `<program folder>\Icaros\64-bit` and registered with `regsvr32 /s`; there is no separate "Apps & features" entry. If the user already has their own Icaros (K-Lite included) it is left alone and used. On uninstall the registration is removed with `regsvr32 /u /s` and the folder is deleted.

## License

This project is licensed under the **PolyForm Noncommercial License 1.0.0** — see [LICENSE](LICENSE) or <https://polyformproject.org/licenses/noncommercial/1.0.0>.

- **Allowed:** personal and other non-commercial use (study, hobby projects, private entertainment, research, non-commercial organizations).
- **Not allowed:** commercial use, commercial distribution, or selling the software.

Copyright (c) 2026 mudoss. For commercial licensing, contact the author.
