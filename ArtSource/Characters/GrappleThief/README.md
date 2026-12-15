# Grapple Thief

Editable Blender source: `GrappleThief.blend` (Blender 5.3.1).
Unity assets: `Assets/_Project/Models/Thieves/GrappleThief/`.
Rendered turnaround and inspection evidence: `Artifacts/GrappleThief/`.

## Integration

- Metres; Blender front is -Y, Z up. FBXs export -Z forward / Y up for Unity. Overall character height is approximately 2.34m, matching the existing Couch Guy scale including headwear.
- Generic mechanical skeleton follows the existing Couch Guy names and rest-bone conventions: Root, Torso, Head, UpperArm_L/R, LowerArm_L/R, Hand_L/R. Backpack and Hover are additional independent child bones. This is a rigid component rig, not a Humanoid avatar. Five native Unity animation clips and a controller are saved under `Assets/_Project/Animations/Thieves/GrappleThief/`: Idle, Walk, Shoot, Death and Frustration.
- Each LOD has 11 meshes: torso, head, blank face display, six arm/hand segments, backpack and hover assembly. All vertices have normalized rigid bone weights. Source keeps individual accessories editable.
- Screen is blank and has normalized planar UVs for runtime expression textures. No eyes are baked into geometry or materials.
- Three separate FBXs contain LOD0/1/2. The saved `Assets/_Project/Prefabs/Enemies/GrappleThiefVisual.prefab` combines their 33 renderers onto one shared skeleton with a configured three-level LODGroup (0.55 / 0.22 / 0.015). The existing `GrapplerThief.prefab` now uses this visual, fitted to the previous character's approximately 1.8m rendered height, preserving its existing gameplay root and asset GUID.
- Six shared Unity material assets use the same project toon shader as the existing grapple gun, with serialized FBX material remaps. Cyan hover material has emission. Scene bloom remains a rendering configuration choice.
- Existing gun source `ArtSource/Weapons/CG_GrappleGun.blend` was reused without rebuilding or modifying it. Its original LOD0 parts are included as a hidden preview attachment on Hand_R in the source Blender file. The Unity visual has a nested instance of the existing saved `Assets/_Project/Prefabs/Weapons/GrappleGun.prefab` mounted on Hand_R in a length-preserving arm carry pose. The gameplay gun and muzzle references point to that instance. Gun preview is hidden in the clean Blender turnaround renders.
- Source and saved assets are editable without rerunning any authoring script. Tools are explicit offline operations; no import or play-mode builders were added.

## Visual iterations

Each pass was rendered and opened for visual comparison with the supplied concept.

1. Established oversized shell, black display, cap, vest, harness, spool and hover silhouette. Inspection identified temple intersections, washed yellow and a protruding visor.
2. Widened cap dome, raised/pitched brim, recessed display, enriched yellow. Inspection found residual corner intersections and a hidden badge.
3. Rounded-square crown clearance, forward badge placement, shorter lower straps, more backpack clearance and stronger studio contrast. Cap intersections cleared and chest proportions improved.
4. Shortened/widened vest panels; added articulated glove thumbs and knuckle forms. Inspection found white knuckles read as dots and the hover assembly looked filled.
5. Changed knuckles to charcoal, narrowed brim, removed filled emitter disc and refined yellow. Front, side and rear inspection showed the horizontal hover ring remained obscured from low angles.
6. Lowered/tilted the separate hover ring so its opening reads clearly, reduced emission and softened yellow gloss. Visually inspected the result, then rendered the actual optimized LOD0 for the final front, side, rear and three-quarter views.

Final export budgets: LOD0 **20,248 triangles**, LOD1 **9,626 triangles**, LOD2 **4,428 triangles**. Export cleanup removed degenerate spool-cap triangles and refreshed weighted surface normals before the final turnaround renders.

## Validation

See `Artifacts/GrappleThief/export_validation.json` for FBX round-trip mesh, bone, triangle, UV and skin-weight results. All three FBXs are reimported into empty Blender scenes to verify preserved hierarchy and skinning. Final screenshots show the optimized LOD0 surfaces, not only the high-density authoring components.

Headless Unity 6000.3.11f1 checks are recorded in `Artifacts/GrappleThief/Integration/Validation.txt`. They cover all three imported LODs, shared bones/materials, five clips with measurable motion, resolved animation paths, six sampled poses per clip, seamless idle/walk loops, actual Animator transitions through the existing ThiefAnimationDriver events, and ragdoll fall/recovery across eight connected bodies. Idle, Walk and Shoot PNGs in that folder render the saved prefab in Unity with the existing project toon materials.

The existing movement Speed, Shoot trigger, Dead flag and FrustrationSpeed parameter contracts are retained. Walk is an in-place hover cycle with body lean, bob and arm movement; the model has no legs. Root motion is disabled. GrapplerThief's existing observer RPC still triggers the shooting clip, while its existing LateUpdate aim drives the reused gun. No gameplay source was changed. Health, navigation, colliders, rope, network object serialization and configured attack settings are preserved; only visual/weapon references are rewired. The old block-shaped reel identification prop is replaced by the real backpack renderers across all three LODs.

`Installation.json` records that 63 retained component blocks preserve their existing values (apart from five intentional visual reference fields), all local prefab references resolve, the gameplay prefab GUID is unchanged, and installed assets match the validated staged bytes. Unity serialized several current script defaults that were previously implicit. Existing interactive Unity sessions were left untouched. A full networked gameplay session was not run.

Authoring tools are explicit operations in `Tools/Unity/IntegrateGrappleThief.cs` and `Tools/run-grapple-thief-integration.ps1`, operating in a private batch project. They do not run on import or Play mode, and do not automatically install or overwrite production assets.

## Combat follow-up

The Grappler's default and saved AimWindup are now zero. A ready shot fires immediately, using the current target aim point and committing its shot cue on the same frame. The normal cooldown between shots remains configurable. Grappler deaths unconditionally spawn one grapple-gun pickup in the thief's scene, independently of the shared thief weapon-drop chance.

`Artifacts/GrappleThief/Combat/CombatRegression.txt` records a headless Unity Play mode server check: immediate firing with no spawn delay, plus 32 network-spawned deaths across different random seeds with the shared weapon-drop chance forced to 0%. Every death produced exactly one grapple gun; repeated lethal damage produced no extra pickup, and additive-scene placement was verified. This follow-up changes Grappler combat/settings and the specialist death-drop branch; other thief drop chances retain their existing behavior.

The existing dropped pickup at `Assets/_Project/Resources/WeaponPickups/GrappleGun.prefab` now nests the saved actual weapon prefab instead of its former cube placeholder. All 12 meshes and three LODs reuse `CG_GrappleGun.fbx`; its box collider fits the weapon. The pickup GUID, root file ID, NetworkObject, NetworkTransform and rigidbody are preserved. `Artifacts/GrappleThief/Pickup/` contains the saved-prefab Unity render, checks and installation record. The server regression also verifies that each of the 32 actual death drops contains the real weapon meshes across all LODs.

