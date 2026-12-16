# Rocket Thief Tank

Delivered assets:

- `RocketThiefTank.blend`: editable mesh source, three LODs and local Cycles studio setup. LOD1/2 are hidden for rendering; reveal them to edit. Studio objects are excluded from the FBX.
- `Assets/_Project/Models/Vehicles/RocketThiefTank/RocketThiefTank.fbx`: metre-scale FBX with twelve mesh objects, four per LOD, and separate named yaw/pitch transforms. UVs on all meshes. No animations, cameras or lights exported.
- `Assets/_Project/Prefabs/Enemies/RocketThiefTank.prefab`: saved art-only Unity prefab. No runtime scripts or automatic asset builders. Material assignments, mesh references and LOD settings are editable in the Inspector.
- `front.png`, `side.png`, `rear.png`, `pass_03_three_quarter.png`: final 1000 × 1000 Cycles renders.

The original `ArtSource/Weapons/RocketLauncher.blend` supplies the actual launcher mesh, muzzle, sight, vents, stock, fasteners and rocket emblems. The handheld grip and trigger are omitted for the turret mounting. The launcher has been uniformly scaled 1.18× and reoriented; its source file is unchanged. Chassis decals reuse the original rocket emblem geometry. Inspection was limited to that launcher, `ArmedHoverboard.blend`, and `robot_01.blend` for model style and scale.

The existing RL_Navy, RL_Bore, RL_Yellow and RL_Amber Unity material assets are reused by GUID. Five tank-specific materials provide deeper cobalt/red paint, white racing stripes, cyan emission and warm headlights, using the existing Couch Guys toon shader. They do not change the source launcher materials.

Unity prefab axes: +Z forward, +Y up. Rotate `TurretYaw` about local Y and its child `LauncherPitch` about local X. Both pivot transforms have identity rotation and unit scale. Chassis and hover ring remain outside the aiming hierarchy. The original Blender convention is -Y forward, +Z up, yaw about Z, pitch about X. FBX export uses -Z forward / Y up, metre units, mesh modifiers applied, no animation baking. The Unity prefab normalizes the aiming axes while preserving mesh placement.

LOD screen-height transitions: 0.60 / 0.28 / 0.08, then culling. Imported Unity triangle counts: 18,752 / 9,738 / 3,714. Unity removes degenerate source triangles, so Blender's raw totals are slightly higher. Imported overall bounds are approximately 2.67 m wide × 2.45 m tall × 2.44 m deep, including the reused launcher. The root sits at ground level with hover clearance below the ring. No collider or gameplay behaviour is included.

Three rendered visual passes were inspected against the supplied final chosen concept:

1. Established rounded chassis, red side armour, dark hazard bumper, paired lamps, handles, rear grille and reused turret launcher. Review found pale paint, bonnet stripe intersections, an obscured hover ring and dark side emblems.
2. Deepened cobalt/red paint, fitted the stripes to the bonnet bevel, exposed the lower ring and enlarged the reused launcher slightly to match the reference. Review found collapsed side decal thickness and overly faceted body highlights.
3. Restored side decal thickness and outward normals, smoothed the bevel shading and adjusted cyan emission. Inspected the final front, side, rear and three-quarter views: no face, legs, wheels or tracks; rear grille and both side rocket panels present.

Unity 6000.3.11f1 validated the FBX import and authored the prefab in an isolated batch project. The check verified four parts per LOD, UV presence, material mappings, world bounds and unit pivot scale; see `validation.txt`. The interactive Unity Editor was not controlled. Unity visual rendering and gameplay checks were outside this modelling task.

`build_tank.py`, `inspect_sources.py`, `AuthorUnity.cs` and `prepare_unity.ps1` are manual offline authoring/validation utilities. They do not run on import, reload or Play mode and are not required to edit the delivered assets. Running them manually regenerates this tank's assets, so preserve later Inspector and mesh customizations first.

The existing `Thief_RocketLauncher.prefab` now instantiates this saved art prefab inside a single rigid impact body. It retains its existing network identity, settings and rocket definition. `RocketThiefTankPresentation` articulates the saved yaw/pitch pivots from the existing replicated attack cues; it makes no attack decisions. The enemy includes a pitch-mounted muzzle, tank-sized standing/impact colliders, magnetic carry anchors on the handle positions and a static animation pose for the existing fall/recovery system. See `Artifacts/RocketThiefTank/IntegrationValidation.txt` and `RocketTankUnity.png` for the headless integration check and rendered Unity preview. A full network gameplay session was not run.
