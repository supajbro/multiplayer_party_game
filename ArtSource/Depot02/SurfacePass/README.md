# Depot 02 interior surface pass

Implements concept C's layered utility walls with a restrained version of concept A's concrete floor treatment. The original shell, openings, signs, props, floor markings, collision and gameplay references are retained.

The installed depot is `Assets/_Project/Prefabs/World/depot_02.prefab`. Edit its `Depot02_Visuals/Depot02_SurfaceDetails` children to adjust or disable individual decorative assemblies in the Inspector. Mesh and material references are serialized. The matching standalone saved detail prefab is `Assets/_Project/Prefabs/World/Depot02Details/Depot02SurfaceDetails.prefab`.

The additions include vented kick panels, bumper rails, compact utility cabinets and conduits, rear access panels, three shallow perimeter service covers, and a mapped concrete finish with slab joints, tonal variation and faint wheel rubs. They add no colliders or runtime scripts. The floor finish sits 3mm above the original floor, beneath the original painted markings. The covers are decorative, at most 20mm above the existing collision floor.

Floor art and its material are in `Assets/_Project/Art/Environment/Depot02`. Change the floor material's Base Map and Smoothness in the Inspector to adjust the surface finish. Existing shared depot materials are reused for the wall details and remain unchanged.

`depot_02_surface_details.blend` is an editable source snapshot with the new geometry in the `Depot02_SurfaceDetails` collection and the floor texture packed. The original model file was read without saving changes. `Depot02_SurfacePass_Interior.png` is the Blender art preview; the `Depot02_Implemented_*.png` files are headless Unity renders of the installed prefab under review lighting.

Authoring is explicit and non-interactive: `Tools/Blender/detail_depot02_surface_pass.py`, `Tools/prepare_depot02_surface_pass.py`, `Tools/Unity/AuthorDepot02SurfacePass.cs`, and `Tools/install_depot02_surface_pass.py`. These tools are not import/reload hooks. Do not rerun the installer to edit an installed prefab; it intentionally refuses to overwrite existing decoration. Inspector edits to the saved assets do not require any builder.

The subsequent ribbon cleanup removes the exposed teal/yellow brand ribbons beside the staff entrance, which looked disconnected with the original sign disabled. The prefab uses saved replacement structure meshes in `Assets/_Project/Generated/Depot02/RibbonCleanup`; the original model and original shared LOD meshes remain unchanged. `RibbonCleanup.json` records the three mesh reference replacements and preservation check. The lowest LOD already omitted the ribbons. `Tools/Unity/RemoveDepot02Ribbons.cs` and `Tools/install_depot02_ribbon_cleanup.py` perform this explicit isolated edit. The Blender source snapshot above predates this prefab-only cleanup.

Validation records: `source-validation.json` fingerprints the original Blender objects; `prefab-preservation.json` records the preservation of existing serialized blocks; `SurfaceBuild.txt` and `SurfaceValidation.txt` record Unity asset checks. Only the existing visuals parent's child list changes when installing the added hierarchy.
