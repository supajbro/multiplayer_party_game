"""Export the reviewed Blender source in an explicit Unity basis.
Reflection is baked into mesh coordinates, not a negative object scale.
"""
import bpy,bmesh,math
from pathlib import Path
from mathutils import Matrix,Vector
ROOT=Path(__file__).resolve().parents[3];OUT=ROOT/'Assets/_Project/Models/Jetpack'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'CouchGuys_Jetpack.blend'))
assets=bpy.data.collections['EXPORT - Jetpack']
T=Matrix(((1,0,0),(0,0,1),(0,1,0)))
for o in assets.objects:
    o.location=T@o.location
    if o.type=='MESH':
        normals={(p.index,o.data.loops[i].vertex_index):(T@o.data.corner_normals[i].vector).normalized() for p in o.data.polygons for i in p.loop_indices}
        o.data.transform(T.to_4x4())
        o.data.flip_normals()
        ordered=[None]*len(o.data.loops)
        for p in o.data.polygons:
            for i in p.loop_indices:ordered[i]=normals[(p.index,o.data.loops[i].vertex_index)]
        o.data.normals_split_custom_set(ordered)
    elif o.name.startswith('Exhaust_Origin'):
        o.rotation_euler=(-math.pi/2,0,0)
    else:o.rotation_euler=(0,0,0)
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
for o in assets.objects:o.select_set(True)
bpy.context.view_layer.objects.active=bpy.data.objects['Jetpack_Mount']
bpy.ops.export_scene.fbx(filepath=str(OUT/'CouchGuys_Jetpack.fbx'),use_selection=True,object_types={'MESH','EMPTY'},global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=False,bake_space_transform=False,bake_anim=False,add_leaf_bones=False,use_custom_props=True,mesh_smooth_type='FACE',use_triangles=True)
print('Unity basis export complete; source blend unchanged.')
