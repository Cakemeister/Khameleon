# Third-party notices

Khameleon's prebuilt programs (Windows x64 in the repository root, Linux x64 in `linux-x64/`, macOS Apple Silicon in `osx-arm64/`) include the open-source libraries below. Each is used under its own license, whose full text is in [`licenses/`](licenses/). Khameleon's own license is in [`LICENSE`](LICENSE).

Not every platform ships every file: the Windows build carries the most native libraries; on Linux and macOS some codecs are built into the SDL libraries or not included.

## Libraries

| Component | Files | License | Text |
| --- | --- | --- | --- |
| SDL 3 | `SDL3.dll`, `libSDL3.so`, `libSDL3.dylib` | zlib | [SDL3.txt](licenses/SDL3.txt) |
| SDL_image | `SDL3_image.*`, `libSDL3_image.*` | zlib | [SDL_image.txt](licenses/SDL_image.txt) |
| SDL_mixer | `SDL3_mixer.*`, `libSDL3_mixer.*` | zlib | [SDL_mixer.txt](licenses/SDL_mixer.txt) |
| SDL_ttf | `SDL3_ttf.*`, `libSDL3_ttf.*` | zlib | [SDL_ttf.txt](licenses/SDL_ttf.txt) |
| FreeType (built into SDL_ttf) | `SDL3_ttf.*` | FreeType License | [FreeType.txt](licenses/FreeType.txt), [FreeType-FTL.txt](licenses/FreeType-FTL.txt) |
| HarfBuzz (built into SDL_ttf) | `SDL3_ttf.*` | Old MIT | [HarfBuzz.txt](licenses/HarfBuzz.txt) |
| SDL_shadercross | `SDL3_shadercross.*`, `libSDL3_shadercross.*` | zlib | [SDL_shadercross.txt](licenses/SDL_shadercross.txt) |
| SPIRV-Cross | `spirv-cross-c-shared.*`, `libspirv-cross-c-shared.*` | Apache 2.0 | [SPIRV-Cross-Apache-2.0.txt](licenses/SPIRV-Cross-Apache-2.0.txt) |
| DirectX Shader Compiler 1.8.2505 | `dxcompiler.dll`, `dxil.dll` (Windows) | University of Illinois/NCSA (LLVM Release License) | [DirectXShaderCompiler-LLVM.txt](licenses/DirectXShaderCompiler-LLVM.txt) |
| SDL3-CS (C# bindings and native packages) | `SDL3-CS*.dll` | zlib | [SDL3-CS.txt](licenses/SDL3-CS.txt) |
| AOM AV1 codec (libaom) | `aom.dll`, `aom_version.dll` (Windows) | BSD 2-Clause + AOM Patent License 1.0 | [aom.txt](licenses/aom.txt), [aom-PATENTS.txt](licenses/aom-PATENTS.txt) |
| dav1d | `dav1d.dll` (Windows) | BSD 2-Clause | [dav1d.txt](licenses/dav1d.txt) |
| libavif | `libavif-16.dll` (Windows) | BSD 2-Clause (and the notices in the file) | [libavif.txt](licenses/libavif.txt) |
| libpng | `libpng16-16.dll` (Windows) | PNG Reference Library License v2 | [libpng.txt](licenses/libpng.txt) |
| zlib (built into libpng) | `libpng16-16.dll` (Windows) | zlib | [zlib.txt](licenses/zlib.txt) |
| libwebp | `libwebp.dll`, `libwebpdemux.dll`, `libwebpmux.dll` (Windows) | BSD 3-Clause + patent grant | [libwebp.txt](licenses/libwebp.txt), [libwebp-PATENTS.txt](licenses/libwebp-PATENTS.txt) |
| LibTIFF | `tiff.dll` (Windows) | LibTIFF License | [libtiff.txt](licenses/libtiff.txt) |
| FLAC | `FLAC-8.dll` (Windows) | BSD 3-Clause (Xiph) | [FLAC.txt](licenses/FLAC.txt) |
| libogg | `ogg-0.dll` (Windows) | BSD 3-Clause | [libogg.txt](licenses/libogg.txt) |
| Opus | `opus-0.dll` (Windows) | BSD 3-Clause | [opus.txt](licenses/opus.txt) |
| opusfile | `opusfile-0.dll` (Windows) | BSD 3-Clause | [opusfile.txt](licenses/opusfile.txt) |
| libvorbis | `vorbis-0.dll`, `vorbisfile-3.dll` (Windows) | BSD 3-Clause | [libvorbis.txt](licenses/libvorbis.txt) |
| WavPack | `wavpackdll.dll` (Windows) | BSD 3-Clause | [WavPack.txt](licenses/WavPack.txt) |
| libxmp | `libxmp.dll` (Windows) | MIT | [libxmp.txt](licenses/libxmp.txt) |
| mpg123 | `mpg123-0.dll` (Windows) | LGPL 2.1 | [mpg123-LGPL-2.1.txt](licenses/mpg123-LGPL-2.1.txt) |
| Game_Music_Emu | `gme.dll` (Windows) | LGPL 2.1 | [game-music-emu-LGPL-2.1.txt](licenses/game-music-emu-LGPL-2.1.txt) |
| SkiaSharp and Skia | `SkiaSharp.dll`, `libSkiaSharp.*` | MIT (SkiaSharp); Skia and its dependencies under the licenses in the notices file | [SkiaSharp.txt](licenses/SkiaSharp.txt), [SkiaSharp-THIRD-PARTY-NOTICES.txt](licenses/SkiaSharp-THIRD-PARTY-NOTICES.txt) |
| HarfBuzzSharp and HarfBuzz | `HarfBuzzSharp.dll`, `libHarfBuzzSharp.*` | MIT (HarfBuzzSharp); HarfBuzz under the licenses in the notices file | [HarfBuzzSharp.txt](licenses/HarfBuzzSharp.txt), [HarfBuzzSharp-THIRD-PARTY-NOTICES.txt](licenses/HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| Avalonia (Konfig's user interface) | `Avalonia*.dll`, `libAvaloniaNative.dylib` | MIT | [Avalonia.txt](licenses/Avalonia.txt) |
| ANGLE (used by Avalonia on Windows) | `av_libglesv2.dll` (Windows) | BSD 3-Clause | [ANGLE.txt](licenses/ANGLE.txt) |
| MicroCom | `MicroCom.Runtime.dll` | MIT | [MicroCom.txt](licenses/MicroCom.txt) |
| Tmds.DBus | `Tmds.DBus.Protocol.dll` | MIT | [Tmds.DBus.txt](licenses/Tmds.DBus.txt) |
| FFmpeg.AutoGen | `FFmpeg.AutoGen.dll` | MIT | [FFmpeg.AutoGen.txt](licenses/FFmpeg.AutoGen.txt) |
| System.CommandLine | `System.CommandLine.dll` | MIT | [System.CommandLine.txt](licenses/System.CommandLine.txt) |

SDL_image and SDL_mixer also contain the single-file `stb` and `dr_libs` decoders, which their authors release into the public domain (or MIT-0) and which need no notice.

## FFmpeg

Movie previews use the FFmpeg libraries in `artifacts/ffmpeg/`, which are licensed under the LGPL 2.1. Each platform's folder carries the license (`LICENSE.LGPLv2.1.txt`) and where to get the exact source that was built (`FFMPEG_SOURCE.txt`).

## LGPL components

mpg123, Game_Music_Emu and FFmpeg are LGPL libraries. Khameleon loads each of them as a separate shared library, so you may replace them with your own builds. Their source code is available from the projects: mpg123 at https://www.mpg123.de, Game_Music_Emu at https://github.com/libgme/game-music-emu, and FFmpeg as described in `FFMPEG_SOURCE.txt`.

## Game data files

The game lists in `lists/` use community data files that arcade front ends have long distributed, each credited in its own header: `catver.ini` (CatVer, mameworld.net/catlist), `nplayers.ini` (NPlayers, nplayers.arcadebelgium.be), `gameplay.ini` (pacmanfan.com), and the ClrMamePro data files `kawaks.dat`, `zinc.dat` and `daphne.dat` (Logiqx, logiqx.com). They describe games and their ROM files; no ROMs are included.

## Default cabinet model

The default cabinet model in `models/default/`, shown for any game without a model of its own, is based on **Bobby Tribble**'s 3D cabinet model of *War of the Worlds* (Cinematronics, 1981; version 1, May 2006, measured from a real machine). Its shape comes from his model, `coin_door.png` is cropped from his cabinet texture (his own photographs, taken at California Extreme 2005), and `bezel.png` keeps the screen opening of his bezel. The flat colours and the surfaces that show each game's own snap and marquee were made for Khameleon. Thanks to Bobby Tribble for the model.

## Artwork and sounds

`images/khameleon/altum_angelfish_01.svg` and `images/khameleon/brown_fish_01.svg` (by Jonathon Love) are public-domain drawings from the Open Clip Art Library. The rest of `images/` is Khameleon's own artwork; `images/khameleon/asset_sources.txt` describes how its pieces were made. The sounds in `sounds/` are Khameleon's own too, synthesized by the scripts in `scripts/audio`; each folder's `asset_sources.txt` describes them.
