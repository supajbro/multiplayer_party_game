import bpy, math, json, sys
from pathlib import Path
from mathutils import Vector, Matrix

ROOT=Path(__file__).resolve().parents[3]
OUT=ROOT/'ArtSource/Vehicles/RocketThiefTank'
MODEL=ROOT/'Assets/_Project/Models/Vehicles/RocketThiefTank'
MODEL.mkdir(parents=True,exist_ok=True)
PASS=int(sys.argv[-1]) if sys.argv[-1].isdigit() else 1
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1

# Append the actual source meshes, then evaluate the authored bevels.
with bpy.data.libraries.load(str(ROOT/'ArtSource/Weapons/RocketLauncher.blend'),link=False) as (src,dst):
 dst.objects=[n for n in src.objects if n!='Cube' and not n.startswith(('Grip','Trigger'))]
source=[]
for o in dst.objects:
 if o and o.type=='MESH':
  scene.collection.objects.link(o);source.append(o)
mats={m.name:m for m in bpy.data.materials}
def mat(name,col,emission=0):
 m=bpy.data.materials.new(name);m.diffuse_color=(*col,1);m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 p.inputs['Base Color'].default_value=(*col,1);p.inputs['Roughness'].default_value=.34
 if emission:
  p.inputs['Emission Color'].default_value=(*col,1);p.inputs['Emission Strength'].default_value=emission
 return m
blue=mats['RL_Blue'];red=mats['RL_Red'];yellow=mats['RL_Yellow'];dark=mats['RL_DarkNavy'];black=mats['RL_BoreDark']
if PASS>=2:
 blue=blue.copy();blue.name='RTT_Cobalt';blue.diffuse_color=(.008,.09,.62,1)
 red=red.copy();red.name='RTT_Red';red.diffuse_color=(.75,.018,.025,1)
 for o in source:
  for slot in o.material_slots:
   if slot.material==mats['RL_Blue']:slot.material=blue
   elif slot.material==mats['RL_Red']:slot.material=red
white=mat('RTT_RacingWhite',(.91,.95,1));cyan=mat('RTT_HoverCyan',(.001,.55,.75),2 if PASS>=3 else 4)
lamp=mat('RTT_Headlight', (1,.77,.28),3)
for m in [blue,red,yellow,dark,black]:
 m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Roughness'].default_value=.32
 p.inputs['Base Color'].default_value=m.diffuse_color
parts={'Chassis':[],'Turret':[],'Launcher':[],'HoverRing':[]}
def finish(o,n,m,group):
 o.name=n
 if m:o.data.materials.append(m)
 parts[group].append(o)
 return o
def cube(n,loc,size,m,bev=.04,group='Chassis'):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.dimensions=size
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if bev:
  b=o.modifiers.new('Soft machined edges','BEVEL');b.width=bev;b.segments=2
  o.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL')
  if PASS>=3:
   for p in o.data.polygons:p.use_smooth=True
 return finish(o,n,m,group)
def cyl(n,loc,r,depth,m,group='Chassis',axis='Z',verts=32):
 bpy.ops.mesh.primitive_cylinder_add(vertices=verts,radius=r,depth=depth,location=loc)
 o=bpy.context.object
 if axis=='X':o.rotation_euler[1]=math.pi/2
 if axis=='Y':o.rotation_euler[0]=math.pi/2
 b=o.modifiers.new('Rim bevel','BEVEL');b.width=.018;b.segments=2
 o.modifiers.new('Weighted normals','WEIGHTED_NORMAL')
 return finish(o,n,m,group)
def tube(n,points,r,m,group='Chassis'):
 c=bpy.data.curves.new(n,'CURVE');c.dimensions='3D';c.resolution_u=1;c.bevel_depth=r;c.bevel_resolution=2
 s=c.splines.new('POLY');s.points.add(len(points)-1)
 for p,co in zip(s.points,points):p.co=(*co,1)
 o=bpy.data.objects.new(n,c);scene.collection.objects.link(o);return finish(o,n,m,group)
def mesh(n,v,f,m,group='Chassis'):
 me=bpy.data.meshes.new(n);me.from_pydata(v,[],f);me.update();o=bpy.data.objects.new(n,me);scene.collection.objects.link(o)
 return finish(o,n,m,group)

cube('Rounded cobalt hull',(0,0,.99),(2.46,1.91,.87),blue,.29)
cube('Lower graphite float pod',(0,.03,.65),(2.25,1.75,.52),dark,.23)
cube('Continuous perimeter bumper',(0,-.015,.84),(2.58,1.98,.29),dark,.12)
# Broad sloping hood, two white stripes following the actual hood cross section.
cube('Raised central bonnet',(0,-.22,1.25),(1.35,1.37,.59),blue,.22)
profile=[(-.906,1.12),(-.902,1.29),(-.865,1.40),(-.78,1.49),(-.65,1.548),(.27,1.548),(.41,1.50)]
if PASS>=2:
 profile=[(-.911,1.15),(-.911,1.325)]+[(-.685-.225*math.cos(t*math.pi/12),1.325+.225*math.sin(t*math.pi/12)) for t in range(1,7)]+[(.24,1.55)]
for x in [-.23,.23]:
 mesh('White bonnet racing stripe',[(x+d,y,z+.005) for y,z in profile for d in [-.105,.105]],[(2*i,2*i+1,2*i+3,2*i+2) for i in range(len(profile)-1)],white)
for s in [-1,1]:
 cube('Red shoulder armour',(s*.99,-.23,1.26),(.62,1.36,.35),red,.12)
 panel=cube('Red side rocket armour',(s*1.239,.12,1.04),(.15,1.24,.67),red,.10)
 for y in [-.38,.64]:
  for z in [.82,1.27]:cyl('Recessed panel bolt',(s*1.32,y,z),.033,.018,dark,axis='X',verts=12)
 # Rounded grab rail, resting on two sockets.
 for y in [-.28,.56]:cyl('Handle socket',(s*.96,y,1.44),.105,.065,red)
 pts=[(s*.96,-.28,1.45),(s*.96,-.28,1.61),(s*.96,-.25,1.68),(s*.96,-.18,1.71),(s*.96,.46,1.71),(s*.96,.53,1.68),(s*.96,.56,1.61),(s*.96,.56,1.45)]
 tube('Yellow side grab handle',pts,.069,yellow)
 cube('Front headlight bumper',(s*.93,-1.004,.96),(.55,.29,.45),dark,.075)
 cube('Lamp recessed black bezel',(s*.93,-1.157,.97),(.39,.035,.28),black,.032)
 cube('Warm headlight glass',(s*.93,-1.18,.97),(.31,.03,.205),lamp,.025)
cube('Hazard bumper centre',(0,-1.06,.96),(1.18,.28,.40),dark,.045)
# Diagonal yellow inlays clipped to the front plate, no texture dependency.
for x in [-.45,-.15,.15,.45]:
 lo=max(-.55,x-.14);hi=min(.55,x+.02);lo2=max(-.55,x+.02);hi2=min(.55,x+.18)
 mesh('Yellow bumper hazard',[(lo,-1.204,.81),(hi,-1.204,.81),(hi2,-1.204,1.11),(lo2,-1.204,1.11)],[(0,1,2,3)],yellow)
cube('Rear blue grille surround',(0,.965,1.12),(1.23,.20,.56),blue,.09)
cube('Rear ventilation recess',(0,1.07,1.12),(.94,.02,.35),black,.025)
for z in [.995,1.115,1.235]:cube('Rear blue grille slat',(0,1.089,z),(.95,.036,.045),blue,.012)
# Flat annular hover emitter and its protective housing.
def ring(n,r1,r2,z,thick,m,group):
 N=64 if PASS>1 else 40;v=[]
 for zz,r in [(z-thick/2,r1),(z-thick/2,r2),(z+thick/2,r1),(z+thick/2,r2)]:
  v.extend([(r*math.cos(i*2*math.pi/N),r*.79*math.sin(i*2*math.pi/N),zz) for i in range(N)])
 f=[]
 for i in range(N):
  j=(i+1)%N
  f.extend([(i,j,N+j,N+i),(2*N+i,3*N+i,3*N+j,2*N+j),(i,2*N+i,2*N+j,j),(N+i,N+j,3*N+j,3*N+i)])
 return mesh(n,v,f,m,group)
ring('Hover ring dark collar',.65,1.04 if PASS>=2 else .99,.43,.13,dark,'HoverRing')
ring('Cyan hover annulus',.65,1.01 if PASS>=2 else .91,.345 if PASS>=2 else .397,.095,cyan,'HoverRing')
cyl('Dark recessed underside',(0,0,.48),.65,.06,black,'HoverRing')
cyl('Turret yaw bearing',(0,.15,1.52),.40,.14,dark,'Turret')
cube('Turret rocking cradle',(0,.15,1.72),(.63,.66,.36),dark,.10,'Turret')
for s in [-1,1]:
 c=cube('Fork arm',(s*.31,.16,1.88),(.15,.49,.46),dark,.06,'Turret');c.rotation_euler[0]=-.22
 cyl('Yellow pitch trunnion',(s*.406,.10,1.95),.115,.075,yellow,'Turret','X')
 cube('Red trunnion inset',(s*.45,.10,1.95),(.02,.10,.10),red,.025,'Turret')
# Original launcher points -X. Rotate it to Blender -Y (Unity +Z on export).
deps=bpy.context.evaluated_depsgraph_get()
rot=Matrix.Rotation(math.pi/2,4,'Z')
scale=1.12 if PASS==1 else 1.18
transform=Matrix.Translation((0,.13,2.14)) @ rot @ Matrix.Scale(scale,4) @ Matrix.Translation((0,0,-.49))
emblems=[]
for o in source:
 evaluated=o.evaluated_get(deps);me=bpy.data.meshes.new_from_object(evaluated)
 neo=bpy.data.objects.new('ReusedLauncher_'+o.name,me);scene.collection.objects.link(neo)
 neo.matrix_world=transform@o.matrix_world;parts['Launcher'].append(neo)
 if o.name.startswith(('RocketEmblem','RocketFin','Emblem_Exhaust','Emblem_RedPorthole')):emblems.append(o)
# Reuse the launcher's existing side rocket decal meshes for the tank panels.
for o in emblems:
 me=bpy.data.meshes.new_from_object(o.evaluated_get(deps))
 neo=bpy.data.objects.new('ReusedSideDecal_'+o.name,me);scene.collection.objects.link(neo)
 side=1 if '_1' in o.name and '_-1' not in o.name else -1
 # Convert original panel plane X/Z to tank Y/Z; keep yellow emblem orientation.
 for v in me.vertices:
  p=o.matrix_world@v.co
  v.co=(side*(1.324+(abs(p.y)-.27)*2.15),-(p.x-.18)*2.15+.12,(p.z-.49)*2.15+1.05)
 if PASS>=2:
  import bmesh
  bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(me);bm.free()
 parts['Chassis'].append(neo)
for o in source:bpy.data.objects.remove(o,do_unlink=True)

def join_group(objects,name):
 bpy.ops.object.select_all(action='DESELECT')
 for o in objects:o.select_set(True)
 bpy.context.view_layer.objects.active=objects[0]
 bpy.ops.object.convert(target='MESH');bpy.ops.object.join();o=bpy.context.object;o.name=name
 bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
 # UV coordinates on every surface, including the reused and procedural meshes.
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
 return o
root=bpy.data.objects.new('RocketThiefTank',None);scene.collection.objects.link(root)
def empty(n,loc,parent):
 o=bpy.data.objects.new(n,None);scene.collection.objects.link(o);o.location=loc;o.parent=parent;o.empty_display_size=.18;return o
yaw=empty('TurretYaw',(0,.15,1.52),root)
pitch=empty('LauncherPitch',(0,-.05,.43),yaw)
lodmeshes={}
for group,obs in parts.items():
 o=join_group(obs,group+'_LOD0')
 pivot={'Chassis':Vector((0,0,0)),'HoverRing':Vector((0,0,.397)),'Turret':Vector((0,.15,1.52)),'Launcher':Vector((0,.10,1.95))}[group]
 world=o.matrix_world.copy();o.data.transform(Matrix.Translation(-pivot)@world);o.matrix_world=Matrix.Translation(pivot)
 parent=pitch if group=='Launcher' else yaw if group=='Turret' else root
 world=o.matrix_world.copy();o.parent=parent;o.matrix_world=world
 lodmeshes[group]=[o]
 for i,ratio in [(1,.55),(2,.25)]:
  c=o.copy();c.data=o.data.copy();scene.collection.objects.link(c);c.name=group+'_LOD'+str(i)
  bpy.context.view_layer.objects.active=c
  mod=c.modifiers.new('Reduced game mesh','DECIMATE');mod.ratio=ratio
  bpy.ops.object.modifier_apply(modifier=mod.name)
  c.hide_render=True;c.hide_set(True);lodmeshes[group].append(c)

# Export meshes only, retaining named yaw/pitch transforms. No render setup in FBX.
for o in scene.objects:o.select_set(False)
for o in [root,yaw,pitch]+[o for a in lodmeshes.values() for o in a]:
 o.hide_set(False);o.select_set(True)
bpy.context.view_layer.objects.active=root
bpy.ops.export_scene.fbx(filepath=str(MODEL/'RocketThiefTank.fbx'),use_selection=True,object_types={'MESH','EMPTY'},global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,mesh_smooth_type='FACE',use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,path_mode='AUTO')
for a in lodmeshes.values():
 for o in a[1:]:o.hide_set(True)

stats={}
for level in range(3):
 stats['LOD'+str(level)]={'triangles':sum(sum(len(p.vertices)-2 for p in a[level].data.polygons) for a in lodmeshes.values()),'vertices':sum(len(a[level].data.vertices) for a in lodmeshes.values())}
(OUT/'mesh_stats.json').write_text(json.dumps(stats,indent=2))

scene.render.engine='CYCLES';scene.cycles.samples=24 if PASS<3 else 48
scene.render.resolution_x=1000;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Studio blue world');scene.world.use_nodes=True
scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.16,.21,.32,1)
scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.4
scene.view_settings.view_transform='AgX'
if PASS>=2:scene.view_settings.look='AgX - Medium High Contrast'
floor=mat('Studio only',(.032,.053,.085))
bpy.ops.mesh.primitive_plane_add(size=200);plane=bpy.context.object;plane.name='STUDIO_Floor';plane.data.materials.append(floor)
def area(n,pos,power,size,col):
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.name=n;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.data.color=col;o.rotation_euler=(Vector((0,0,1.2))-o.location).to_track_quat('-Z','Y').to_euler()
area('STUDIO_Key', (2,-4,6),750,5,(1,.89,.78))
area('STUDIO_Fill',(-4,-2,3),550,4,(.65,.8,1))
area('STUDIO_Rim',(2,4,5),1000,3,(.55,.77,1))
bpy.ops.object.light_add(type='AREA',location=(0,0,.35));o=bpy.context.object;o.name='STUDIO_HoverBounce';o.data.energy=45;o.data.color=(0,.8,1);o.data.size=1.4
bpy.ops.object.camera_add();camera=bpy.context.object;camera.name='STUDIO_Camera';camera.data.type='ORTHO';camera.data.ortho_scale=3.95;scene.camera=camera
# Emission is rendered physically by Cycles.
def render(name,pos):
 camera.location=pos;camera.rotation_euler=(Vector((0,0,1.28))-camera.location).to_track_quat('-Z','Y').to_euler()
 scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)
render('pass_%02d_three_quarter'%PASS,(4,-6,3.45))
if PASS>=3:
 for name,pos in [('front',(0,-7,2.4)),('side',(7,0,2.4)),('rear',(0,7,2.4))]:render(name,pos)
 bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'RocketThiefTank.blend'))
print('TANK_DONE',stats)

