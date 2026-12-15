Khameleon sounds folder
=======================

The published repository includes only the demo skins' own sounds (sounds/shapes,
sounds/showcasewheel and sounds/vectorimages), synthesized by the scripts in scripts/audio.
Other sound files are not included until their redistribution rights are confirmed; most are
third-party clips and music.

Sound maps (soundmaps/*.smp) name the files Khameleon plays from here, for example:

    sounds/khameleon/click.wav       played when moving through the game list
    sounds/khameleon/mp3list.txt     background music playlist: one music file path per line

Until the files a skin's sound map names are present, Khameleon logs a warning (for example
"Background music playlist file not found") and runs silently. Effect sounds must be WAV files;
background music may be MP3, OGG, FLAC or a tracker module.
