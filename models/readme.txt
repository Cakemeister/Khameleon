Khameleon models folder
=======================

3D cabinet models are not included in this repository; they are third-party work that cannot be
redistributed. The one exception is the default model (models/default/), which is shown for any game
without a model of its own. It is based on Bobby Tribble's 3D cabinet model of War of the Worlds
(Cinematronics, 1981); see THIRD-PARTY-NOTICES.md.

This is Khameleon's default models folder (Konfig: "Default models path"). Supported formats: .obj (with
.mtl and textures), .3ds, .w3d. A model is found by its file name only: the file must be named after the
game's ROM, for example:

    models/<ROM name>/<ROM name>.<ext>

A file of that name in another folder under models/ is also used. When a game has no model of its own, a
model named after another ROM of its parent/clone family is used: its parent first, then the parent's other
clones in game-list order. So a parent uses a clone's model (puckman uses models/pacman/pacman.<ext>) and a
clone uses its parent's or a sibling clone's.
models/default/default.<ext> is used when no game-specific model is found. When a folder holds the same
model in more than one format, .obj is used first, then .3ds, then .w3d (Konfig: "Model extension order").
A model file with any other name is never loaded, so rename a file to keep it from being used. Keep textures
beside the model file.

Max2Obj, a separate tool that is not part of this repository, converts 3ds Max .max scenes to .obj/.mtl.
