COUCH GUYS - HARD DELIVERY COUCHES

01 Sovereign: peacock teal velvet, sculpted arched back, champagne trim,
   walnut frame, carved botanical accents and pearl/amber cushions.
02 Pearl Atelier: ivory boucle crescent chaise, saddle leather rear shell,
   smoked oak plinth and two narrow champagne inlays.
03 Midnight Penthouse: plum leather, figured walnut wraparound shell,
   diamond-stitched exterior arm panels and bronze sled feet.

SAVED ASSETS
Assets/_Project/Prefabs/Couches/Hard/HardCouch_01.prefab
Assets/_Project/Prefabs/Couches/Hard/HardCouch_02.prefab
Assets/_Project/Prefabs/Couches/Hard/HardCouch_03.prefab
Assets/_Project/Settings/Delivery/HardDelivery.asset exposes the three-entry pool.
The shared Couch.prefab references this config. Each hard delivery independently
selects one entry uniformly on the server; the existing FishNet variant SyncVar
replicates the selection to current and late-joining clients.
Reserved indices: original models 0-2, Easy 3-12, Medium 13-15, Hard 16-18.
Easy and Medium keep their existing pools and indices.

VEHICLE PROPORTIONS
Geometry is fitted at authoring time; no runtime rescaling or rebuilding.
All three are 2.24m wide with centred floor pivots and unit prefab scale.
Unity width / height / depth in metres, approximately:
Sovereign          2.24 / 1.245 / 0.761
Pearl Atelier      2.24 / 0.865 / 1.100
Midnight Penthouse 2.24 / 0.825 / 0.749
The original 3.2-3.5m concept proportions were adapted to the saved vehicle docks.
Sled limit: 2.32m width / 1.20m depth. The deepest model retains 10cm total
depth clearance and all retain 8cm total width clearance in that dock.
Batch fit checks place each model in every actual saved mount on the delivery
truck, thief getaway truck, sled and couch-capable magnetic hoverboard. They
check solid-collider penetration and simultaneous cargo overlap. Weapon-only
hoverboards retain their existing no-couch rule. Shopping trolleys transport
carriers rather than mounting a couch inside their basket.

ART AND CUSTOMIZATION
ArtSource/Couches/Hard/<model>.blend contains individually named editable parts,
packed concept reference, packed PBR atlases, studio lighting and review camera.
Assets/_Project/Models/Couch/Hard contains FBX exports and four 2048px maps.
Each visual uses three descending LODs (about 36k/17.3k/7.2k triangles), one
shared Couch Guys Toon atlas material and an Inspector-editable CouchVisualBounds
profile, including all four grab positions. Existing network physics stays on
the shared Couch prefab. The source references are saved in Concepts/Couches/Hard.
The Unity Toon material uses BaseColor; PBR maps remain available for tuning.

OFFLINE TOOLS
Blender background: Tools/Blender/generate_hard_couches.py
FBX round-trip: Tools/Blender/validate_hard_couches.py
Metadata only: Tools/prepare_hard_couches.py
Stage current sources/art: Tools/stage_hard_couches.py
Unity batch: Tools/run-hard-couches.ps1 Author | Review | Validate | Tests
Explicit prefab authoring: CouchGuys.Editor.HardCouchAuthoring.Author
Author only creates missing prefabs; never overwrites Inspector customizations.
No new import/reload/Play-mode asset builders or runtime hierarchy builders.

REVIEW
Artifacts/HardCouches contains actual Unity render passes and validation reports.
hard_couches_contact_sheet.png here shows reimported final FBX geometry in Blender.
The interactive Unity Editor was not opened or controlled.
