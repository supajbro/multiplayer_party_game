import bpy,bmesh,json,sys
from mathutils import Matrix,Vector
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'Assets/_Project/Models/FlameCouch'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'FlameCouch.blend'))
for o in list(bpy.data.objects):
 if o.type=='MESH' and len(o.data.polygons)==0:bpy.data.objects.remove(o,do_unlink=True)
before=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(OUT/'FlameCouch_LOD3.fbx'))
imported=[o for o in bpy.data.objects if o not in before]
# Canonicalize the lowest-detail body through FBX, which removes two overlapping
# faces produced at an upholstery intersection by the collapse reducer.
src=bpy.data.objects['Body_LOD3'];imp=next(o for o in imported if o.type=='MESH' and o.name.startswith('Body_LOD3'))
source_seat=bpy.data.objects['Seat_01'].matrix_world.translation
import_seat=next(o for o in imported if o.name.startswith('Seat_01')).matrix_world.translation
undo=Matrix.Rotation(3.141592653589793,4,'Z') if source_seat.x*import_seat.x+source_seat.y*import_seat.y<0 else Matrix.Identity(4)
me=imp.data.copy();me.transform(src.matrix_world.inverted()@undo@imp.matrix_world)
for i,m in enumerate(me.materials):
 if m and m.name.rsplit('.',1)[-1].isdigit():me.materials[i]=bpy.data.materials.get(m.name.rsplit('.',1)[0],m)
src.data=me
for o in imported:bpy.data.objects.remove(o,do_unlink=True)
lods=[[o for o in bpy.data.objects if o.type=='MESH' and o.name.endswith('_LOD'+str(l))] for l in range(4)]
for level,obs in enumerate(lods):
 for group in ['Body','Emission_Orange']:
  o=next(o for o in obs if o.name==group+'_LOD'+str(level));bm=bmesh.new();bm.from_mesh(o.data)
  bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=1e-6,plane_co=(0,0,0),plane_no=(1,0,0),clear_outer=True,clear_inner=False)
  bm.to_mesh(o.data);bm.free();bpy.context.view_layer.objects.active=o
  mod=o.modifiers.new('Exact bilateral silhouette','MIRROR');mod.use_axis[0]=True;mod.use_mirror_merge=True;mod.merge_threshold=.00001;bpy.ops.object.modifier_apply(modifier=mod.name)
  mod=o.modifiers.new('Explicit triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
 for left,right in [('Exhaust_01','Exhaust_03'),('Exhaust_02','Exhaust_04'),('Hover_01','Hover_02'),('Hover_03','Hover_04')]:
  a=next(o for o in obs if o.name==left+'_LOD'+str(level));b=next(o for o in obs if o.name==right+'_LOD'+str(level))
  me=a.data.copy();me.transform(Matrix.Diagonal((-1,1,1,1)));bm=bmesh.new();bm.from_mesh(me);bmesh.ops.reverse_faces(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();b.data=me
for obs in lods:
 for o in obs:
  bm=bmesh.new();bm.from_mesh(o.data)
  tiny=[f for f in bm.faces if f.calc_area()<1e-7]
  if tiny:bmesh.ops.delete(bm,geom=tiny,context='FACES')
  bm.to_mesh(o.data);bm.free();o.data.update()
# Give each hover glow and exhaust glow its own editable mesh, retaining the
# housing/socket parent pivot so animating the parent carries the glow with it.
for obs in lods:
 for o in list(obs):
  if not o.name.startswith(('Exhaust_','Hover_')) or '_Emission_' in o.name:continue
  slots={i for i,m in enumerate(o.data.materials) if m and m.name in ['FC_OrangeEmission','FC_CyanEmission']}
  if not slots or not any(p.material_index in slots for p in o.data.polygons):continue
  glow=o.copy();glow.data=o.data.copy();glow.name=o.name.replace('_LOD','_Emission_LOD');o.users_collection[0].objects.link(glow)
  glow.parent=o;glow.matrix_parent_inverse=Matrix.Identity(4);glow.location=(0,0,0)
  for obj,keep in [(o,False),(glow,True)]:
   bm=bmesh.new();bm.from_mesh(obj.data);drop=[f for f in bm.faces if (f.material_index in slots)!=keep]
   bmesh.ops.delete(bm,geom=drop,context='FACES');loose=[v for v in bm.verts if not v.link_faces]
   if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
   bm.to_mesh(obj.data);bm.free();bpy.context.view_layer.objects.active=obj;bpy.ops.object.material_slot_remove_unused()
  obs.append(glow)
root=bpy.data.objects['FlameCouch'];anchors=[o for o in bpy.data.objects if o.type=='EMPTY' and o.name.startswith(('Seat_0','Exhaust_0'))]
for o in anchors:
 if o.name.startswith('Seat_'):o.rotation_euler.x=1.5707963267948966
def export(name,obs):
 bpy.ops.object.select_all(action='DESELECT')
 for o in [root]+anchors+obs:o.hide_set(False);o.select_set(True)
 # Unity's FBX handedness conversion maps Blender +Y to Unity +Z.
 # Bake a half-turn into export geometry/markers, retaining the source -Y front.
 turn=Matrix.Rotation(3.141592653589793,4,'Z');back=turn.inverted()
 snapshots=[(o,o.location.copy(),o.rotation_euler.copy()) for o in anchors+obs]
 try:
  for o,loc,rot in snapshots:
   o.location=turn@loc
   if o.type=='MESH':o.data.transform(turn)
   else:o.rotation_euler=(turn.to_3x3()@rot.to_matrix()@Matrix.Rotation(3.141592653589793,3,'Y')).to_euler()
  bpy.context.view_layer.update()
  bpy.ops.export_scene.fbx(filepath=str(OUT/name),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode='AUTO')
 finally:
  for o,loc,rot in snapshots:
   if o.type=='MESH':o.data.transform(back)
   o.location=loc;o.rotation_euler=rot
  bpy.context.view_layer.update()
for l,obs in enumerate(lods):export('FlameCouch_LOD%d.fbx'%l,obs)
export('FlameCouch_AllLODs.fbx',sum(lods,[]))
for l,obs in enumerate(lods):
 for o in obs:o.hide_set(l!=0);o.hide_render=l!=0
counts=[sum(len(o.data.polygons) for o in obs) for obs in lods]
report=json.loads((OUT/'GeometryReport.json').read_text());report['triangles']=counts;report['ratios']=[round(n/counts[0],4) for n in counts];report['mesh_groups_per_lod']=len(lods[0]);(OUT/'GeometryReport.json').write_text(json.dumps(report,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'FlameCouch.blend'));print('FINAL_COUNTS',counts,flush=True)
if 'render' in sys.argv:
 S=bpy.context.scene;R=OUT/'Review';c=S.camera
 def render(name,loc,level=0):
  for l,obs in enumerate(lods):
   for o in obs:o.hide_render=l!=level;o.hide_set(l!=level)
  c.location=loc;c.rotation_euler=(Vector((0,0,1.4))-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=8.7;S.render.filepath=str(R/(name+'.png'));bpy.ops.render.render(write_still=True)
 render('Pass05_Perspective',(8,-11,6))
 for name,loc in [('Front',(0,-12,3.4)),('Rear',(0,12,3.4)),('Side',(12,0,3.4)),('Top',(0,0,14))]:render(name,loc)
 for l in range(4):render('LOD'+str(l),(8,-11,6),l)
