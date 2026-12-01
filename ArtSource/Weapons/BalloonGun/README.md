# Balloon Gun visual assets

Editable source: `BalloonGun.blend`. This is a new standalone file; the existing character and weapon sources are not edited.

Unity assets:

- `Assets/_Project/Models/Weapons/BalloonGun/BalloonGun.fbx`
- `Assets/_Project/Models/Weapons/BalloonGun/InflatedBalloon.fbx`
- `Assets/_Project/Prefabs/Weapons/BalloonGun/BalloonGun.prefab`
- `Assets/_Project/Prefabs/Weapons/BalloonGun/InflatedBalloon.prefab`
- `Assets/_Project/Materials/Weapons/BalloonGun/`

The gun uses a palm-centre root with a `GripSocket` at the origin and `MuzzleSocket` at the barrel exit. Unity axes are +Z forward and +Y up; units are metres and prefab root scale is one. The separate balloon uses its string endpoint as the root pivot. Its shell and string are separate meshes, and its pink material can be reassigned in the Inspector.

The 8.3 cm grip width was checked against the existing grapple gun's approximately 8.67 cm grip, measured from its Blender source with its saved prefab scale of 0.74783176. The total gun length is comparable to the existing 0.63 m grapple gun. These are asset proportion checks; no player mount or animation was added.

The packed gun retains independent body, trigger, chamber, muzzle and miniature-balloon meshes. Authored LOD0 has 14,992 triangles; LOD1 has 6,740. Unity imports 14,864 LOD0 triangles after removing degenerate triangles. The separate balloon and string have 1,140 / 512 triangles. Every exported mesh has a UV set and zero nonmanifold edges according to `MeshValidation.json`. No textures are required.

Existing `CG_Grapple_Rubber`, `CG_Grapple_Yellow` and `CG_Grapple_Orange` Unity materials are reused by reference. New opaque colours use the existing `Couch Guys/Toon Lit` shader. The chamber uses URP Lit transparent alpha blending with depth writing and shadow casting disabled, so the contents remain visible. It deliberately uses subtle tint without screen refraction. The Blender source uses a transparent shader mix for the same visual intent; Blender preview lighting differs from the game renderer.

Five rendered visual passes:

1. `Pass_01.png`: established the concept's rounded housing, chamber, muzzle, grip, emblem and six miniature balloons. Identified excess chamber distortion and washed-out surface colour.
2. `Pass_02.png`: reduced distortion, adjusted lighting and teal roughness, added molded side-panel seams and strengthened the orange trigger. Identified excessive chamber haze and overlapping balloon colours.
3. `Pass_03.png`: reduced chamber haze, staggered balloon positions, added grip ribs and a rounded muzzle lip. Identified adjacent blue miniatures and overly prominent grip ribs.
4. `Pass_04.png`: changed the forward miniature to cyan, softened the grip ribs and added tied necks to the side emblems. Inspected both gun sides and the separate balloon.
5. `Pass_05.png`: reduced oversampled emblem geometry and inspected the result. Reframed the separate balloon to show its complete shell and string. The FBX roundtrip exposed uneven low-detail muzzle shading; rebuilt the reduced mesh normals and inspected both exported LOD renders again.

`Final_Hero.png`, `Final_Side.png` and `InflatedBalloon.png` are the final source renders. `Export_LOD0.png` and `Export_LOD1.png` check the packed FBX meshes after a Blender import roundtrip. `FBXRoundtrip.json` records their bounds.

`UnityValidation.txt` records successful Unity 6000.3.11f1 batch checks in the isolated staging project: FBX import, serialized material remaps, saved prefabs, LODs, root scale, forward/up orientation, palm grip pivot, triangle budgets and absence of gameplay components. `InstalledValidation.txt` confirms that installed files match the validated staging files and referenced GUIDs resolve uniquely. The interactive Unity Editor was not opened or controlled. Main-project Play mode and mounted player animation checks were not run; no player or gameplay changes are included.

Authoring tools are explicit offline scripts in `Tools/Blender/create_balloon_gun.py`, `Tools/Blender/validate_balloon_gun.py` and `Tools/Unity/AuthorBalloonGunAssets.cs`. They are not Unity import hooks. The Unity authoring script is restricted to `.utmp/balloon-gun-unity` and is not installed under the project's Assets folder. Saved prefabs and materials can be configured directly in the Inspector; no builder is required to use or edit them. Re-running authoring is an explicit asset replacement, so preserve any subsequent Inspector customizations first.

The original model prefabs remain visual assets. The gameplay follow-up adds separate saved pickup, shot and lift-effect prefabs without changing those model hierarchies.

## Gameplay

Press F2, choose Spawnables, then Balloon Gun. Pick it up and fire normally. Shots are server-validated hitscan with ordinary ammunition, reloading, dropping and inventory slots. Walls block shots. The weapon causes no direct damage.

Edit `Assets/_Project/Resources/Weapons/BalloonGun.asset` in the Inspector. It references the equipped model, physical pickup and networked lift prefab. Firing range, cooldown, magazine and reserve ammunition are in its Weapon section. Each supported target has separate lift duration, rise speed, maximum height, acceleration and balloon scale fields. Defaults are 8 seconds, 3 m/s rise speed and 8 m maximum height. At maximum height the target hovers until the timer ends, then normal gravity and movement resume. Another hit refreshes the timer and retains one balloon.

Supported targets are couches, sleds, magnetic hoverboards, trucks, thieves, Rogue Cars, getaway trucks and other players. Loaded couches lift their supporting cargo assembly so serialized cargo slots remain intact. Shooting a mounted player releases them from their seat or hoverboard before lifting them. A loose carried couch releases its carriers. Thieves enter their existing airborne ragdoll and recover through their existing landing logic.

`BalloonLiftEffect.prefab` contains a saved instance of `InflatedBalloon.prefab`. Its string endpoint follows the character's head or the top of a non-character object. It is a server-spawned temporary network object, so every observer receives its attachment and removal. The gun, projectile visual and balloon hierarchy are instantiated from saved prefabs. No model builders run at runtime.

The pickup and lift prefabs are registered in both network prefab lists. The runtime resource lookup loads this small configuration asset; all prefabs remain under `Assets/_Project/Prefabs/Weapons/BalloonGun/`. Gameplay authoring and headless validation tools are `Tools/Unity/AuthorBalloonGunGameplay.cs` and `Tools/Unity/ValidateBalloonGun.cs`; they are not installed under the main project's Assets folder.
