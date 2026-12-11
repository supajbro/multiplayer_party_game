COUCH GUYS - MEDIUM DELIVERY COUCH MODELS

Three models authored in Blender 5.3, using the approved concept sheets:
01 Chesterfield: green diamond-tufted leather, rolled arms, ochre pillows,
   hand-set brass studs and turned walnut bun feet.
02 Harbour Chaise: ocean blue woven upholstery, fixed right chaise viewed
   from the front, ivory piping, oak plinth, brass feet and tasseled throw.
03 Sunset Club: coral velvet, scalloped fan back, curved walnut plinth,
   brass inlay and stepped geometric embroidery on the accent cushions.

Rounded, deliberately substantial forms and selective material detail follow
the easy couches and the detailed Couch Guys suburban house art direction.

MODEL EXPORTS
Assets/_Project/Models/Couch/Medium/medium_couch_01_chesterfield.fbx
Assets/_Project/Models/Couch/Medium/medium_couch_02_harbour_chaise.fbx
Assets/_Project/Models/Couch/Medium/medium_couch_03_sunset_club.fbx

EDITABLE BLENDER SOURCES
ArtSource/Couches/Medium/<matching_model_name>.blend
Named, individually editable upholstery, seams, trim, feet and accessories.
Each source includes its packed concept reference, packed texture maps,
studio lights and review camera. Studio objects are excluded from the FBX.
Sources remain outside Assets to avoid duplicate Unity .blend imports.

Metres. Blender X width, -Y front, Z up. FBX axes -Z forward, Y up,
matching the easy couch exports. Floor-centre origin, applied mesh transforms.
Each export contains LOD0, LOD1 and LOD2 meshes; only one LOD should be
shown at a time. Saved visual prefabs now configure the LODGroup automatically.
See mesh_statistics.json for dimensions and triangle counts.

TEXTURES AND MATERIAL
One shared 2048px padded atlas, one material slot per LOD.
BaseColor, Roughness, Metallic and Height PNG maps are under Medium/Textures.
Blender sources use the PBR maps. Unity model metadata maps the shared
material to Assets/_Project/Materials/Couch/Medium/MC_SharedUpholsteryAtlas.mat,
using the same Couch Guys/Toon Lit shader as the easy couches.
The toon material uses BaseColor; PBR maps are supplied for later material tuning.

AUTHORING AND REVIEW
Explicit Blender background authoring: Tools/Blender/generate_medium_couches.py
Metadata setup: Tools/prepare_medium_couches_assets.py (standard Python)
FBX round-trip validation: Tools/Blender/validate_medium_couches.py
No import/reload/Play-mode builders were added.

Front, Rear and Side renders show each editable source. The contact sheet
shows reimported FBX LOD0 geometry. validation.json records export checks.
SAVED DELIVERY PREFABS
Assets/_Project/Prefabs/Couches/Medium/MediumCouch_01.prefab (Chesterfield)
Assets/_Project/Prefabs/Couches/Medium/MediumCouch_02.prefab (Harbour Chaise)
Assets/_Project/Prefabs/Couches/Medium/MediumCouch_03.prefab (Sunset Club)
Each prefab contains its model, three LODs, Couch Guys Toon material and
an editable CouchVisualBounds collision envelope. Physics and network
components stay on the existing shared Couch.prefab, matching Easy deliveries.
MediumDelivery.asset exposes the three prefabs as an Inspector-editable pool.
The server randomly selects one per Medium delivery and synchronizes the
variant index; clients and late joiners instantiate the same saved visual.
Easy indices remain unchanged; Hard now uses its separate three-model luxury pool.
Explicit missing-prefab authoring: CouchGuys.Editor.MediumCouchAuthoring.Author
Never regenerates existing prefabs or runs on import/reload/entering Play mode.
Unity batch validation reports: Artifacts/MediumCouches.
The interactive Unity Editor was not opened or controlled.
