# Flame Couch

Model-only delivery, authored against the supplied red four-seat Flame Couch concept.

## Files

- `FlameCouch.blend`: editable Blender 5.3 source, metre units, four named LOD collections and a separate `STAGING_NOT_EXPORTED` collection for the studio floor, lights and camera.
- `FlameCouch_LOD0.fbx` through `FlameCouch_LOD3.fbx`: individual Unity exports with the same root, attachment markers, material names and mechanical pivots.
- `FlameCouch_AllLODs.fbx`: all four levels in one hierarchy. Assign the desired renderers to an LODGroup when integrating; this delivery does not add a gameplay prefab or LOD-switching component.
- `Materials/`: ten saved URP/Lit materials, including independently controlled orange and cyan emission. FBX importer metadata remaps the material names to these assets.
- `Review/FinalViews.png`, `Review/LODComparison.png`, individual view renders, iteration renders and `FourRobotFit*.png`: actual Blender renders, not generated concept images.
- `GeometryReport.json` and `ValidationReport.json`: geometry budgets, bounds, symmetry, UV/transform checks, FBX round-trip counts and player fit measurements.

## Geometry

| Level | Triangles | Relative to LOD0 |
|---|---:|---:|
| LOD0 | 42,724 | 100% |
| LOD1 | 27,940 | 65.40% |
| LOD2 | 13,088 | 30.63% |
| LOD3 | 4,386 | 10.27% |

Counts include the visible couch, exhausts, hover discs and emission geometry. They exclude studio objects, empty transforms and review robots. All four levels have zero zero-area faces and exact bilateral mesh symmetry; FBX reimport preserves each count. UVs are explicitly unwrapped on all meshes. Geometry is triangulated, with applied rotation and scale. The LOD0 envelope is approximately 7.347 m wide, 2.772 m deep and 2.986 m above the ground origin.

LOD comparison uses identical camera, lighting and materials. LOD1 closely preserves the full-detail surface. LOD2 simplifies cushion corners and pipe sections. LOD3 is intentionally faceted for distance viewing, retaining the four-seat outline, four exhausts, arms, chassis and hover footprint. Suggested starting screen-height thresholds for later integration are 0.60 / 0.30 / 0.12 / 0.025; tune against the actual game camera.

## Transforms and material control

Blender uses X across the couch, -Y forward and Z up. FBX conversion gives Unity +Z forward and +Y up, at one Unity unit per metre. The root origin is centred on the ground hover footprint. `Seat_01` through `Seat_04` are ordered across the authored X axis at 1.3054 m intervals, at a cushion surface height of 1.15 m. They are placement origins for the robot base, not hip-bone offsets.

`Exhaust_01` through `Exhaust_04` sit at the four nozzle exits; their local +Z axes point along the emission direction. Exhausts 01/02 form one mirrored rear pair and 03/04 form the other. The named exhaust housing meshes pivot at their sockets. Hover housing meshes pivot at their disc centres.

Each level contains 18 meshes: body, front/side/rear orange lighting, four exhaust housings, four exhaust glow meshes, four hover housings and four cyan glow meshes. Each glow is parented to its corresponding housing with an identity local transform, so housing animation carries the glow. `FC_OrangeEmission` and `FC_CyanEmission` remain separate materials. No wheels, cushions, blankets, belts, front logo, smoke geometry, particle systems or vehicle code are included.

The source leather has a subtle procedural grain for studio rendering. URP materials reproduce its base colour, metallic value and roughness/smoothness without that procedural micro-bump; they require no external textures. The same material assets are shared across every LOD.

## Robot clearance

Fit review imports the existing unarmed `CouchGuy_Redesigned.fbx` body at the project's established 0.5 player-model scale. Its overall width is 1.205 m and depth is 0.735 m. Each seat pad is 1.252 m wide by 1.38 m deep; adjacent robots have approximately 0.100 m shoulder clearance, with approximately 0.045 m clearance to the inside of each outer armrest. Front, side and perspective renders inspect the neutral pose with its hover base resting on the seat. Weapons and animated pose extremes are outside this model-only fit check.

## Visual iterations

1. Rendered the initial silhouette and materials. Identified square armrest caps, washed-out red and oversized yellow trim.
2. Rounded upholstery profiles and adjusted lighting/roughness. Identified raised-looking flame graphics and a back shell obscuring the trim.
3. Lowered the back shell, widened seat spacing using the measured robot, and tested fitted flame graphics. Identified graphics sinking into the curved sides and excessively broad yellow backing.
4. Tested narrower piping and denser fitted livery, and separated overlapping exhaust rims. Rear/side renders revealed piping arches and persistent side-decal clipping.
5. Replaced the piping with an explicit rounded-rectangle profile and simplified the side livery placement. Inspected final perspective, front, rear, side, top and matched LOD renders. Finalised exact symmetry, independent glow meshes and stable FBX topology, then repeated geometry and robot-fit validation.

## Authoring tools

Explicit scripts are under `Tools/Blender/`: `build_flame_couch.py -- 5`, then `finalize_flame_couch.py -- render`, and `validate_flame_couch.py`. `Tools/prepare_flame_couch.py` writes URP material/import metadata and an isolated Unity QA project; `Tools/flame_couch_review_sheets.py` assembles the render contact sheets. These tools do not run on import, script reload or Play mode. The saved model is editable without running them. Rebuilding intentionally replaces this model's authoring output; preserve later artist edits before doing so.

Unity batch-check outcome is recorded separately in `UnityValidation.txt`.
