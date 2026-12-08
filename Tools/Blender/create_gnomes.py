"""Offline ceramic character authoring, exports and four explicit review passes."""
import bpy, bmesh, math, random, json, sys
import numpy as np
from pathlib import Path
from mathutils import Vector, Matrix
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Project/Models/Gnomes'
for p in [OUT,OUT/'Textures',OUT/'Reviews']: p.mkdir(parents=True,exist_ok=True)
PASS=int(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else 1
random.seed(71)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
sc=bpy.context.scene;sc.unit_settings.system='METRIC';sc.render.engine='CYCLES';sc.cycles.samples=24
sc.cycles.use_denoising=True;sc.render.resolution_x=1400;sc.render.resolution_y=1100;sc.render.resolution_percentage=100;sc.render.image_settings.color_mode='RGBA'
sc.world=bpy.data.worlds.new('GnomeStudio');sc.world.color=(.32,.32,.32);sc.view_settings.view_transform='AgX'
colors=[(.50,.008,.014),(.035,.115,.32),(.87,.82,.72),(.85,.49,.33),(.095,.033,.014),(.78,.48,.09),(.018,.007,.006),(.46,.26,.11),(.32,.38,.055)]
# UV atlas tiles: red, blue, ivory, skin, leather, gold, mouth, patch, moss.
S=1536;T=S//3
rng=np.random.default_rng(42);base=np.ones((S,S,4),dtype=np.float32);mask=np.ones_like(base);rough=np.ones_like(base)
for i,c in enumerate(colors):
 y,x=divmod(i,3);yy,xx=np.mgrid[0:T,0:T];noise=rng.random((T,T));field=np.sin(xx*.14+np.sin(yy*.055)*3)*np.cos(yy*.17+np.sin(xx*.033)*4)
 chip=(field>.90)&(noise>.48) if i in (0,1,4) else np.zeros((T,T),bool)
 tile=np.asarray(c)[None,None,:]*(.94+noise[:,:,None]*.12)
 tile[chip]=(.52,.36,.20)
 # fine branching glaze fissures, sparse enough to preserve strong colour read
 crack=(np.abs(np.sin(xx*.035+np.sin(yy*.014)*1.6))<.009)&(np.sin(yy*.02)>.2)
 if i in (0,1,2):tile[crack]*=.46
 base[y*T:(y+1)*T,x*T:(x+1)*T,:3]=tile
 smooth=np.full((T,T),.66 if i<4 else .48);smooth[chip]=.18
 rough[y*T:(y+1)*T,x*T:(x+1)*T,:3]=smooth[:,:,None]
 mask[y*T:(y+1)*T,x*T:(x+1)*T,:3]=.72 if i==5 else 0
 mask[y*T:(y+1)*T,x*T:(x+1)*T,3]=smooth
def image(name,arr):
 im=bpy.data.images.new(name,width=S,height=S,alpha=True);im.alpha_mode='CHANNEL_PACKED';im.pixels.foreach_set(arr.ravel());im.filepath_raw=str(OUT/'Textures'/f'{name}.png');im.file_format='PNG';im.save();return im
albedo=image('Gnome_Shared_BaseColor',base);metal=image('Gnome_Shared_MetallicSmoothness',mask);sm=image('Gnome_Shared_Smoothness',rough)
mat=bpy.data.materials.new('Gnome_PaintedCeramic');mat.use_nodes=True
nodes=mat.node_tree.nodes;bs=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
tx=nodes.new('ShaderNodeTexImage');tx.image=albedo;mat.node_tree.links.new(tx.outputs['Color'],bs.inputs['Base Color'])
bs.inputs['Roughness'].default_value=.25;bs.inputs['Coat Weight'].default_value=.35;bs.inputs['Coat Roughness'].default_value=.16
if PASS>=3:
 mt=nodes.new('ShaderNodeTexImage');mt.image=metal;metal.colorspace_settings.name='Non-Color'
 sep=nodes.new('ShaderNodeSeparateColor');mat.node_tree.links.new(mt.outputs['Color'],sep.inputs['Color']);mat.node_tree.links.new(sep.outputs['Red'],bs.inputs['Metallic'])
 inv=nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;mat.node_tree.links.new(mt.outputs['Alpha'],inv.inputs[1]);mat.node_tree.links.new(inv.outputs[0],bs.inputs['Roughness'])
eye=bpy.data.materials.new('Gnome_EyeGlow');eye.use_nodes=True
e=next(n for n in eye.node_tree.nodes if n.type=='BSDF_PRINCIPLED');e.inputs['Base Color'].default_value=(1,.48,.006,1);e.inputs['Emission Color'].default_value=(1,.36,.002,1);e.inputs['Emission Strength'].default_value=2.5
interior=bpy.data.materials.new('Gnome_UnglazedInterior');interior.diffuse_color=(.58,.38,.22,1);interior.use_nodes=True
ib=next(n for n in interior.node_tree.nodes if n.type=='BSDF_PRINCIPLED');ib.inputs['Base Color'].default_value=(.58,.38,.22,1);ib.inputs['Roughness'].default_value=.92
parts={};current=[];bone='Head'
def finish(o,name,tile=0):
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 o.name=name;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if PASS>=2 and any(k in name.lower() for k in ['beard','moustache','eyebrow','curled red cap']):
  m=o.modifiers.new('Sculpted ceramic curves','SUBSURF');m.levels=1;bpy.ops.object.modifier_apply(modifier=m.name)
 for f in o.data.polygons:f.use_smooth=True
 if not o.data.uv_layers:
  bpy.context.view_layer.objects.active=o;bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.02);bpy.ops.object.mode_set(mode='OBJECT')
 for uv in o.data.uv_layers.active.data:
  uv.uv.x=(tile%3+.03+uv.uv.x*.94)/3;uv.uv.y=(tile//3+.03+uv.uv.y*.94)/3
 o.data.materials.append(mat);o['bone']=bone;current.append(o);return o
def ell(name,loc,scale,tile=0,seg=20,rings=12):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=seg,ring_count=rings,location=loc);o=bpy.context.object;o.scale=scale;return finish(o,name,tile)
def tube(name,pts,radii,tile=2,n=10):
 vs=[];fs=[]
 for j,p in enumerate(pts):
  tangent=Vector(pts[min(j+1,len(pts)-1)])-Vector(pts[max(0,j-1)]);tangent.normalize();u=tangent.cross(Vector((0,1,0))).normalized();v=tangent.cross(u).normalized()
  for k in range(n):vs.append(Vector(p)+radii[j]*(math.cos(k*2*math.pi/n)*u+math.sin(k*2*math.pi/n)*v))
 for j in range(len(pts)-1):
  for k in range(n):a=j*n+k;b=j*n+(k+1)%n;fs.append((a,b,b+n,a+n))
 fs.extend([tuple(reversed(range(n))),tuple((len(pts)-1)*n+k for k in range(n))])
 me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update();o=bpy.data.objects.new(name,me);sc.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True);return finish(o,name,tile)
def box(name,loc,scale,tile,bev=.015):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.scale=scale;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 mod=o.modifiers.new('Soft ceramic edges','BEVEL');mod.width=bev;mod.segments=3;bpy.ops.object.modifier_apply(modifier=mod.name);return finish(o,name,tile)
def make(angry):
 global current,bone
 current=[];prefix='Angry' if angry else 'Normal'
 bone='Body'
 ell('Tunic',(0,0,.43),(.235,.16,.18),1,24,16)
 # flared tunic hem, full belt band
 tube('Flared hem',[(0,0,.23),(0,0,.255),(0,0,.36)],[.22,.235,.205],1,32)
 # flatten round bands to ellipse on Y
 hem=current[-1]
 for v in hem.data.vertices:v.co.y*=.72
 tube('Leather belt',[(0,0,.331),(0,0,.395)],[.24,.24],4,40)
 for v in current[-1].data.vertices:v.co.y*=.75
 for name,loc,sz in [('Buckle top',(0,-.176,.397),(.112,.028,.019)),('Buckle bottom',(0,-.179,.337),(.112,.028,.019)),('Buckle left',(-.048,-.178,.367),(.018,.028,.064)),('Buckle right',(.048,-.178,.367),(.018,.028,.064)),('Buckle tongue',(.021,-.199,.367),(.054,.012,.012))]:box(name,loc,sz,5,.006)
 patch=box('Tunic stitched patch',(.137,-.14,.281),(.073,.014,.067),7,.006)
 for x in [.109,.128,.147,.166]:
  for z in [.247,.315]:tube('Patch stitch',[(x,-.154,z-.006),(x,-.158,z+.006)],[.0025,.0025],2,6)
 for z in [.26,.281,.300]:
  for x in [.10,.175]:tube('Patch side stitch',[(x-.005,-.153,z),(x+.005,-.153,z)],[.0025,.0025],2,6)
 for s in [-1,1]:
  bone='Thigh.L' if s<0 else 'Thigh.R';ell('Trouser',(s*.105,0,.192),(.081,.09,.10),4)
  bone='Shin.L' if s<0 else 'Shin.R';ell('Boot shaft',(s*.108,.0,.12),(.091,.094,.092),4)
  ell('Boot toe',(s*.112,-.052,.061),(.103,.147,.060),4,24,12);ell('Boot sole',(s*.112,-.052,.023),(.105,.148,.022),4)
  bone='UpperArm.L' if s<0 else 'UpperArm.R'
  ell('Sleeve',(s*.225,0,.465),(.077,.092,.098),1)
  bone='Forearm.L' if s<0 else 'Forearm.R';ell('Ceramic cuff',(s*.258,-.015,.398),(.077,.088,.045),1)
  if angry:
   ell('Clenched fist',(s*.27,-.052,.348),(.074,.074,.073),3)
   for k in range(3):ell('Curled knuckle',(s*(.228+k*.023),-.106,.361),(.018,.022,.026),3,12,8)
   ell('Fist thumb',(s*.219,-.089,.333),(.027,.032,.033),3)
  else:
   ell('Relaxed hand',(s*.262,-.028,.333),(.052,.065,.084),3);ell('Relaxed thumb',(s*.224,-.075,.342),(.023,.026,.04),3)
 bone='Head'
 ell('Face',(0,-.008,.638),(.166,.141,.163),3,28,18)
 for s in [-1,1]:
  ell('Ear',(s*.16,-.002,.634),(.044,.04,.059),3);ell('Ear inset',(s*.179,-.031,.637),(.022,.012,.031),7)
  ell('Cheek',(s*.106,-.116,.61),(.054,.032,.039),3)
 # Back hair and layered curved beard locks
 for i in range(9):
  a=i*math.pi/8;ell('Back hair',(math.cos(a)*.137,math.sin(a)*.116,.602),(.047,.038,.062),2)
 if angry:
  ell('Open shouting mouth',(0,-.145,.553),(.083,.023,.068),6,24,14)
  box('Upper teeth',(0,-.171,.578),(.106,.022,.019),2,.008);box('Lower teeth',(0,-.171,.517),(.092,.021,.017),2,.007)
 else:
  ell('Smile shadow',(0,-.151,.573),(.058,.018,.019),6)
  ell('Smiling lower lip',(0,-.159,.565),(.055,.016,.016),3)
 for s in [-1,1]:
  for k in range(3):
   x=s*(.107+k*.020);tube('Side beard lock',[(x*.80,-.10,.624-k*.006),(x*1.10,-.137,.575-k*.026),(x,-.145,.514-k*.012),(x*.72,-.14,.466-k*.006)],[.020,.039,.035,.002],2,10)
  tube('Swept moustache',[(s*.016,-.186,.595),(s*.051,-.188,.594),(s*.094,-.173,.568 if angry else .582),(s*.135,-.144,.602)],[.015,.027,.022,.002],2,12)
 for k in range(5):
  x=(k-2)*.038;top=.514 if angry else .555
  tube('Chin beard',[(x,-.145,top),(x*1.16,-.18,.493),(x*.82,-.177,.44- .015*(2-abs(k-2))),(x*.37,-.141,.419-.014*(2-abs(k-2)))],[.031,.039,.030,.002],2,10)
 for s in [-1,1]:
  o=ell('Yellow eye' if angry else 'Friendly black eye',(s*.067,-.137,.66),(.033 if angry else .019,.021,.026 if angry else .025),5 if angry else 6,20,12)
  if angry:o.data.materials.clear();o.data.materials.append(eye);ell('Angry pupil',(s*.067,-.158,.66),(.009,.005,.018),6,12,8)
  else:ell('Eye catchlight',(s*.062,-.158,.669),(.005,.004,.006),2,10,6)
  z0,z1=(.673,.713) if angry else (.708,.703)
  tube('Furrowed eyebrow' if angry else 'Friendly eyebrow',[(s*.018,-.149,z0),(s*.049,-.155,z0+.012),(s*.092,-.139,z1),(s*.122,-.119,z1+.003)],[.008,.023,.021,.002],2,12)
 ell('Rosy bulb nose',(0,-.18,.625),(.052,.047,.038),3,24,14)
 # crooked pointed cap, continuous radial topology, rolled brim
 tube('Curled red cap',[(0,0,.732),(0,0,.77),(.006,.005,.86),(.022,.012,.956),(.051,.016,1.04),(.044,.014,1.08),(.011,.008,1.085)],[.19,.176,.126,.079,.035,.018,.001],0,32)
 # toroidal brim
 bpy.ops.mesh.primitive_torus_add(major_radius=.178,minor_radius=.017,major_segments=40,minor_segments=8,location=(0,0,.747));finish(bpy.context.object,'Rolled hat brim',0)
 if PASS>=2:
  # Sculpted grooves read as painted ceramic rather than flat beard wedges.
  for s in [-1,1]:
   for k in range(3):tube('Beard highlight ridge',[(s*(.04+k*.022),-.172,.519),(s*(.045+k*.022),-.181,.486),(s*(.035+k*.017),-.167,.458)],[.002,.003,.0005],2,6)
 if PASS>=3:
  # Sparse ceramic chip islands on front cap; restrained moss along soles.
  for x,z,r in [(-.11,.802,.012),(.053,.92,.010),(-.036,.991,.006),(.126,.785,.008)]:
   radius=float(np.interp(z,[.77,.86,.956,1.04],[.176,.126,.079,.035]));cx=float(np.interp(z,[.77,.86,.956,1.04],[0,.006,.022,.051]));cy=float(np.interp(z,[.77,.86,.956,1.04],[0,.005,.012,.016]))
   y=cy-math.sqrt(max(.00001,radius**2-(x-cx)**2))-.001
   ell('Exposed ceramic chip',(x,y,z),(r,.0018,r*.55),7,7,4)
  for s in [-1,1]:
   bone='Shin.L' if s<0 else 'Shin.R'
   for k in range(9):
    dx=(k-4)*.021;z=.035+(k%3)*.004;y=-.052-.147*math.sqrt(max(.01,1-(dx/.103)**2-((z-.061)/.060)**2))-.001
    ell('Sole moss fleck',(s*.112+dx,y,z),(.007,.002,.004),8,7,4)
 parts[prefix]=current[:]
 return current[:]
normal=make(False);angry=make(True)
# share truly identical mesh datablocks between the variants
for a,b in zip(normal,angry):
 pass
lookup={}
for o in normal+angry:
 key=(o.name.split('.')[0],tuple(round(x,5) for v in o.data.vertices for x in v.co),tuple(round(x,5) for x in o.location))
 if key in lookup:o.data=lookup[key]
 else:lookup[key]=o.data
for o in normal:o.hide_render=True;o.hide_set(True)
# 11 bone deform skeleton, rigid ceramic sections with limb articulation.
arm=bpy.data.armatures.new('GnomeSkeleton');rig=bpy.data.objects.new('AngryGnome_Rig',arm);sc.collection.objects.link(rig);bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
bones=[('Root',(0,0,0),(0,0,.12),None),('Body',(0,0,.26),(0,0,.52),'Root'),('Head',(0,0,.52),(0,0,.76),'Body')]
for s,side in [(-1,'L'),(1,'R')]:
 bones.extend([(f'UpperArm.{side}',(s*.18,0,.49),(s*.25,0,.40),'Body'),(f'Forearm.{side}',(s*.25,0,.40),(s*.27,-.04,.31),f'UpperArm.{side}'),(f'Thigh.{side}',(s*.105,0,.26),(s*.105,0,.15),'Root'),(f'Shin.{side}',(s*.105,0,.15),(s*.105,-.05,.04),f'Thigh.{side}')])
for name,h,t,p in bones:
 b=arm.edit_bones.new(name);b.head=h;b.tail=t
 if p:b.parent=arm.edit_bones[p]
bpy.ops.object.mode_set(mode='OBJECT')
for o in angry:
 vg=o.vertex_groups.new(name=o['bone']);vg.add(list(range(len(o.data.vertices))),1,'REPLACE');mod=o.modifiers.new('Ceramic skeleton','ARMATURE');mod.object=rig;o.parent=rig
for pb in rig.pose.bones:pb.rotation_mode='XYZ'
def pose(frame,vals,key=True):
 for pb in rig.pose.bones:
  pb.rotation_euler=tuple(math.radians(x) for x in vals.get(pb.name,(0,0,0)));pb.location=(0,0,0)
  if pb.name=='Root' and abs(vals.get('Root',(0,0,0))[0])>60:pb.location.y=.18
  if key:pb.keyframe_insert('rotation_euler',frame=frame);pb.keyframe_insert('location',frame=frame)
def action(name,frames):
 rig.animation_data_create();a=bpy.data.actions.new(name);rig.animation_data.action=a
 for f,v in frames:pose(f,v)
 track=rig.animation_data.nla_tracks.new();track.name=name;track.strips.new(name,1,a);track.mute=True
 rig.animation_data.action=None;return a
idle=action('Idle',[(1,{}),(16,{'Body':(0,0,2),'Head':(0,0,-2)}),(31,{})])
run=[]
for f,s in [(1,1),(7,0),(13,-1),(19,0),(25,1)]:
 run.append((f,{'Body':(16,0,4*s),'Head':(-10,0,-3*s),'Thigh.L':(48*s,0,-4),'Thigh.R':(-48*s,0,4),'Shin.L':(-max(0,-s)*60,0,0),'Shin.R':(-max(0,s)*60,0,0),'UpperArm.L':(-58*s-20,0,-12),'UpperArm.R':(58*s-20,0,12),'Forearm.L':(-35,0,0),'Forearm.R':(-35,0,0)}))
charge=action('AngryCharge_Run',run)
attack=action('MeleeAttack',[(1,{}),(9,{'Body':(-12,0,-22),'UpperArm.R':(65,0,55),'Forearm.R':(-60,0,0)}),(15,{'Body':(25,0,25),'UpperArm.R':(-105,0,-25),'Forearm.R':(-10,0,0)}),(23,{'Body':(10,0,12),'UpperArm.R':(-55,0,-15)}),(33,{})])
hit=action('HitReaction',[(1,{}),(5,{'Body':(-25,8,-12),'Head':(-20,0,8),'UpperArm.L':(-25,0,-32),'UpperArm.R':(-25,0,32)}),(12,{'Body':(9,0,5)}),(22,{})])
death=action('Death',[(1,{}),(9,{'Body':(-20,0,12),'Head':(-15,0,0)}),(20,{'Root':(-85,0,15),'Body':(10,0,0),'UpperArm.L':(0,0,-45),'UpperArm.R':(0,0,45)}),(32,{'Root':(-90,0,15),'UpperArm.L':(0,0,-60),'UpperArm.R':(0,0,60)}),(45,{'Root':(-90,0,15),'UpperArm.L':(0,0,-60),'UpperArm.R':(0,0,60)})])
sc.render.fps=30;rig.animation_data.action=None
pose(1,{},False)
def select(obs):
 bpy.ops.object.select_all(action='DESELECT')
 for o in obs:o.hide_set(False);o.select_set(True)
 bpy.context.view_layer.objects.active=obs[0]
def export(name,obs,anim=False):
 temps=[]
 if 'Fractured' not in name:
  for o in obs:
   if o.type=='MESH':
    d=o.copy();d.data=o.data.copy();sc.collection.objects.link(d);d.hide_render=False;temps.append(d)
  select(temps);bpy.ops.object.join();joined=bpy.context.object;joined.name=name+'_Mesh';temps=[joined];obs=temps+([rig] if anim else [])
  # Static export origin at ground-centre, skinned export in armature space.
  if not anim:sc.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
 select(obs);bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),use_selection=True,object_types={'MESH','ARMATURE'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,add_leaf_bones=False,bake_anim=anim,bake_anim_use_all_actions=anim,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,path_mode='RELATIVE',use_mesh_modifiers=True)
 for o in temps:bpy.data.objects.remove(o,do_unlink=True)
export('NormalGnome',normal)
export('AngryGnome', [rig]+angry,True)
for o in normal+angry:o.hide_render=True
# Actual plane-cut volumetric shards, not intact detached costume parts.
shards=[]
if PASS>=4:
 select(normal);bpy.ops.object.duplicate(linked=False);bpy.ops.object.join();whole=bpy.context.object;whole.name='FractureSource';whole.data.materials.append(interior)
 seeds=[Vector((random.uniform(-.23,.23),random.uniform(-.14,.14),random.uniform(.03,1.05))) for _ in range(44)]
 for i,p in enumerate(seeds):
  bm=bmesh.new();bm.from_mesh(whole.data);bmesh.ops.transform(bm,matrix=whole.matrix_world,verts=list(bm.verts))
  for q in seeds:
   if p==q:continue
   if not bm.faces:break
   result=bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.00001,plane_co=(p+q)*.5,plane_no=(q-p).normalized(),clear_outer=True,clear_inner=False)
   edges=[e for e in result['geom_cut'] if isinstance(e,bmesh.types.BMEdge) and e.is_boundary]
   if edges:
    cap=bmesh.ops.holes_fill(bm,edges=edges,sides=0)
    for f in cap.get('faces',[]):f.material_index=len(whole.data.materials)-1;f.smooth=False
  if len(bm.faces)>3:
   bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));me=bpy.data.meshes.new(f'CeramicShard_{i:02}');bm.to_mesh(me)
   ob=bpy.data.objects.new(me.name,me);sc.collection.objects.link(ob)
   for m in whole.data.materials:me.materials.append(m)
   center=sum((v.co for v in me.vertices),Vector())/len(me.vertices)
   for v in me.vertices:v.co-=center
   ob.location=center;ob['assembled_position']=list(center);shards.append(ob)
  bm.free()
 bpy.data.objects.remove(whole,do_unlink=True)
 export('NormalGnome_Fractured',shards)
 for o in shards:o.hide_render=True
# Presentation studio excluded from exports.
floor=box('Studio floor',(0,0,-.035),(200,200,.05),2,.01);current.remove(floor)
floor.data.materials.clear();fm=bpy.data.materials.new('Studio warm grey');fm.diffuse_color=(.23,.25,.28,1);floor.data.materials.append(fm)
for f in floor.data.polygons:f.use_smooth=False
def light(name,loc,power,size):
 bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.name=name;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,0,.5))-o.location).to_track_quat('-Z','Y').to_euler()
light('Large soft key',(-2,-3,4),360,3);light('Soft fill',(3,-1,2),230,2.5);light('Ceramic rim',(0,2,3),430,2)
bpy.ops.object.camera_add();cam=bpy.context.object;sc.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=2.35
def camera(pos,target=(0,0,.54),scale=2.35):cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale
def render(name):sc.render.filepath=str(OUT/'Reviews'/name);bpy.ops.render.render(write_still=True)
for o in normal:o.hide_render=False;o.location.x-=.40
rig.location.x=.40
for o in angry:o.hide_render=False
camera((1.8,-4,1.8));render(f'Iteration_{PASS:02}.png')
if PASS>=4:
 for name,pos in [('Front',(0,-5,.70)),('Side',(5,0,.70)),('Back',(0,5,.70)),('ThreeQuarter',(2,-4,1.65))]:
  if name=='Side':
   for o in normal:o.location.x+=.4;o.location.y-=.4
   rig.location=(0,.4,0)
  camera(pos);render(name+'.png')
  if name=='Side':
   for o in normal:o.location.x-=.4;o.location.y+=.4
   rig.location=(.4,0,0)
 for o in normal:o.hide_render=True
 rig.location.x=0;rig.animation_data.action=charge;sc.frame_set(1);camera((1.7,-3,1.05),scale=1.5);render('Angry_Charging.png');rig.animation_data.action=None;pose(1,{},False)
 for o in angry:o.hide_render=True
 for o in shards:
  o.hide_render=False;p=Vector(o['assembled_position']);o.location=p+Vector((p.x*.65,p.y*.9,(p.z-.45)*.25));o.rotation_euler=(random.uniform(-.15,.15),random.uniform(-.15,.15),random.uniform(-.2,.2))
 camera((1.5,-3,1.6),scale=1.7);render('Normal_Fractured.png')
 for o in shards:o.location=o['assembled_position'];o.rotation_euler=(0,0,0);o.hide_render=True
for o in normal:o.location.x+=.4;o.hide_render=False
rig.location.x=0
for o in angry:o.hide_render=True
for o in normal+angry:o.hide_set(False)
camera((1.6,-3,1.4),scale=1.5)
select(normal)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'GardenGnomes.blend'))
report={'iteration':PASS,'height_m':1.086,'normal_triangles':sum(sum(len(f.vertices)-2 for f in o.data.polygons) for o in normal),'angry_triangles':sum(sum(len(f.vertices)-2 for f in o.data.polygons) for o in angry),'bones':len(arm.bones),'animations':[{ 'name':a.name,'frames':list(a.frame_range)} for a in [idle,charge,attack,hit,death]],'fracture_pieces':len(shards),'shared_mesh_datablocks':len(normal)+len(angry)-len(set(o.data.name for o in normal+angry)),'texture_size':S}
(OUT/'Reviews'/f'Validation_{PASS:02}.json').write_text(json.dumps(report,indent=2));print('GNOME_COMPLETE',report)
