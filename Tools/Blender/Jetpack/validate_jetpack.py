import bpy, bmesh, json, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
OUT=ROOT/'Assets/_Project/Models/Jetpack'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'CouchGuys_Jetpack.blend'))
assets=bpy.data.collections['EXPORT - Jetpack'];root=bpy.data.objects['Jetpack_Mount']
meshes=[o for o in assets.objects if o.type=='MESH']
report={'objects':{},'mount_blender':list(root['mount_blender_player_space_m'])}
pts=[]
for o in meshes:
    bm=bmesh.new();bm.from_mesh(o.data)
    report['objects'][o.name]={'vertices':len(bm.verts),'triangles':sum(len(f.verts)-2 for f in bm.faces),'non_manifold_edges':sum(not e.is_manifold for e in bm.edges),'loose_vertices':sum(not v.link_edges for v in bm.verts),'uv_layers':len(o.data.uv_layers),'scale':list(o.scale)}
    assert all(e.is_manifold for e in bm.edges),o.name
    assert len(o.data.uv_layers)>0,o.name
    bm.free();pts.extend(o.matrix_world@v.co for v in o.data.vertices)
report['bounds_blender']={'min':[min(p[i] for p in pts) for i in range(3)],'max':[max(p[i] for p in pts) for i in range(3)]}
report['dimensions_m']=[max(p[i] for p in pts)-min(p[i] for p in pts) for i in range(3)]
report['triangles']=sum(v['triangles'] for v in report['objects'].values())
report['mesh_count']=len(meshes)
root.location=Vector(report['mount_blender']);bpy.context.view_layer.update()
deps=bpy.context.evaluated_depsgraph_get()
def tree(o):
    ev=o.evaluated_get(deps);m=ev.to_mesh()
    t=BVHTree.FromPolygons([ev.matrix_world@v.co for v in m.vertices],[list(p.vertices) for p in m.polygons])
    ev.to_mesh_clear();return t
reference=bpy.data.collections.get('REFERENCE_ONLY - original robot, excluded from FBX')
if not reference:
    reference=bpy.data.collections.new('TEMP_ROBOT_REFERENCE');bpy.context.scene.collection.children.link(reference)
    with bpy.data.libraries.load(str(ROOT/'Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.blend'),link=False) as (src,dst):
        dst.objects=[n for n in src.objects if not n.startswith(('Studio','Weapon','CouchGuy_HeroCamera'))]
    for o in dst.objects:
        if o:
            reference.objects.link(o)
            if o.animation_data:o.animation_data_clear()
            if o.type=='ARMATURE':o.data.pose_position='REST'
if reference:
    reference.hide_viewport=False;bpy.context.view_layer.update()
    critical=[o for o in reference.objects if o.type=='MESH' and (o.name.startswith(('Torso','Head','UpperArm','Forearm','Shoulder','Elbow','Hand','Wrist','Hover')))]
    trees={o.name:tree(o) for o in critical}
    overlaps=[]
    for o in meshes:
        t=tree(o)
        for name,rt in trees.items():
            count=len(t.overlap(rt))
            if count:overlaps.append({'jetpack':o.name,'robot':name,'triangle_pairs':count})
    report['mounted_surface_intersections']=overlaps
    lower=[o for o in critical if o.name.startswith('Hover')]
    lower_top=max((o.matrix_world@Vector(v)).z for o in lower for v in o.bound_box)
    report['lower_ring_vertical_clearance_m']=min(p.z for p in pts)+root.location.z-lower_top
root.location=(0,0,0);bpy.context.view_layer.update()
# FBX round trip in an isolated scene. Compare metre bounds and named origins.
original_bounds=report['bounds_blender'];original_count=len(meshes)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(OUT/'CouchGuys_Jetpack.fbx'))
roundmeshes=[o for o in bpy.data.objects if o.type=='MESH']
rawpts=[o.matrix_world@v.co for o in roundmeshes for v in o.data.vertices]
# Unity-ready FBX is mirrored in Blender's Y basis when reimported into Blender.
# Convert that presentation basis back before comparing the authored dimensions.
roundpts=[Vector((p.x,-p.y,p.z)) for p in rawpts]
bounds={'min':[min(p[i] for p in roundpts) for i in range(3)],'max':[max(p[i] for p in roundpts) for i in range(3)]}
err=max(abs(bounds[k][i]-original_bounds[k][i]) for k in ('min','max') for i in range(3))
report['fbx_roundtrip']={'mesh_count':len(roundmeshes),'max_bounds_error_m':err,'objects':list(bpy.data.objects.keys()),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in roundmeshes),'basis_note':'Reimport Y reflected back to source Blender basis; Unity import is the authoritative orientation check.'}
assert err<.00001 and len(roundmeshes)==original_count
for n in ('Jetpack_Mount','Thruster_L','Thruster_R','Exhaust_Origin_L','Exhaust_Origin_R','Attachment_Origin'):assert n in bpy.data.objects,n
report['fbx_roundtrip']['exhaust_direction_blender']={n:list(bpy.data.objects[n].matrix_world.to_3x3()@Vector((0,0,1))) for n in ('Exhaust_Origin_L','Exhaust_Origin_R')}
for n in ('Exhaust_Origin_L','Exhaust_Origin_R'):assert abs((bpy.data.objects[n].matrix_world.to_3x3()@Vector((0,0,1))).z)>.99
(OUT/'Review/Validation.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
