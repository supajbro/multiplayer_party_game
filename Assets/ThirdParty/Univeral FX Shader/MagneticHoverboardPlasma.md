# Magnetic hoverboard plasma shot

The armed magnetic hoverboard's existing `BlastSpherePrefab` now uses the saved
`Assets/_Project/Prefabs/VFX/HoverboardBlastSphere.prefab` asset. Project-owned
prefabs stay in that folder as required by the project conventions.

The effect's shader and materials live in this Universal FX Shader package:

- `Shader/MagneticHoverboardPlasma.shader`: URP unlit, animated seamless 3D plasma.
- `Material/FX/MagneticHoverboardPlasma.mat`: cyan core, bright veins, and rim.
- `Material/FX/MagneticHoverboardHalo.mat`: soft camera-facing halo.

Adjust Deep Plasma, Electrical Veins, Cyan Rim, Plasma Cell Scale, Flow Speed,
Vein Width, and Brightness in the material Inspector. Leave Preview Time at -1
for normal animation. The halo is an editable quad child with no collider.
The saved sphere retains its original GUID and root file ID, so the existing
hoverboard settings also use it for the area blast on impact. The blast grows
from projectile size to its full 4-metre radius over 0.9 seconds, lasts 1.8
seconds, and fades over its final quarter. Server damage uses the same growing
radius, with at most one hit per target per explosion, including targets that
enter while it lingers. Walls and shooter protection still apply.

`ArmedMagneticHoverboardSettings` exposes Blast Growth Duration, Blast Visual
Duration (also the damage lifetime), the saved smoke prefab and cleanup lifetime,
the saved audio voice, five gun clips, and shot volume. Each accepted shot picks
one clip on the server and broadcasts that index, including shots blocked at
the muzzle. The detached 3D voice permits overlapping tails as the board moves.

`Assets/_Project/Prefabs/VFX/HoverboardExplosionSmoke.prefab` reuses only the
Smoke emitter from WarFX's `WFX_ExplosiveSmoke Small`, with a shorter emission,
cool tint, and the existing `JetpackSmoke` URP material/WarFX texture. Smoke
trails off after the plasma fades and is cleaned up after six seconds. It has
no colliders or scripts. Vendor smoke assets and materials are preserved.

The effect uses its own URP shader because the supplied package's original
UniversalShader uses a built-in ForwardBase pass. No vendor shader was changed.
No runtime hierarchy construction or automatic asset regeneration is used.

Mounted player controls now use W/S for forward/reverse and the camera's mouse
heading to steer, including turning at rest. A/D are ignored without reducing
W/S speed when pressed together. Both hoverboards use this control style;
thief drivers retain their existing steering input. The armed board's saved
TurretYaw and GunPitch transforms track the replicated look direction, with
editable barrel elevation limits and imported muzzle axis on its controller.
The hand aura anchor follows GunPitch. Reticle and server projectile sweeps use
the barrel's actual direction. Aim is sent before each shot request, and invalid
look vectors and input from non-drivers are rejected by the server. The existing
Turning Speed and Turning Responsiveness settings govern heading changes.

Validation: `Tools/prepare_hoverboard_plasma.py` prepares an isolated project;
run Unity in batch mode with `-executeMethod ValidateHoverboardPlasma.Run`.
This renders three animation times to `Artifacts/HoverboardPlasma` without
opening or controlling the interactive project Editor.
