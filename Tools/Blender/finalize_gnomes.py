"""Package editable collections; export exactly five actions, no presentation objects."""
import bpy,bmesh,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'Assets/_Project/Models/Gnomes'
REVIEW=OUT/('Reviews~' if (OUT/'Reviews~').exists() else 'Reviews')
source=OUT/'GardenGnomes.blend'
if not source.exists():source=OUT/'Sources~/GardenGnomes.blend'
bpy.ops.wm.open_mainfile(filepath=str(source))
bpy.context.preferences.filepaths.save_version=0
sc=bpy.context.scene;rig=bpy.data.objects['AngryGnome_Rig'];rig.animation_data.action=None
for im in bpy.data.images:
 path=OUT/'Textures'/(im.name+'.png')
 if path.is_file():im.source='FILE';im.filepath=str(path);im.reload();im.pack()
valid={'Idle','AngryCharge_Run','MeleeAttack','HitReaction','Death'}
for a in list(bpy.data.actions):
 if a.name not in valid:bpy.data.actions.remove(a)
for pb in rig.pose.bones:pb.rotation_euler=(0,0,0);pb.location=(0,0,0)
normal=[];angry=[];shards=[];studio=[]
for o in list(sc.objects):
 if o==rig or o.parent==rig:angry.append(o)
 elif o.name.startswith('CeramicShard'):shards.append(o)
 elif 'bone' in o and o.name!='Studio floor':normal.append(o)
 else:studio.append(o)
for name,objects in [('NormalGnome_Editable',normal),('AngryGnome_Editable',angry),('NormalGnome_Fractured',shards),('ReviewStudio',studio)]:
 coll=bpy.data.collections.get(name)
 if not coll:coll=bpy.data.collections.new(name);sc.collection.children.link(coll)
 for o in objects:
  for c in list(o.users_collection):c.objects.unlink(o)
  coll.objects.link(o)
seen=set()
for o in normal+angry+shards:
 if o.type!='MESH' or o.data.name in seen:continue
 seen.add(o.data.name);bm=bmesh.new();bm.from_mesh(o.data)
 bmesh.ops.dissolve_degenerate(bm,dist=.000001,edges=list(bm.edges));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
def select(objects):
 bpy.ops.object.select_all(action='DESELECT')
 for o in objects:o.hide_set(False);o.select_set(True)
 bpy.context.view_layer.objects.active=objects[0]
copies=[]
for o in angry:
 if o.type=='MESH':
  d=o.copy();d.data=o.data.copy();sc.collection.objects.link(d);copies.append(d)
select(copies);bpy.ops.object.join();joined=bpy.context.object;joined.name='AngryGnome_Mesh'
select([rig,joined]);bpy.ops.export_scene.fbx(filepath=str(OUT/'AngryGnome.fbx'),use_selection=True,object_types={'MESH','ARMATURE'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,path_mode='RELATIVE')
bpy.data.objects.remove(joined,do_unlink=True)
copies=[]
for o in normal:
 d=o.copy();d.data=o.data.copy();sc.collection.objects.link(d);copies.append(d)
select(copies);bpy.ops.object.join();joined=bpy.context.object;joined.name='NormalGnome_Mesh';sc.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
bpy.ops.export_scene.fbx(filepath=str(OUT/'NormalGnome.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_anim=False,path_mode='RELATIVE');bpy.data.objects.remove(joined,do_unlink=True)
select(shards);bpy.ops.export_scene.fbx(filepath=str(OUT/'NormalGnome_Fractured.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_anim=False,path_mode='RELATIVE')
report={}
for name,objects in [('Normal',normal),('Angry',angry),('Fractured',shards)]:
 stats={'triangles':0,'loose_vertices':0,'zero_area_faces':0,'boundary_edges':0,'uv_meshes':0,'mesh_count':0}
 for o in objects:
  if o.type!='MESH':continue
  bm=bmesh.new();bm.from_mesh(o.data);stats['mesh_count']+=1
  stats['triangles']+=sum(len(f.verts)-2 for f in bm.faces);stats['loose_vertices']+=sum(not v.link_faces for v in bm.verts);stats['zero_area_faces']+=sum(f.calc_area()<1e-12 for f in bm.faces);stats['boundary_edges']+=sum(e.is_boundary for e in bm.edges);stats['uv_meshes']+=bool(o.data.uv_layers);bm.free()
 report[name]=stats
(REVIEW/'GeometryAudit.json').write_text(json.dumps(report,indent=2));print(report)
# Separate the profiles across the side camera's screen axis.
from mathutils import Vector
for o in normal:o.hide_render=False;o.location.y=-.4+o.location.y
rig.location=(0,.4,0)
for o in angry:o.hide_render=False
cam=sc.camera;cam.location=(5,0,.70);cam.rotation_euler=(Vector((0,0,.54))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=2.35
sc.render.filepath=str(REVIEW/'Side.png');bpy.ops.render.render(write_still=True)
for o in normal:o.location.y+=.4
rig.location=(0,0,0)
# Keep final source portable inside the requested output directory.
(OUT/'Sources~').mkdir(exist_ok=True)
for im in bpy.data.images:
 if im.source=='FILE' or im.filepath:im.filepath='//../Textures/'+im.name+'.png'
for o in normal:o.hide_render=False
for o in angry+shards:o.hide_render=True
select(normal)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Sources~/GardenGnomes.blend'))
if (OUT/'GardenGnomes.blend').exists():(OUT/'GardenGnomes.blend').unlink()
