GNOME RAILGUN - VARIANT 1

GnomeRailgun.fbx: game mesh, authored in metres. Unity +Z forward, +Y up.
Sources~/GnomeRailgun.blend: editable Blender source with render-only studio.
Sources~ is ignored by Unity to avoid duplicate automatic .blend imports.
Textures/: 2048 x 1024 shared base colour, tangent normal, height and packed
metallic (RGB) / smoothness (alpha) atlas. Base colour is sRGB; data maps are linear.
Materials/: Unity URP Lit materials. FBX import remaps material names explicitly.

GripSocket and RightHandSocket: at the weapon origin, following BalloonGun's grip
pivot convention. LeftHandSocket: under the forebody. MuzzleSocket: beyond the
front aperture. Socket transforms remain editable through the model-only prefab.
No IK, player pose, gameplay, charge animation or firing effects are supplied.

EnergyCore and EnergyRings are separate meshes and materials. Their HDR
_EmissionColor can be adjusted independently for future charging integration.
Bloom depends on the consuming Unity camera/volume; no VFX are included.

Saved visual prefab: Assets/_Project/Prefabs/Weapons/Railgun/GnomeRailgun.prefab
Review images and eight-pass comparison log: Artifacts/Railgun/
Authoring tools: Tools/Blender/build_gnome_railgun.py and validate_gnome_railgun.py
