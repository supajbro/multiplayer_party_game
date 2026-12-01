import bpy
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'Assets/_Project/Models/Jetpack/CouchGuys_Jetpack.blend'))
bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.collections['EXPORT - Jetpack'].objects:o.select_set(True)
for name,forward,up in [('BakedNegativeZ','-Z','Y'),('BakedPositiveZ','Z','Y'),('NativeZUp','Y','Z')]:
    bpy.ops.export_scene.fbx(filepath=str(Path(__file__).parent/(name+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward=forward,axis_up=up,use_space_transform=True,bake_space_transform=True,bake_anim=False,add_leaf_bones=False,mesh_smooth_type='FACE')
