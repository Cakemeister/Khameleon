Sound maps tell the frontend what sound to play when events occur.

Also, the sound map can point to a list of MP3 songs to play in the
background while the frontend is running.

The default sound map is khameleon.smp.

Sound maps can be edited with the konfig program. Hit "Advanced Options"
followed by "Sound Maps" and "Edit Sound Map File".

If you want to change your skin to use a different sound map file, you'll
need to use the skinner. As of November 2007 the skinner is not complete
so you'll need to hand-edit the skin file. Look for the "SoundMapFile"
tag in the skin. If there isn't one, create the following lines in the
XML file, right below the "Version" tag:

<SoundMapFile>
khameleon.smp
</SoundMapFile>

Replace khameleon.smp with your sound map file. Don't put a path name in the
filename, and the sound map file must be in the soundmaps subdirectory
in your Khameleon installation directory.

