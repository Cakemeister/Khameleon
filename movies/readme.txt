Khameleon movies folder
=======================

Movie files are not included in this repository; most are third-party game footage that cannot be
redistributed.

This is Khameleon's default movies folder (Konfig: "Default movies path" and "Misc movies path"). Khameleon
looks for preview movies here, then in per-emulator and per-category subfolders:

    movies/<emulator>/      e.g. movies/mame/
    movies/emulators/       emulator demo movies
    movies/categories/      category demo movies

Skins and the configuration can also name intro, exit, launch and screen-saver videos in this folder.
Movies are decoded with FFmpeg; the formats it is built to handle are listed in
scripts/ffmpeg/configure-options.txt.
