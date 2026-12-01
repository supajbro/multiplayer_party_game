"""Pack the reviewed geometry without altering its appearance."""
import bpy
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];OUT=ROOT/'Assets/_Project/Models/Jetpack'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'CouchGuys_Jetpack.blend'))
assets=bpy.data.collections['EXPORT - Jetpack'];root=bpy.data.objects['Jetpack_Mount']
static=[o for o in assets.objects if o.type=='MESH' and not o.name.startswith('Thruster_')]
bpy.ops.object.select_all(action='DESELECT')
for o in static:o.select_set(True)
bpy.context.view_layer.objects.active=static[0];bpy.ops.object.join();body=static[0];body.name='Jetpack_Body'
bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
reference=bpy.data.collections.get('REFERENCE_ONLY - original robot, excluded from FBX')
if reference:
    for o in list(reference.objects):bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.collections.remove(reference)
# Keep only meshes, materials, empties, and the deliberately retained render studio.
bpy.data.orphans_purge(do_recursive=True)
bpy.ops.object.select_all(action='DESELECT')
for o in assets.objects:o.select_set(True)
bpy.context.view_layer.objects.active=root
# FBX export is handled by export_jetpack.py, which explicitly bakes the Unity basis.
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'CouchGuys_Jetpack.blend'))
print('FINALIZED',[(o.name,len(o.data.polygons)) for o in assets.objects if o.type=='MESH'])
