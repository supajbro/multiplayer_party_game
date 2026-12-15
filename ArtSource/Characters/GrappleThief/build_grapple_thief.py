import bpy, math, sys, json
from pathlib import Path
from mathutils import Vector, Matrix
R=Path.cwd(); OUT=R/'ArtSource/Characters/GrappleThief'; ART=R/'Artifacts/GrappleThief'; MODEL=R/'Assets/_Project/Models/Thieves/GrappleThief'
PASS=int(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else 1
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene; scene.unit_settings.system='METRIC'
# Reuse the existing floating robot rest skeleton, without its animations or eyes.
with bpy.data.libraries.load(str(R/'Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.blend'),link=False) as (a,b): b.objects=['CouchGuy_Rig']
rig=b.objects[0];scene.collection.objects.link(rig);rig.name='GrappleThief_Rig';rig.animation_data_clear();rig.matrix_world=Matrix.Identity(4)
for p in rig.pose.bones:p.matrix_basis.identity()
bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
for n in ['Eye_L','Eye_R']:rig.data.edit_bones.remove(rig.data.edit_bones[n])
for n,h,t,parent in [('Backpack',(0,.48,.95),(0,.48,1.25),'Torso'),('Hover',(0,0,.24),(0,0,.4),'Root')]:
 b=rig.data.edit_bones.new(n);b.head=h;b.tail=t;b.parent=rig.data.edit_bones[parent]
bpy.ops.object.mode_set(mode='OBJECT');rig.select_set(False)
parts=[]
def mat(n,c,metal=0,rough=.35,emit=0):
 m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);m.use_nodes=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*c,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
 if emit:p.inputs['Emission Color'].default_value=(*c,1);p.inputs['Emission Strength'].default_value=emit
 return m
white=mat('GT_Porcelain',(.88,.85,.83),.06);yellow=mat('GT_SafetyYellow',(1,.52,.008),.1,.3);dark=mat('GT_Charcoal',(.047,.052,.073),.18,.4);black=mat('GT_BlankScreen',(.003,.009,.013),.15,.2);steel=mat('GT_Gunmetal',(.12,.15,.20),.5,.32);cyan=mat('GT_HoverCyan',(.005,.85,1),.12,.23,5)
def finish(o,n,m,bone):
 o.name=n;o.data.materials.clear();o.data.materials.append(m)
 for p in o.data.polygons:p.use_smooth=True
 o['rig_bone']=bone;parts.append(o);return o
def apply(o):
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
def box(n,p,d,m,bone='Torso',r=.08):
 bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.dimensions=d;apply(o);be=o.modifiers.new('Soft manufactured edges','BEVEL');be.width=r;be.segments=4
 no=o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL');return finish(o,n,m,bone)
def ell(n,p,s,m,bone='Torso'):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=16,radius=1,location=p);o=bpy.context.object;o.scale=s;apply(o);return finish(o,n,m,bone)
def cyl(n,p,r,depth,m,bone='Torso',axis='Z'):
 bpy.ops.mesh.primitive_cylinder_add(vertices=40,radius=r,depth=depth,location=p);o=bpy.context.object
 if axis=='X':o.rotation_euler[1]=math.pi/2
 if axis=='Y':o.rotation_euler[0]=math.pi/2
 be=o.modifiers.new('Rounded rims','BEVEL');be.width=.025;be.segments=3;o.modifiers.new('Weighted normals','WEIGHTED_NORMAL');return finish(o,n,m,bone)
def tor(n,p,major,minor,m,bone='Hover',axis='Z'):
 bpy.ops.mesh.primitive_torus_add(major_segments=48,minor_segments=10,major_radius=major,minor_radius=minor,location=p);o=bpy.context.object
 if axis=='X':o.rotation_euler[1]=math.pi/2
 return finish(o,n,m,bone)
def panel(n,p,w,h,dep,rad,m,bone='Head'):
 verts=[];N=8
 for y in [-dep/2,dep/2]:
  for cx,cz,start in [(w/2-rad,h/2-rad,0),(-w/2+rad,h/2-rad,90),(-w/2+rad,-h/2+rad,180),(w/2-rad,-h/2+rad,270)]:
   for j in range(N):
    a=math.radians(start+j*90/(N-1));verts.append((cx+rad*math.cos(a),y,cz+rad*math.sin(a)))
 L=4*N;faces=[tuple(range(L-1,-1,-1)),tuple(range(L,2*L))]+[(i,(i+1)%L,(i+1)%L+L,i+L) for i in range(L)]
 me=bpy.data.meshes.new(n);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(n,me);scene.collection.objects.link(o);o.location=p
 be=o.modifiers.new('Edge polish','BEVEL');be.width=.018;be.segments=2;o.modifiers.new('Panel normals','WEIGHTED_NORMAL');return finish(o,n,m,bone)
# Primary shell and intentionally blank display.
box('Body',(0,.03,.94),(1.06,.79,.99),white,r=.25)
box('Head',(0,0,1.84),(1.38,1.04,1.13),white,'Head',.30)
panel('ScreenBezel',(0,-.485,1.85),1.19,.81,.19,.24,dark)
panel('FaceDisplay',(0,-.589,1.85),1.09,.69,.035,.20,black)
if PASS>=2:
 bpy.data.objects['ScreenBezel'].location.y+=.045
 bpy.data.objects['FaceDisplay'].location.y+=.045
 yellow.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(1,.38,.002,1)
# Ear pods.
for s in [-1,1]:
 cyl('EarYellow_'+str(s),(s*.688,.01,1.87),.265,.09,yellow,'Head','X');cyl('EarPod_'+str(s),(s*.75,.01,1.87),.23,.13,dark,'Head','X');cyl('EarInset_'+str(s),(s*.819,.01,1.87),.171,.017,steel,'Head','X')
# Cap dome, open lower edge, following the oversized head.
verts=[];faces=[];seg=48;rows=12
for j in range(rows+1):
 a=(.001+(math.pi/2-.001)*j/rows)
 for i in range(seg):
  t=math.tau*i/seg;v=math.sin(a)**(.60 if PASS>=2 else 1); verts.append(((.74 if PASS>=2 else .70)*v*math.cos(t),.015+(.60 if PASS>=2 else .55)*v*math.sin(t),2.13+.43*math.cos(a)))
for j in range(rows):
 for i in range(seg):a=j*seg+i;b=j*seg+(i+1)%seg;faces.append((a,b,b+seg,a+seg))
if PASS>=3:
 verts=[(math.copysign(abs(x/.74)**.80,x)*.74, .015+math.copysign(abs((y-.015)/.60)**.80,y-.015)*.60,z) for x,y,z in verts]
me=bpy.data.meshes.new('CapDome');me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new('CapCrown',me);scene.collection.objects.link(o);finish(o,'CapCrown',yellow,'Head');sol=o.modifiers.new('Cap thickness','SOLIDIFY');sol.thickness=.035
# Brim uses an elliptical visor with curved down front.
ell('CapBrim',(0,-.53,2.145),(.72,.43,.065),yellow,'Head')
if PASS>=2:
 # Lift crown and pitch visor so the face has more breathing room.
 bpy.data.objects['CapBrim'].location.z+=.075;bpy.data.objects['CapBrim'].rotation_euler[0]=-.10
# White couch badge on cap front: readable geometry, no text texture.
panel('CapBadge',(0,-.493,2.36),.34,.16,.028,.05,white)
box('BadgeSeat',(0,-.519,2.35),(.25,.025,.035),dark,'Head',.01)
for x in [-.135,.135]:box('BadgeArm',(x,-.527,2.375),(.04,.035,.065),white,'Head',.015)
if PASS>=3:
 for o in parts:
  if o.name.startswith(('CapBadge','BadgeSeat','BadgeArm')):o.location.y-=.12
# Yellow vest panels, charcoal crossed harness and buckle.
for s in [-1,1]:
 o=box('VestPanel_'+str(s),(s*.338,-.365,.99),(.29,.115,.73),yellow,r=.075);o.rotation_euler[1]=s*-.10
 o=box('HarnessShoulder_'+str(s),(s*.32,-.455,1.22),(.15,.075,.46),dark,r=.04);o.rotation_euler[1]=s*-.42
 o=box('HarnessDiagonal_'+str(s),(s*.245,-.47,.89),(.17,.075,.61),dark,r=.04);o.rotation_euler[1]=s*.85
 o=panel('YellowBuckle_'+str(s),(s*.32,-.514,1.26),.20,.15,.035,.026,yellow,'Torso');o.rotation_euler[1]=s*-.40
 panel('BuckleInset_'+str(s),(s*.32,-.54,1.26),.13,.083,.012,.01,dark,'Torso')
box('ChestBridge',(0,-.51,1.08),(.62,.08,.14),dark,r=.035)
box('ChestClasp',(0,-.57,1.06),(.26,.085,.19),yellow,r=.035)
box('ClaspInset',(0,-.617,1.075),(.15,.012,.018),yellow,r=.006)
if PASS>=3:
 for o in parts:
  if o.name.startswith('HarnessDiagonal'):o.location.z+=.12;o.scale.z=.75
if PASS>=4:
 for o in parts:
  if o.name.startswith('VestPanel'):o.scale.z=.88;o.scale.x=1.12;o.location.z-=.025
# Mechanical arms in original rest rig; compact closed gloves.
for side,s in [('L',-1),('R',1)]:
 a=Vector((s*.58,-.015,1.19));b=Vector((s*.86,-.16,1));c=Vector((s*.98,-.42,.88))
 ell('Shoulder_'+side,a,(.205,.20,.21),dark,'UpperArm_'+side)
 def limb(n,a,b,r,m,bone):
  o=ell(n,(a+b)/2,(r,r,(b-a).length/2+r*.45),m,bone);o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o
 limb('UpperArm_'+side,a,b,.184,white,'UpperArm_'+side)
 ell('Elbow_'+side,b,(.14,.14,.14),dark,'LowerArm_'+side)
 limb('Forearm_'+side,b,c,.166,white,'LowerArm_'+side)
 ell('Hand_'+side,c+Vector((0,-.105,-.045)),(.175,.205,.17),dark,'Hand_'+side)
 if PASS>=4:
  for k in [-1,0,1]:ell('Knuckle_'+side,c+Vector((k*.078,-.25,-.015)),(.047,.065,.058),dark if PASS>=5 else white,'Hand_'+side)
if PASS>=4:
 for side,s in [('L',-1),('R',1)]:
  ell('Thumb_'+side,(s*.84,-.54,.84),(.075,.11,.10),dark,'Hand_'+side)
# Spool transverse cylinder, yellow end flanges and wound charcoal cable.
box('BackpackMount',(0,.51,.99),(.76,.23,.66),dark,'Backpack',.12)
yback=.71 if PASS<3 else .79
cyl('CableCore',(0,yback,1.02),.35,.93,dark,'Backpack','X')
for i in range(11):tor('CableWinding_%02d'%i,(-.40+i*.08,yback,1.02),.346,.035,dark,'Backpack','X')
for s in [-1,1]:
 cyl('SpoolFlange_'+str(s),(s*.51,yback,1.02),.425,.12,yellow,'Backpack','X');cyl('SpoolHub_'+str(s),(s*.58,yback,1.02),.275,.065,steel,'Backpack','X');cyl('SpoolAxle_'+str(s),(s*.62,yback,1.02),.115,.035,dark,'Backpack','X')
 if PASS>=3:box('SpoolRail_'+str(s),(s*.49,yback,1.02),(.08,.12,.72),yellow,'Backpack',.035)
# Floating base: no legs or expression geometry.
ell('HoverHousing',(0,.02,.47),(.45,.34,.20),dark,'Hover')
tor('HoverRing',(0,.02,.30),.27,.043,cyan)
cyl('HoverEmitter',(0,.02,.337),.23,.035,cyan,'Hover')
# Pass five refines cap silhouette, warmth, and avoids a filled glowing disc.
if PASS>=5:
 bpy.data.objects['HoverEmitter'].hide_render=True;parts.remove(bpy.data.objects['HoverEmitter']);bpy.data.objects.remove(bpy.data.objects['HoverEmitter'],do_unlink=True)
 yellow.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(1,.46,.002,1)
 bpy.data.objects['CapBrim'].scale.x=.94
if PASS>=6:
 o=bpy.data.objects['HoverRing'];o.location.z=.21;o.location.y=-.035;o.rotation_euler.x=.30;o.scale=(1.08,1.08,.85)
 cyan.node_tree.nodes.get('Principled BSDF').inputs['Emission Strength'].default_value=2
 yellow.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.42
# Bake clean meshes, planar screen UVs, rigid vertex groups and separated animation parts.
for o in parts:
 bpy.context.view_layer.objects.active=o;bpy.ops.object.select_all(action='DESELECT');o.select_set(True)
 for mod in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=mod.name)
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 if not o.data.uv_layers:o.data.uv_layers.new(name='UVMap')
 if o.name=='FaceDisplay':
  for loop in o.data.loops:
   v=o.data.vertices[loop.vertex_index].co;o.data.uv_layers.active.data[loop.index].uv=(v.x/1.09+.5,(v.z-1.85)/.69+.5)
 else:
  bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.02);bpy.ops.object.mode_set(mode='OBJECT')
 vg=o.vertex_groups.new(name=o['rig_bone']);vg.add(list(range(len(o.data.vertices))),1,'REPLACE');o.parent=rig;mod=o.modifiers.new('Rigid mechanical skin','ARMATURE');mod.object=rig
# Append the actual gun LODs; keep them a separate reusable attachment, hidden in clean turnaround.
with bpy.data.libraries.load(str(R/'ArtSource/Weapons/CG_GrappleGun.blend'),link=False) as (a,b):b.objects=[n for n in a.objects if n.endswith('LOD0') and n.split('_')[0] in ['Body','Claw','Spool','Trigger']]
guncol=bpy.data.collections.new('Existing Grapple Gun • unchanged source');scene.collection.children.link(guncol)
for o in b.objects:
 world=o.matrix_world.copy();guncol.objects.link(o);o.parent=None;o.matrix_world=Matrix.Translation((.98,-.60,1.05))@world;o.name='ExistingGun_'+o.name;o.hide_render=True;o.hide_set(True);wm=o.matrix_world.copy();o.parent=rig;o.parent_type='BONE';o.parent_bone='Hand_R';bpy.context.view_layer.update();o.matrix_world=wm
# Studio, excluded from export.
studio=bpy.data.collections.new('Studio • render only');scene.collection.children.link(studio)
def studio_move(o):
 for c in list(o.users_collection):c.objects.unlink(o)
 studio.objects.link(o)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,.04));floor=bpy.context.object;floor.name='StudioFloor';floor.data.materials.append(mat('StudioNavy',(.025,.034,.058),0,.65));studio_move(floor)
world=bpy.data.worlds.new('StudioWorld');scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.13,.17,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.45
for n,loc,power,size,color in [('Key',(-3,-4,7),750,4,(1,.88,.72)),('Fill',(4,-2,4),550,3,(.66,.8,1)),('Rim',(1,4,6),1000,3,(.4,.7,1))]:
 bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.name=n;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.data.color=color;o.rotation_euler=(Vector((0,0,1.3))-o.location).to_track_quat('-Z','Y').to_euler();studio_move(o)
bpy.ops.object.camera_add(location=(3.9,-6,3.1));cam=bpy.context.object;studio_move(cam);scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=3.35
scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True;scene.render.resolution_x=900;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX';
if PASS>=3:scene.view_settings.look='AgX - Medium High Contrast'
scene.render.image_settings.file_format='PNG'
def render(name,loc):
 cam.location=loc;cam.rotation_euler=(Vector((0,.13,1.35))-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(ART/name);bpy.ops.render.render(write_still=True)
render('Pass%02d_ThreeQuarter.png'%PASS,(3.9,-6,3.1))
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/('GrappleThief_Pass%02d.blend'%PASS)))
if PASS>=5:
 for name,loc in [('Front',(0,-7,2.6)),('Side',(7,.1,2.5)),('Rear',(0,7,2.6)),('ThreeQuarter',(3.9,-6,3.1))]:render(name+'.png',loc)
 # LOD meshes are grouped by anatomical part and retain bone weights.
 reports=[];lodobjs=[]
 for lod,ratio in [(0,.48),(1,.23),(2,.09)]:
  col=bpy.data.collections.new('GrappleThief_LOD'+str(lod));scene.collection.children.link(col);objs=[]
  for src in parts:
   o=src.copy();o.data=src.data.copy();col.objects.link(o);o.name=src.name+'_LOD'+str(lod);objs.append(o)
   if ratio<1:
    bpy.context.view_layer.objects.active=o;d=o.modifiers.new('LOD reduction','DECIMATE');d.ratio=ratio;bpy.ops.object.modifier_apply(modifier=d.name)
  # Consolidate same-bone components into separately animated meshes. Face stays separate.
  grouped={}
  for o in objs:grouped.setdefault('FaceDisplay' if o.name.startswith('FaceDisplay_') else o['rig_bone'],[]).append(o)
  merged=[]
  for bone,group in grouped.items():
   bpy.ops.object.select_all(action='DESELECT')
   for o in group:o.select_set(True)
   bpy.context.view_layer.objects.active=group[0];bpy.ops.object.join();o=group[0];o.name=bone+'_LOD'+str(lod);merged.append(o)
  tris=0
  for o in merged:o.data.calc_loop_triangles();tris+=len(o.data.loop_triangles)
  reports.append({'lod':lod,'triangles':tris,'meshes':len(merged)})
  bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
  for o in merged:o.select_set(True)
  bpy.ops.export_scene.fbx(filepath=str(MODEL/('GrappleThief_LOD%d.fbx'%lod)),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=True,mesh_smooth_type='FACE',apply_unit_scale=True)
  col.hide_render=True;col.hide_viewport=True;lodobjs+=merged
 (ART/'mesh_report.json').write_text(json.dumps(reports,indent=2))
 # Keep authoring components visible and LOD collections disabled in the final source.
 bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'GrappleThief.blend'))
 print('FINAL_REPORT',reports)






