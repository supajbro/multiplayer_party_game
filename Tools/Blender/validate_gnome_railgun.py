import bpy,bmesh,json,math
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'Assets/_Project/Models/Weapons/Railgun';REV=ROOT/'Artifacts/Railgun'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'Sources~/GnomeRailgun.blend'))
root=bpy.data.objects['GnomeRailgun'];sc=bpy.context.scene;report={}
for ob in root.children:
    if ob.type!='MESH':continue
    bm=bmesh.new();bm.from_mesh(ob.data);boundary=[v for v in bm.verts if v.is_boundary]
    if boundary:bmesh.ops.remove_doubles(bm,verts=boundary,dist=.0035)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(ob.data);bm.free()
# Every opaque surface already uses the same PBR atlas. Share one static renderer.
static=[o for o in root.children if o.type=='MESH' and not o.name.startswith('Energy') and o.name!='GR_NoseCeramic']
atlas=bpy.data.materials.get('GR_SurfaceAtlas') or bpy.data.materials['GR_RedGlaze'].copy();atlas.name='GR_SurfaceAtlas'
bpy.ops.object.select_all(action='DESELECT')
for ob in static:
    ob.data.materials.clear();ob.data.materials.append(atlas);ob.select_set(True)
bpy.context.view_layer.objects.active=static[0];bpy.ops.object.join();bpy.context.object.name='StaticSurfaceAtlas'
for ob in root.children:
    if ob.type!='MESH':continue
    bm=bmesh.new();bm.from_mesh(ob.data)
    report[ob.name]={'triangles':len(ob.data.polygons),'boundary_edges':sum(e.is_boundary for e in bm.edges),'non_manifold_edges':sum(not e.is_manifold for e in bm.edges),'loose_vertices':sum(not v.link_edges for v in bm.verts),'degenerate_faces':sum(f.calc_area()<1e-12 for f in bm.faces),'uv_finite':all(math.isfinite(c) for l in ob.data.uv_layers.active.data for c in l.uv),'vertices_finite':all(math.isfinite(c) for v in ob.data.vertices for c in v.co)}
    bm.free()
(REV/'TopologyReport.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2),flush=True)
assert all(r['boundary_edges']==0 and r['non_manifold_edges']==0 and r['degenerate_faces']==0 for r in report.values()),'Topology requires correction'
bpy.ops.object.select_all(action='DESELECT');root.select_set(True)
for ob in root.children:ob.select_set(True)
bpy.context.view_layer.objects.active=root
bpy.ops.export_scene.fbx(filepath=str(OUT/'GnomeRailgun.fbx'),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_space_transform=True,add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Sources~/GnomeRailgun.blend'))
geom=json.loads((REV/'GeometryReport.json').read_text());geom['pass']=8;geom['mesh_objects']=len(report);geom['triangles']=sum(r['triangles'] for r in report.values());geom['materials']=['GR_SurfaceAtlas','GR_NoseCeramic','GR_EnergyCore','GR_EnergyRings'];(REV/'GeometryReport.json').write_text(json.dumps(geom,indent=2))
(REV/'Pass08').mkdir(exist_ok=True)
# Re-render the saved deliverable, after topology cleanup and renderer consolidation.
target=Vector((0,-.17,.145));cam=sc.camera
views={'Side':(-1.5,0,.12),'ThreeQuarter':(-1.35,-1.6,.75),'Front':(.0,-2,.26),'Rear':(-.65,2,.40)}
for name,d in views.items():
    cam.location=target+Vector(d);cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.filepath=str(REV/'Pass08'/(name+'.png'));bpy.ops.render.render(write_still=True)
print('SAVED_SOURCE_VALIDATED',flush=True)
