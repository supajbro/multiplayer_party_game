House_01 / first medium house concept upgrade

Editable Blender source: MediumHouse01Concept_Concept.blend (Blender 5.2 LTS).
Game prefab: Assets/_Project/Prefabs/Houses/House_01.prefab.
Game model: Assets/_Project/Models/Houses/MediumHouses/MediumHouse01Concept/MediumHouse01Concept_Concept.fbx.
Game materials: Assets/_Project/Art/Houses/MediumHouse01Concept/.

Four saved mesh LODs, one renderer/submesh/shared atlas material per level.
Imported triangle counts: 60,843 / 13,339 / 6,399 / 5,127.
Existing distance thresholds: 40 / 80 / 140 metres.
Mesh Read/Write disabled; GPU instancing enabled on the shared URP material.
One opaque color atlas plus a small static emission mask for amber lanterns.
No additional realtime lights or transparent window/foliage passes.
No target-device FPS benchmark was performed.

Original prefab GUID, gameplay object IDs, colliders, road/delivery/access anchors and Inspector references are retained.
Original Blender/FBX source is unchanged. Retired visual renderers stay disabled to preserve existing references.
The House_01 editor wrapper helper now creates a missing asset only, preserving this saved prefab on reload.
No runtime visual builder or automatic regeneration of this model is installed.

Blender -Y is the front. Keep the new FBX root's unit/axis conversion and existing VisualRoot placement in Unity.
LOD0 opens visible in Blender; the other authored LOD collections are hidden for editing convenience.
The saved material, atlas and emission texture can be edited independently of the generation scripts.

Review photos and validation: Artifacts/MediumHouse01Concept/.
Runtime photos use the original skybox and existing region lighting, with normal distance LOD selection.
