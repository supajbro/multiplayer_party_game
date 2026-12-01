BALLOON BUDDY / COUCH GUYS

Contents
BalloonBuddy.blend: editable quad mesh, 12 bone rig, weighted skin, dance action,
packed base colour, physically shaded latex, and presentation lights/camera.
BalloonBuddy.fbx: character and baked skeletal dance. Studio objects excluded.
BalloonBuddy_Dance.fbx: separate baked animation and skeleton.
Textures/BalloonBuddy_BaseColor.png: padded 1024px sRGB UV texture.
BalloonBuddy_Latex.mat and BalloonBuddyLatex.shader: URP material derived from
the existing Balloon Gun's Couch Guys Toon Lit material and shader. Retains its
pink/blue palette, toon specular and rim lighting; adds subtle thin-latex
backlighting. This is a real-time approximation of the Blender transmission
and thin-film shading, not screen-space refraction or transparent blending.
Renders: final six-angle/pose presentation and intermediate review renders.

Import
Copy this folder intact to Assets/_Project/Models/Balloon. FBX metadata selects
Generic animation, remaps the latex material and enables the looping dance.
Clip is 4 seconds, 30 fps, 121 keys including the matching endpoint. Use the
mesh FBX for the character; the second FBX supplies animation separately.
Do not import the separate animation FBX as a second visible character.
No Animator Controller, prefab or gameplay is supplied.
Source mesh faces -Y with Z up; FBX converts to Unity forward/up axes, metres.
Source dimensions: about 2.20m wide, 0.69m deep, 2.43m high in rest pose.

Mesh / rig
One closed continuous mesh; 16,766 vertices, 16,764 quads / 33,528 triangles.
12 bones, up to four normalized influences per vertex. Armature-driven root,
pelvis, spine, crown, two arm/hand pairs and two thigh/foot pairs.
Squash/stretch uses bone scaling. Scale curves are retained in FBX metadata.

Five refinement passes
1. Union silhouette, quad remeshing, rounded transitions; corrected UV padding
   and colour conversion after inspecting the first silhouette render.
2. Added baked dance, alternating kicks, delayed arm swings and secondary body
   motion. Render inspection revealed heat-weight spill in the chest/crotch.
3. Repainted anatomical weight envelopes; softened central hip falloff to remove
   crotch pinching. Tightened latex roughness and inspected a dance render.
4. Rendered turnaround and both kick poses; checked loop endpoint, contact and
   FBX export. Motion review identified local-axis sway/contact corrections.
5. Corrected body sway and floor compensation in bone local axes, packed source
   texture and rendered final front/side/back/three-quarter and dance views.

Validation
Validation.json records topology, normalized weights, 25 sampled dance frames,
nonadjacent triangle intersection checks, exact loop closure and FBX roundtrip.
No open/nonmanifold edges, unweighted vertices, sampled self-intersections or
loop vertex mismatch. FBX reimport contains one mesh, one skeleton and action.
Unity Editor import and shader compilation were not run. Review the final
material under the project's own lighting; Blender images use a staged studio.

Scope: character geometry, materials, skeleton and animation only.
