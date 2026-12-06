Queenslander small_house_02 concept upgrade

Editable Blender source: QueenslanderConcept_Concept.blend (Blender 5.2 LTS).
Saved game prefab: Assets/_Project/Prefabs/Houses/small_house_02.prefab.
New model: Assets/_Project/Models/Houses/SmallHouses/QueenslanderConcept/QueenslanderConcept_Concept.fbx.
Shared URP material/texture: Assets/_Project/Art/Houses/QueenslanderConcept/QLC_Atlas.

Four authored LODs, each a single material-batched mesh/submesh.
Triangle counts before Unity import: 30,036 / 17,844 / 3,528 / 2,416.
The same atlas material is reused across all LODs and instances, with GPU instancing enabled.
Read/Write is disabled on the imported model to avoid keeping an extra runtime CPU mesh copy.
No additional realtime lights are used. All surfaces are opaque, including stylized window reflections.
Existing region distance LOD thresholds are preserved.

In Blender, LOD0 is visible; the remaining detail-level collections are hidden for editing convenience.
Front is Blender -Y. Retain the imported root's unit/axis conversion in Unity.
Existing collision objects, road/delivery anchors and serialized access templates are preserved.
The original Blender/FBX model is untouched. Retired prefab renderers remain disabled to preserve object IDs.
No automatic rebuilding or runtime hierarchy generation is installed.
The atlas image and saved material can be edited independently of the authoring scripts.

Validation and actual runtime photos: Artifacts/QueenslanderConcept/.
The runtime image uses the existing region lighting and original skybox, with normal distance LOD selection.
