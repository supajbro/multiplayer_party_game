"""Offline Flame Couch authoring; Blender 5.x. No game/editor integration."""
import bpy, bmesh, math, json, sys
from pathlib import Path
from mathutils import Vector, Matrix
from mathutils.geometry import tessellate_polygon, interpolate_bezier
from math import pi, sin, cos
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Project/Models/FlameCouch'
OUT.mkdir(parents=True,exist_ok=True)
REVIEW=OUT/'Review'; REVIEW.mkdir(exist_ok=True)
PASS=int(sys.argv[-1]) if sys.argv[-1].isdigit() else 1
bpy.ops.wm.read_factory_settings(use_empty=True)
S=bpy.context.scene; S.unit_settings.system='METRIC'
parts=[]; groups={}; palette=[]
def mat(name,col,metal=0,rough=.35,emit=0):
 m=bpy.data.materials.new('FC_'+name); m.diffuse_color=(*col,1);m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 p.inputs['Base Color'].default_value=(*col,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
 p.inputs['Emission Color'].default_value=(*col,1);p.inputs['Emission Strength'].default_value=emit
 palette.append(dict(name=m.name,color=col,metal=metal,rough=rough,emission=emit))
 return m
red=mat('RedLeather',(.58,.012,.022),0,.30)
rededge=mat('RedPiping',(.83,.026,.027),0,.26)
gold=mat('FlameYellow',(1,.57,.009),.18,.28)
orange=mat('FlameOrange',(1,.13,.003),.08,.30)
alloy=mat('BrushedAlloy',(.30,.35,.43),.78,.28)
chrome=mat('ExhaustChrome',(.57,.64,.74),.85,.22)
dark=mat('Graphite',(.025,.031,.05),.62,.32)
black=mat('NozzleInterior',(.009,.011,.018),.2,.65)
amber=mat('OrangeEmission',(1,.19,.004),.15,.24,4)
cyan=mat('CyanEmission',(.003,.66,1),.18,.23,4)
# A restrained leather grain, preview only; no dependencies in the FBX.
p=next(n for n in red.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
n=red.node_tree.nodes.new('ShaderNodeTexNoise');n.inputs['Scale'].default_value=160;n.inputs['Detail'].default_value=2
b=red.node_tree.nodes.new('ShaderNodeBump');b.inputs['Strength'].default_value=.13;b.inputs['Distance'].default_value=.012
red.node_tree.links.new(n.outputs['Fac'],b.inputs['Height']);red.node_tree.links.new(b.outputs['Normal'],p.inputs['Normal'])
def finish(o,name,m,g='Body'):
 o.name=name; o.data.materials.append(m); parts.append(o); groups[o.name]=g
 for f in o.data.polygons:f.use_smooth=True
 return o
def box(name,loc,dim,m,bev=.08,g='Body',seg=3):
 if PASS>=3:seg=min(seg,5)
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.dimensions=dim
 soft=PASS>=2 and m in [red,rededge,gold] and not name.startswith('Arm side')
 if soft:o.dimensions=(1,1,1)
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if bev:
  mod=o.modifiers.new('Soft manufactured corners','BEVEL');mod.width=(.42 if name.startswith('Arm') else .15) if soft else bev;mod.segments=seg
  bpy.ops.object.modifier_apply(modifier=mod.name)
  if soft:
   o.scale=dim;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
  mod=o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL');mod.keep_sharp=True;bpy.ops.object.modifier_apply(modifier=mod.name)
 return finish(o,name,m,g)
def lathe(name,loc,profile,m,g='Body',steps=48,axis=None):
 vs=[];fs=[]
 for z,r in profile:
  for j in range(steps):
   a=2*pi*j/steps;vs.append((r*cos(a),r*sin(a),z))
 for k in range(len(profile)-1):
  for j in range(steps):
   a=k*steps+j;bb=k*steps+(j+1)%steps;fs.append((a,bb,bb+steps,a+steps))
 me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update();o=bpy.data.objects.new(name,me);S.collection.objects.link(o)
 o.location=loc
 if axis:o.rotation_euler=Vector(axis).to_track_quat('Z','Y').to_euler()
 return finish(o,name,m,g)
def pipe(name,pts,r,m,g='Body',poly=False):
 c=bpy.data.curves.new(name,'CURVE');c.dimensions='3D';c.resolution_u=12;c.bevel_depth=r;c.bevel_resolution=3
 if poly:
  sp=c.splines.new('POLY');sp.points.add(len(pts)-1)
  for p,co in zip(sp.points,pts):p.co=(*co,1)
 else:
  sp=c.splines.new('BEZIER');sp.bezier_points.add(len(pts)-1)
  for p,co in zip(sp.bezier_points,pts):p.co=co;p.handle_left_type='AUTO';p.handle_right_type='AUTO'
 o=bpy.data.objects.new(name,c);S.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.convert(target='MESH');o.select_set(False)
 return finish(o,name,m,g)
def flame(name,origin,scale,plane,m,mirror=1):
 # Authored curved livery outline: three tapering tongues with inward hooks.
 anchors=[(0,0),(-.34,.13),(-.39,.37),(-.27,.62),(-.28,.45),(-.05,.57),(.04,.86),(.12,1),(.19,1.06),(.14,.82),(.29,.70),(.34,.90),(.42,.61),(.39,.39),(.15,.18),(.23,0)]
 pts=[]
 for i,a in enumerate(anchors):
  prev=Vector(anchors[(i-1)%len(anchors)]);a=Vector(a);nxt=Vector(anchors[(i+1)%len(anchors)]);nn=Vector(anchors[(i+2)%len(anchors)])
  pts+=interpolate_bezier(a,a+(nxt-prev)*.13,nxt-(nn-a)*.13,nxt,5)[:-1]
 vs=[]
 for p in pts:
  u=p.x*scale[0]*mirror;v=p.y*scale[1]
  vs.append(Vector((origin[0]+u,origin[1],origin[2]+v)) if plane=='XZ' else Vector((origin[0],origin[1]+u,origin[2]+v)))
 tris=tessellate_polygon([vs]);faces=[tuple(v if isinstance(v,int) else min(range(len(vs)),key=lambda k:(vs[k]-v).length) for v in t) for t in tris]
 me=bpy.data.meshes.new(name);me.from_pydata(vs,[],faces);me.update();o=bpy.data.objects.new(name,me);S.collection.objects.link(o)
 # Solidify guarantees both-facing decals without a special double-sided shader.
 finish(o,name,m)
 for p in o.data.polygons:p.use_smooth=False
 bpy.context.view_layer.objects.active=o
 if PASS<4:
  mod=o.modifiers.new('Livery thickness','SOLIDIFY');mod.thickness=.004;bpy.ops.object.modifier_apply(modifier=mod.name)
 elif not (PASS>=5 and name.startswith('Arm side')):
  bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=1 if PASS>=5 else 3,use_grid_fill=True);bm.to_mesh(o.data);bm.free()
 return o
# Origin is the centre of the hover footprint at ground level; front is -Y.
box('Chassis',(0,0,.53),(6.14,2.12,.43),dark,.15)
box('Front alloy bumper',(0,-1.04,.59),(6.30,.30,.42),alloy,.11)
box('Rear armour',(0,.98,.75),(5.90,.30,.69),alloy,.14)
box('Back upholstered shell',(0,.68,1.53 if PASS>=3 else 1.62),(5.27,.47,1.54 if PASS>=3 else 1.66),red,.23)
pitch=1.22
for i in range(4):
 x=(i-1.5)*pitch
 box('Seat_%02d_Piping'%(i+1),(x,-.20,.94),(1.205,1.43,.34),rededge,.15)
 box('Seat_%02d_Leather'%(i+1),(x,-.20,.975),(1.17,1.38,.35),red,.16,seg=8)
 # Raised yellow piping runs around the backing and remains visible above it.
 if PASS>=4:
  pts=[]
  for cx,cz,start in [(.425,2.33,0),(-.425,2.33,90),(-.425,1.27,180),(.425,1.27,270)]:
   for j in range(7):
    a=math.radians(start+j*15);pts.append((x+cx+.16*cos(a),.168,cz+.16*sin(a)))
  pts.append(pts[0]);pipe('Back_%02d_GoldPiping'%(i+1),pts,.024,gold,poly=True)
 else:box('Back_%02d_GoldWelt'%(i+1),(x,.48,1.80),(1.22,.47,1.42),gold,.20)
 o=box('Back_%02d_RedWelt'%(i+1),(x,.425,1.80),(1.18,.46,1.38),rededge,.19)
 o=box('Back_%02d_Leather'%(i+1),(x,.365,1.78),(1.135,.42,1.30),red,.18,seg=8)
 # Upholstery seat seam follows the rounded front edge, rather than a hard panel gap.
 pipe('Seat_%02d_FrontSeam'%(i+1),[(x-.50,-.876,1.035),(x,-.904,1.035),(x+.50,-.876,1.035)],.009,rededge)
for sign in [-1,1]:
 x=sign*2.72
 box('Armrest',(x,-.08,1.39),(.60,1.96,1.01),rededge,.27,seg=8)
 box('Armrest leather',(x,-.05,1.41),(.57,1.89,.94),red,.25,seg=8)
 box('Arm front piping',(x,-1.007,1.36),(.56,.12,.91),rededge,.25,seg=8)
 box('Arm front panel',(x,-1.076,1.36),(.47,.055,.79),red,.21,seg=8)
 flame('Arm front orange flame',(x,-1.107,.99),(.51,.67),'XZ',orange,sign)
 flame('Arm front yellow flame',(x+sign*.018,-1.113,.99),(.37,.57),'XZ',gold,sign)
 flame('Arm side orange flame',(sign*3.013,-.10,1.02),(1.55,.65),'YZ',orange,-1)
 flame('Arm side yellow flame',(sign*3.019,-.08,1.02),(1.20,.52),'YZ',gold,-1)
 # Side armoured rear pods and two sweeping, stacked metal manifold rails.
 box('Rear side pod',(sign*2.80,.78,1.39),(.61,.70,1.09),alloy,.14)
 for z in [1.24,1.48]:box('Side pod lamp',(sign*3.114,.83,z),(.035,.38,.09),amber,.025,g='Emission_Orange')
 for z in [.64,.91]:
  pipe('Swept chrome manifold',[(sign*2.99,-.91,z),(sign*3.24,-.65,z),(sign*3.30,.18,z),(sign*3.20,.95,z),(sign*2.80,1.13,z)],.11,chrome)
  for y in [-.49,.47]:
   box('Manifold band',(sign*3.30,y,z),(.24,.085,.245),dark,.035)
   box('Manifold orange tracer',(sign*3.415,y+.13,z),(.025,.22,.036),amber,.014,g='Emission_Orange')
 for y in [-.2,.1,.4]:
  o=box('Lower side vent',(sign*3.03,y,.54),(.06,.14,.18),amber,.025,g='Emission_Orange');o.rotation_euler.x=-.32
 for j in range(2):
  xx=sign*((2.00+j*.54) if PASS>=4 else (2.04+j*.46));base=Vector((xx,.82,2.04));axis=Vector((0,.40,.9165));axis.normalize();g='Exhaust_%02d'%((0 if sign<0 else 2)+j+1)
  lathe(g+'_Socket',base,[(0,0), (0,.21),(.14,.235),(.22,.21),(.22,0)],dark,g)
  lathe(g+'_Barrel',base,[(.13,.19),(.20,.21),(.82,.21),(.86,.19),(.86,.145),(.69,.145)],alloy,g,axis=axis)
  lathe(g+'_Rim',base,[(.72,.215),(.75,.255),(.89,.255),(.93,.235),(.93,.168),(.86,.153),(.72,.168)],chrome,g,axis=axis)
  lathe(g+'_Interior',base,[(.72,0),(.72,.151),(.89,.151)],black,g,axis=axis)
  lathe(g+'_HotCore',base,[(.735,0),(.735,.121)],amber,g,axis=axis)
  for angle in [-pi/2-.42,-pi/2+.42,pi/2]:
   local=Vector((.214*cos(angle),.214*sin(angle),.49));rot=axis.to_track_quat('Z','Y')
   o=box(g+'_GlowSlot',base+rot@local,(.055,.035,.31),amber,.018,g=g)
   o.rotation_euler=rot.to_euler()
# Bumper modules: paired lamps on either side and one long orange strip, no logo.
for x in [-2.27,2.27]:
 box('Lamp armoured bezel',(x,-1.215,.61),(1.00,.16,.43),alloy,.10)
 box('Lamp dark inset',(x,-1.31,.61),(.76,.055,.27),dark,.07)
 for dx in [-.18,.18]:box('Front orange lamp',(x+dx,-1.345,.61),(.31,.035,.20),amber,.06,g='Emission_Orange')
box('Centre light recess',(0,-1.209,.61),(2.98,.04,.18),dark,.07)
box('Centre orange strip',(0,-1.238,.61),(2.78,.035,.079),amber,.035,g='Emission_Orange')
box('Rear centre plate',(0,1.18,.91),(2.39,.16,.66),dark,.15)
for z in [.79,1.02]:box('Rear orange strip',(0,1.274,z),(1.79,.035,.085),amber,.035,g='Emission_Orange')
for x in [-2.72,2.72]:
 for y in [-1.225,1.155]:
  lathe('Bumper fastener',(x,y,.60),[(0,0),(0,.045),(.02,.045),(.02,0)],dark,steps=12,axis=(0,-1 if y<0 else 1,0))
# Four independently addressable hover discs, arranged symmetrically.
for i,(x,y) in enumerate([(-2.12,-.59),(2.12,-.59),(-2.12,.65),(2.12,.65)]):
 g='Hover_%02d'%(i+1)
 lathe(g+'_Housing',(x,y,.26),[(-.04,0),(-.04,.48),(.01,.62),(.12,.68),(.22,.64),(.25,.49),(.25,0)],dark,g)
 lathe(g+'_AlloyRim',(x,y,.26),[(.10,.63),(.13,.69),(.19,.69),(.21,.64)],alloy,g)
 lathe(g+'_CyanDisc',(x,y,.26),[(-.13,0),(-.13,.32),(-.10,.48),(-.04,.59),(.01,.61),(.035,.56),(.035,0)],cyan,g)
 lathe(g+'_InnerHub',(x,y,.26),[(-.145,0),(-.145,.21),(-.11,.27),(-.08,.27)],dark,g)
# Iteration changes are applied deliberately after inspecting the preceding render.
if PASS>=2:
 # Lower, fuller seat pads and stronger rollover on the arms soften the blockout.
 for o in parts:
  if o.name.startswith('Back_'):
   o.location.z-=.10
   if 'GoldWelt' in o.name:o.scale=(.99,.98,.99)
  if o.name.startswith('Arm side'):
   o.location.z+=.07
 p=next(n for n in red.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Roughness'].default_value=.40
 palette[0]['rough']=.40
 for m in [gold,orange]:
  p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Metallic'].default_value=0;p.inputs['Roughness'].default_value=.45
  next(p for p in palette if p['name']==m.name)['metal']=0
  next(p for p in palette if p['name']==m.name)['rough']=.45
if PASS>=3:
 # Use warm silver (less blue), reduce glaring lamps, improve graphic readability.
 n=next(n for n in alloy.node_tree.nodes if n.type=='BSDF_PRINCIPLED');n.inputs['Base Color'].default_value=(.37,.38,.43,1)
 palette[4]['color']=(.37,.38,.43)
 for m in [amber,cyan]:
  n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');n.inputs['Emission Strength'].default_value=2.5
  next(p for p in palette if p['name']==m.name)['emission']=2.5
 for o in parts:
  if o.name.startswith('Arm front yellow'):o.location.z+=.025
 # Project the livery onto the upholstery rather than leaving planar graphics floating.
 for o in parts:
  if not o.name.startswith(('Arm front orange','Arm front yellow','Arm side orange','Arm side yellow')):continue
  sign=-1 if o.data.vertices[0].co.x+o.location.x<0 else 1
  front=o.name.startswith('Arm front')
  if not front and PASS>=5:
   bpy.context.view_layer.objects.active=o;mod=o.modifiers.new('Graphic thickness','SOLIDIFY');mod.thickness=.003;bpy.ops.object.modifier_apply(modifier=mod.name)
   continue
  target=next(t for t in parts if t.name.startswith('Arm front panel' if front else 'Armrest leather') and t.location.x*sign>0)
  inv=target.matrix_world.inverted();direction=Vector((0,1,0)) if front else Vector((-sign,0,0))
  for v in o.data.vertices:
   p=o.matrix_world@v.co;start=Vector((p.x,-6,p.z)) if front else Vector((sign*6,p.y,p.z))
   hit,co,normal,idx=target.ray_cast(inv@start,inv.to_3x3()@direction)
   if hit:
    p=target.matrix_world@co;p-=direction*(.014 if 'yellow' in o.name else .008);v.co=o.matrix_world.inverted()@p
  if PASS>=4:
   bpy.context.view_layer.objects.active=o;mod=o.modifiers.new('Fitted livery thickness','SOLIDIFY');mod.thickness=.003;bpy.ops.object.modifier_apply(modifier=mod.name)
 # Extra shoulder clearance using the actual player model's 1.205 m overall width.
 for o in parts:
  o.location.x*=1.07
  for v in o.data.vertices:v.co.x*=1.07
 pitch*=1.07
# Apply transforms, create explicit UVs and triangulate the exported topology.
for o in parts:
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
 bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.15192,island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
 mod=o.modifiers.new('Export triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
# Keep runtime split points while consolidating static meshes by material category.
merged=[]
grouped={g:[o for o in parts if groups[o.name]==g] for g in set(groups.values())}
for group,obs in sorted(grouped.items()):
 bpy.ops.object.select_all(action='DESELECT')
 for o in obs:o.select_set(True)
 bpy.context.view_layer.objects.active=obs[0];bpy.ops.object.join();o=bpy.context.object;o.name=group
 # Local animation pivots: centre of each disc / socket, body and lighting at origin.
 if group.startswith('Hover_'):pivot=Vector([sum(v[i] for v in [ob.location for ob in []]) for i in range(3)]) if False else o.location.copy()
 elif group.startswith('Exhaust_'):pivot=o.location.copy()
 else:pivot=Vector((0,0,0))
 delta=o.location-pivot;o.data.transform(Matrix.Translation(delta));o.location=pivot
 merged.append(o)
lods=[];counts=[]
root=bpy.data.objects.new('FlameCouch',None);S.collection.objects.link(root)
root['front_axis']='Blender -Y / Unity +Z';root['units']='metres';root['seat_pitch_m']=pitch
for level,ratio in enumerate([1,.65,.30,.10]):
 c=bpy.data.collections.new('FlameCouch_LOD'+str(level));S.collection.children.link(c);obs=[]
 for src in merged:
  o=src.copy();o.data=src.data.copy();o.name=src.name+'_LOD'+str(level);c.objects.link(o);o.parent=root
  if level:
   bpy.context.view_layer.objects.active=o;mod=o.modifiers.new('Silhouette-aware reduction','DECIMATE');mod.ratio=ratio;mod.use_collapse_triangulate=True
   mod.use_symmetry=level<2;mod.symmetry_axis='X';bpy.ops.object.modifier_apply(modifier=mod.name)
  # Remove redundant material slots left by joining.
  bpy.context.view_layer.objects.active=o;bpy.ops.object.material_slot_remove_unused()
  obs.append(o)
 lods.append(obs);counts.append(sum(len(o.data.polygons) for o in obs))
for o in merged:bpy.data.objects.remove(o,do_unlink=True)
anchors=[]
for i in range(4):
 o=bpy.data.objects.new('Seat_%02d'%(i+1),None);S.collection.objects.link(o);o.parent=root;o.location=((i-1.5)*pitch,-.25,1.15);o.rotation_euler.x=pi/2;o.empty_display_size=.17;anchors.append(o)
for i in range(4):
 sign=-1 if i<2 else 1;j=i%2;base=Vector((sign*((2.0+j*.54) if PASS>=4 else (2.04+j*.46)),.82,2.04));axis=Vector((0,.40,.9165));axis.normalize()
 o=bpy.data.objects.new('Exhaust_%02d'%(i+1),None);S.collection.objects.link(o);o.parent=root;o.location=base+axis*.94
 if PASS>=3:o.location.x*=1.07
 o.rotation_euler=axis.to_track_quat('Z','Y').to_euler();o.empty_display_size=.13;anchors.append(o)
def visible(level):
 for l,obs in enumerate(lods):
  for o in obs:o.hide_render=l!=level;o.hide_set(l!=level)
visible(0)
S.render.engine='CYCLES';S.cycles.samples=24;S.cycles.use_denoising=True
S.render.resolution_x=1400;S.render.resolution_y=1000;S.render.resolution_percentage=100
S.world=bpy.data.worlds.new('Studio World');S.world.color=(.22,.22,.22)
S.view_settings.view_transform='AgX'
stage=bpy.data.collections.new('STAGING_NOT_EXPORTED');S.collection.children.link(stage)
def stage_move(o):
 for c in list(o.users_collection):c.objects.unlink(o)
 stage.objects.link(o)
floor=mat('Stage',(.115,.15,.24),0,.57)
bpy.ops.mesh.primitive_plane_add(size=200);o=bpy.context.object;o.name='Studio floor';o.data.materials.append(floor);stage_move(o)
def area(name,loc,power,col,size):
 bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.name=name;o.data.energy=power;o.data.color=col;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler();stage_move(o)
area('Warm key',(-4,-5,7),850 if PASS>=2 else 1800,(1,.83,.68),6)
area('Cool fill',(5,-2,5),650 if PASS>=2 else 1400,(.65,.79,1),5)
area('Rim light',(1,4,6),1200 if PASS>=2 else 2200,(1,.52,.22),4)
if PASS>=2:S.view_settings.exposure=-.65
for x in [-2.12,2.12]:
 bpy.ops.object.light_add(type='AREA',location=(x,0,.20));o=bpy.context.object;o.data.energy=28;o.data.color=(.02,.75,1);o.data.size=1.5;stage_move(o)
bpy.ops.object.camera_add();cam=bpy.context.object;stage_move(cam);S.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=8.7
# Use physically rendered emission; no compositor dependency for exported materials.
def render(name,loc,target=(0,0,1.4),scale=8.7):
 cam.location=loc;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale
 S.render.filepath=str(REVIEW/(name+'.png'));bpy.ops.render.render(write_still=True)
render('Pass%02d_Perspective'%PASS,(8,-11,6))
if PASS>=3:
 for name,loc in [('Front',(0,-12,3.4)),('Rear',(0,12,3.4)),('Side',(12,0,3.4)),('Top',(0,0,14))]:render(name,loc)
 for l in range(4):visible(l);render('LOD%d'%l,(8,-11,6))
 visible(0)
 # Export only the asset and named transforms, without lights/cameras/fit robots.
 def export(path,obs):
  bpy.ops.object.select_all(action='DESELECT')
  for o in [root]+anchors+obs:o.hide_set(False);o.select_set(True)
  bpy.ops.export_scene.fbx(filepath=str(OUT/path),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='Z',axis_up='Y',use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode='AUTO')
 for l in range(4):export('FlameCouch_LOD%d.fbx'%l,lods[l])
 export('FlameCouch_AllLODs.fbx',sum(lods,[]))
 visible(0)
 (OUT/'Materials.json').write_text(json.dumps(palette[:-1],indent=2))
 (OUT/'GeometryReport.json').write_text(json.dumps({'triangles':counts,'ratios':[round(n/counts[0],4) for n in counts],'seat_pitch_m':pitch,'seat_surface_m':1.15,'material_count':10,'mesh_groups_per_lod':len(lods[0]),'axis':'Blender -Y front, Z up. FBX Unity +Z front, Y up.'},indent=2))
 bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'FlameCouch.blend'))
print('FLAME_COUNTS',counts,flush=True)
