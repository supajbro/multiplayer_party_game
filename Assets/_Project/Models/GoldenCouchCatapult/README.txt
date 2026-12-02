GOLDEN COUCH CATAPULT / COUCH GUYS

Delivery
GoldenCouchCatapult.blend: editable mesh parts, materials, mechanical skeleton,
expression drivers, five named actions, full source sequence and studio lighting.
GoldenCouchCatapult.fbx: assembled bind pose and sampled Generic skeleton.
Materials/: seven URP Lit materials, remapped through the FBX importer metadata.
Review/: rendered front, rear, side, perspective, wind-up, launch poses,
135-degree heading example and four actual project robots at player model scale.
No gameplay, interaction, player launching, networking or runtime builder is included.

Controls in Blender
Select GCC_Rig > Object Properties > Custom Properties.
direction_deg: unlimited heading around Blender Z; 360 degrees is a full turn.
launch_angle_deg: -15 degrees (wind-up) through 0 (idle) to +60 (front elevated).
The Couch, Arm_L/R, Barrel_L/R and Rod_L/R bones remain separate rigid members.
Both arms and all piston members derive from the same elevation value. The base
stays fixed while the Yaw bone turns the platform and the complete mechanism.
Unlink the active action to adjust properties freely without timeline overrides.
The source contains no handlers and does not require running Python to use its rig.

Animations (30 fps)
Idle: 2 seconds, loop. Gentle synchronized 1.2-degree mechanical breathing.
WindUp: 1.167 seconds, neutral to -15 degrees.
Launch: 0.6 seconds, -15 to +60 degrees with a fast rise and settling ease.
Reset: 1.5 seconds, +60 back to neutral.
LaunchAngle: 2.5 seconds, linear -15 through +60 degrees; pose sampling clip.
GCC_SourceSequence combines these ranges, with named timeline markers.

Independent gameplay controls, for future integration
In Unity use GoldenCouchCatapult.fbx, a Generic rig with exposed transforms.
Yaw is unkeyed in every imported animation. Set the Yaw transform's local Y
heading independently of launch playback. Base and stairs stay stationary.
LaunchAngle can be sampled at normalized time (desired_degrees + 15) / 75.
This changes the entire articulated mechanism coherently, including the pistons;
rotating Couch alone does not solve the mechanism. Clamp elevation to [-15, 60].
No control scripts or Animator Controller have been installed. Motion is visual;
collision/physics, launch tuning and gameplay animation graphs remain future work.

Scale and seating
Metres, Unity Y up. Foundation diameter 7.30m. Couch width about 6.35m.
Four cushions, each 1.18m pitch. Four seating reference centres in couch-local
Blender coordinates: X = -1.83, -0.61, +0.61, +1.83; Y = -0.18; Z = 0.80.
These are cushion contact points, not the robot root position. The fit renders
use CouchGuy_Redesigned.fbx at 0.5 scale, matching the player's model scale.
Rest-pose robot width is 1.205m, leaving 15mm between adjacent arm envelopes.
No robot geometry is included in the exported catapult.

Geometry and materials
One combined FBX skinned mesh, nine bones, seven material slots, one rigid
weight per vertex. Blender triangulation count 50,664; Unity imports 50,244
triangles after removing degenerate faces. Source meshes remain separate.
No textures or external linked libraries are required. Cyan emission is set on
the material; any visible bloom depends on the destination scene's post effects.
The studio floor, lights and review camera are excluded from the FBX.
The .blend is the authoring source; use the FBX for the runtime model to avoid
depending on a local native Blender installation for Unity's .blend import.

Five reviewed iterations
1: established silhouette, circular station, four cushions, mechanical parts.
   Render review found rotation-mode mismatch and stairs obscuring the emblem.
2: corrected Euler driver modes and step heights; closed upholstery backing.
   Reviewed the wind-up and 60-degree launch pose for connection and clearance.
3: added upholstery border piping and reduced small-detail curve tessellation.
   Reviewed rear coverage, gold/cyan materials and a combined heading/launch pose.
4: reviewed front/rear/side/perspective and multiple launch elevations.
   Consolidated the exported geometry; inspected assembled export rest transforms.
5: reduced geometry from 64,856 to 50,664 triangles; retained the silhouette.
   Reviewed final renders, four-robot fit, mechanical sweep and Unity import.
Export verification additionally removed constant yaw animation curves so clips
cannot overwrite direction, and checked all five clips in headless Unity.

Validation
MechanicalValidation.json: 64 angle/heading combinations, maximum upper hinge
error 0.000000321m, minimum piston overlap 0.278m and minimum vertical couch to
turntable clearance 1.123m. Arm vs piston surface intersection checks passed for
16 elevation samples; intended hinge contacts and telescoping overlap are excluded.
UnityValidation.txt: Unity 6000.3.11f1 isolated batch import passed. Verified mesh,
materials, nine bones, assembled bind pose, five clips, unkeyed yaw, 21 samples
per clip for each arm and an independent 137-degree heading change.
The interactive Unity Editor was never controlled. Full game-scene testing and
in-game material lighting were outside this model-only task.

Explicit offline authoring / validation tools
Tools/Blender/build_golden_couch_catapult.py (iteration 1..5)
Tools/Blender/export_golden_couch_catapult.py (re-export saved source only)
Tools/Blender/validate_golden_couch_catapult.py
Tools/prepare_golden_couch_catapult.py (first-time metadata and isolated QA stage)
Tools/Unity/ValidateGoldenCouchCatapult.cs (run only in the isolated QA project)
The preparation script initializes metadata; it is not an automatic asset hook.
Preserve the delivered FBX .meta, which contains the validated clip ranges.
