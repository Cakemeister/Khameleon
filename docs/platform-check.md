# Checking Khameleon on a Linux or macOS machine

CI already builds Khameleon on Linux and macOS and runs a smoke test there, but only on virtual machines: Linux uses a software GPU, and neither has a real screen, keyboard, sound card or emulator. This check covers what CI cannot. It takes about 20 minutes.

The repository includes no game movies, artwork or sounds, so before the music and movie checks below, add a few of your own: a movie in `movies/` named after a game in the list, and background music for the skin in `sounds/` (each folder's `readme.txt` says what goes there).

## 1. Install

| | Linux (Debian or Ubuntu 22.04+) | macOS 11+ |
| --- | --- | --- |
| .NET 10 SDK or newer | <https://dotnet.microsoft.com/download> or your package manager | `brew install --cask dotnet-sdk` |
| GPU driver | `sudo apt install mesa-vulkan-drivers` (or your GPU vendor's Vulkan driver) | built in (Metal) |
| Python 3 | usually installed already | usually installed already |
| MAME (for step 5) | `sudo apt install mame` | `brew install mame`, or `MAME.app` in `/Applications` |

Nothing else is needed: SDL3 and FFmpeg come with the repository.

## 2. Build and run the automatic check

```sh
dotnet build Khameleon2026.sln --configuration Release
python3 scripts/ci/smoke_test.py
```

Expected: a `<skin>: pass` line for each skin and for the movie check, and no `ERROR:` lines. The captured frames are in `smoke-results/`.

## 3. The front end

```sh
dotnet run --project src/Khameleon --configuration Release -- -log 1
```

Check each of these, and note any that fail:

- [ ] The window opens on the right screen and draws the skin.
- [ ] Background music plays.
- [ ] Movie previews play when a game with a movie is selected.
- [ ] Text is drawn in a real font, not boxes or blanks.
- [ ] The arrow keys move through the game list, and the 3D models turn and draw without holes or flicker.
- [ ] Escape exits, and the terminal shows no error after it closes.

`-log 1` writes `khameleon.log` in the repository folder.

## 4. Konfig

```sh
dotnet run --project src/Konfig --configuration Release
```

- [ ] Konfig opens, and its windows and fonts look right.
- [ ] Open the MAME emulator. Its ROM path shows a red note saying no Emulators Folder is set.
- [ ] In Advanced Configuration, set Emulators Folder to a folder that exists, such as `~/emulators`, and save. The red note becomes amber ("not found") or disappears once `~/emulators/mame/roms` exists.
- [ ] Under the launch command, the note reads `Runs /usr/games/mame` on Linux or the path to MAME on macOS. If it says MAME was not found, MAME is not installed where step 1 put it.
- [ ] Browse for a ROM folder inside the Emulators Folder. The field shows `{emulators}/...`, not the full path.

## 5. Launching a game

MAME has to find the ROM itself; Khameleon passes only the game's name. Khameleon starts MAME in the emulator's folder (`{emulators}/mame`, so `~/emulators/mame`) when that folder exists, and MAME's default ROM path is `roms` under the folder it runs in. So put the ROM zips in `~/emulators/mame/roms` and check from a terminal first:

```sh
cd ~/emulators/mame && mame pacman
```

On Debian and Ubuntu, the packaged MAME reads `/etc/mame/mame.ini`, which looks in `~/mame/roms` instead, so link that folder to the same place: `ln -s ~/emulators/mame/roms ~/mame/roms` (after `mkdir -p ~/mame`). `mame -showconfig | grep rompath` shows where MAME looks.

Then start Khameleon, pick that game and launch it:

- [ ] The game starts.
- [ ] It keeps running past 15 seconds. Earlier builds killed every emulator after 12 seconds on Linux and macOS.
- [ ] Quitting the game returns to Khameleon, which still responds to the keys.

## What to send back

- The output of `python3 scripts/ci/smoke_test.py`.
- Each unchecked box above, with what happened instead.
- `khameleon.log` from a run that went wrong.
- The machine: Linux distribution or macOS version, CPU (x64 or ARM), and GPU.
