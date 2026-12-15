# Khameleon

Khameleon is a universal arcade-cabinet front end. It runs on Windows, Linux and macOS: C# on .NET 10, rendered with the SDL3 GPU API (Direct3D 12, Vulkan or Metal), with FFmpeg for movie previews.

| Program | What it is |
| --- | --- |
| `src/Khameleon` | The front end |
| `src/KHDemo` | Demo harness that cycles skins and games |
| `src/Konfig` | Configuration editor (Avalonia UI) |
| `src/ListGen` | Game-list generator |

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download) or newer. Any SDK from 10.0.100 up builds it, including .NET 11; `global.json` picks the newest one installed.
- A GPU driver for the platform's graphics API:
  - **Windows:** Direct3D 12.
  - **Linux:** Vulkan. For example, on Debian or Ubuntu: `sudo apt install mesa-vulkan-drivers`.
  - **macOS:** Metal.

NuGet supplies everything else when you build, including SDL3, SDL3_image, SDL3_mixer, SDL3_ttf, SDL_shadercross and SkiaSharp, for x64 and arm64.

## Build

- **Visual Studio 2022 or later:** open `Khameleon2026.sln` and build.
- **VS Code:**
  1. Open the repository folder.
  2. Install the recommended C# Dev Kit extension.
  3. Press `Ctrl+Shift+B` to build.
  4. Press `F5` and pick **Khameleon**, **KHDemo** or **Konfig Desktop**.
- **Command line:** `dotnet build Khameleon2026.sln`

## Run

Khameleon and KHDemo look for their data folder (the one holding `config/` and `skins/`) first in the working directory, then beside the executable and in its parent folders. Running from the repository root and running the built executable directly both work. Skins, configuration, lists, models and movies are all resolved relative to that folder. If no data folder is found, or startup fails, the error is written to the log file even when logging is off, and shown in a message box.

```sh
dotnet run --project src/Khameleon
dotnet run --project src/KHDemo
dotnet run --project src/Konfig
```

The VS Code launch configurations already set the working directory.

**Prebuilt binaries.** Release builds of Khameleon, KHDemo, Konfig and ListGen are committed, so a clone runs without building:

| Platform | Folder | Start |
| --- | --- | --- |
| Windows x64 | repository root, beside `config/` and `skins/` | `Khameleon.exe` |
| Linux x64 | `linux-x64/` | `linux-x64/Khameleon` |
| macOS Apple Silicon | `osx-arm64/` | `osx-arm64/Khameleon` |

No ROMs, game artwork, movies or cabinet models are included: put your own in `images/`, `movies/`, `sounds/` and `models/` (each folder's `readme.txt` says what goes there). The only sounds included are the demo skins' own, synthesized by the scripts in `scripts/audio`, and the only model is the default cabinet shown for games without a model of their own, based on Bobby Tribble's War of the Worlds cabinet (see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)). KHDemo runs without any of your own media.

Linux and macOS each need their own folder: their programs have the same name as each other (no extension), and each platform's `Khameleon.dll` and `.deps.json` differ. The programs find the data folder by looking upward from their own folder, so they run from there unchanged. They are framework-dependent and need the [.NET runtime](https://dotnet.microsoft.com/download), version 10 or later (they use 10 when it is installed, otherwise a newer one). Only what the programs load is included (no debug symbols); FFmpeg comes from `artifacts/ffmpeg`.

They refresh themselves: a Release build (`dotnet build Khameleon2026.sln -c Release`, or one program) also publishes each program for every platform, so commit the changed binaries with the source change. On Windows it makes all three; the .NET SDK signs the macOS executables itself, so cross-building them is fine. On Linux or macOS it makes `linux-x64/` and `osx-arm64/` and leaves the Windows binaries alone. `-p:KhameleonPublishToRoot=false` builds Release without touching any of them. The settings are in `src/Directory.Build.targets`.

## Emulators

Each `emulators/*.emu` file says where an emulator and its ROMs are. The shipped files are shared by every machine and platform, so they write the part that differs between machines as `{emulators}`, for example `{emulators}/mame/roms`, and name programs without `.exe` (`mame`, not `mame.exe`).

- **Set your emulators folder once** in Konfig (Advanced > Emulators Folder), for example `C:\emulators` or `~/emulators`. It is saved to `config/local.kfg`, which holds this machine's settings and is never committed or published.
- **Programs are found** in the emulator's folder, adding `.exe` on Windows. Failing that they are looked up by name on `PATH`, which on Linux also includes `/usr/games`, where distributions install MAME. On macOS an application bundle such as `MAME.app` in the folder or in `/Applications` also works.
- **Paths may also use** `{data}` (Khameleon's data folder), `~` or `{home}`, and environment variables such as `%HOME%`. Either `/` or `\` separates folders, and a relative path is relative to the data folder.

If a program cannot be found, the launch fails with a message naming where it looked. Konfig shows the same thing ahead of time: under each path in the emulator editor and in Advanced it notes, in red, a path that cannot work on this computer (`{emulators}` with no emulators folder set, or a Windows `C:\` path on Linux or macOS) and, in amber, one where nothing is found yet; under each launch command it shows the program that will run. Browsing for a folder inside the data folder or the emulators folder stores it in that portable form.

`ListGen` reads the same placeholders and either separator in `lists/listgen.ini` and on its command line.

## FFmpeg (movie previews)

Khameleon loads FFmpeg 8 shared libraries (avcodec 62) at runtime. Prebuilt libraries are committed for every supported platform, so movie previews work out of the box:

| Platform | Libraries |
| --- | --- |
| Windows x64 | `artifacts/ffmpeg/windows-x64/install/bin/*.dll` |
| Linux x64 / arm64 | `artifacts/ffmpeg/linux-x64/install/lib/*.so.*`, `artifacts/ffmpeg/linux-arm64/install/lib/*.so.*` (glibc 2.35 or newer, e.g. Ubuntu 22.04+) |
| macOS Apple Silicon | `artifacts/ffmpeg/osx-arm64/install/lib/*.dylib` (macOS 11 or newer) |

Without them everything else works, but movie previews are disabled.

The FFmpeg used is unmodified upstream FFmpeg (`release/8.0`, pinned in `scripts/ffmpeg/source.env`), trimmed to the demuxers and decoders the previews need (`scripts/ffmpeg/configure-options.txt`). It is LGPL v2.1 or later; see `LICENSE.LGPLv2.1.txt` and `FFMPEG_SOURCE.txt` next to each platform's libraries.

To rebuild them:

- **Linux and macOS:** the GitHub Actions workflow `.github/workflows/build-ffmpeg.yml` (run by hand) builds all three and returns each as an artifact to unpack into `artifacts/ffmpeg/<rid>/install/`. Locally, `bash scripts/ffmpeg/build-ffmpeg.sh` builds for the machine it runs on, or `--target=<rid>` for the other CPU of the same OS. It needs a C compiler, `make`, `curl` and, on x86-64, `nasm`; the script header lists the package-manager commands.
- **Windows:** `scripts/ffmpeg/build-ffmpeg.ps1`. It needs Visual Studio's C++ tools, Git for Windows, NASM and GNU make.

## SDL3_ttf on macOS

The macOS `libSDL3_ttf.dylib` in the SDL3-CS.Native.TTF package expects Homebrew's FreeType and HarfBuzz, so on a Mac without them no text is drawn. Khameleon uses its own build instead, with both built in: `artifacts/sdl3_ttf/<rid>/`, made by `.github/workflows/build-sdl3-ttf.yml` (run by hand; unpack each artifact into that folder) and swapped in for the package's file by `src/Directory.Build.targets`. Licences and the exact sources are next to each library. Linux uses the system FreeType and HarfBuzz (`libfreetype6`, `libharfbuzz0b`), which desktop installs already have.

## Shaders

Shaders are written in HLSL only. At runtime SDL_shadercross compiles HLSL to SPIR-V, then translates that for the GPU API in use.

Compiling HLSL needs Microsoft's DXC, which the SDL_shadercross package ships for Windows only. So the compiled SPIR-V is cached in `shaders/spirv/` and committed, and Linux and macOS read it from there.

**After adding or editing a shader:**

1. Run Khameleon once on Windows. It compiles any shader under `shaders/` that isn't cached yet.
2. Commit the new files in `shaders/spirv/`.

To confirm the cache is complete without leaving Windows, run with `KHAMELEON_SPIRV_CACHE_ONLY=1`. Windows then behaves like Linux and macOS, and logs a warning for any shader that has no cached SPIR-V.

## Fonts

Only the Teko font (SIL Open Font License) ships in `fonts/`. When a skin names a font that is not there, Khameleon uses, in order: a font with that name in the System Font Path folder, if one is set (Konfig: Advanced > System Font Path), a system-installed font with that name, a similar common font (for example DejaVu Sans or Liberation Sans for Segoe UI and Arial), the platform's default sans-serif font, then Teko. System fonts are found in:

- **Windows:** `%WINDIR%\Fonts` and the per-user `%LOCALAPPDATA%\Microsoft\Windows\Fonts`.
- **macOS:** `~/Library/Fonts`, `/Library/Fonts` and `/System/Library/Fonts`.
- **Linux:** the fontconfig folders (`~/.local/share/fonts`, `~/.fonts`, `/usr/local/share/fonts`, `/usr/share/fonts`). The default sans-serif font is whatever `fc-match sans-serif` reports.

To use a skin's original font, install it on the system or copy it into `fonts/`. Each substitution is written to the log.

## Platform status

| Platform | Status |
| --- | --- |
| Windows x64 | Builds and runs |
| Linux x64 | Runs: the prebuilt programs and a source build checked on Linux hardware |
| Linux arm64 | Builds from source and packages all native libraries; no prebuilt programs; not yet run on hardware |
| macOS arm64 (Apple Silicon) | Runs: display, sound, movie previews, skins and launching MAME checked on a Mac |
| macOS x64 (Intel) | Not supported |
| Android, iOS / iPadOS | Not supported yet. The SDL3 native packages ship no mobile binaries. |

CI builds on all three desktop platforms, then runs a smoke test: `scripts/ci/smoke_test.py` starts Khameleon on a few skins and checks that each one draws real frames and shuts down cleanly, then plays a generated movie to check that the bundled FFmpeg libraries load and decode. On Linux it runs on a virtual display with Mesa's software Vulkan driver. To run it yourself after a Release build: `python scripts/ci/smoke_test.py`.

To check Khameleon on a real Linux or macOS machine, follow [docs/platform-check.md](docs/platform-check.md). It covers what CI cannot: the screen, sound, keys, Konfig and launching an emulator.

## License

Khameleon is free software, licensed under the [GNU General Public License v3.0 or later](LICENSE).

Third-party components keep their own licenses. The libraries in the prebuilt programs are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md), with their license texts in [`licenses/`](licenses/). FFmpeg is LGPL v2.1 or later (see `artifacts/ffmpeg/<rid>/install/`), and the Teko font is under the SIL Open Font License (see `fonts/Teko-OFL.txt`).
