import bpy, bmesh, math, json, sys
from pathlib import Path
from mathutils import Vector, Matrix
OUT=Path(__file__).resolve().parents[1]
ROBOT=OUT.parent/'CouchGuy/CouchGuy_Redesigned.fbx'
if not ROBOT.exists():ROBOT=Path(__file__).resolve().parents[5]/'balloon-buddy-gameplay/Unity/Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.fbx'
PASS=int(sys.argv[1]) if len(sys.argv)>1 else 1
(OUT/'Renders').mkdir(exist_ok=True)
(OUT/'Review').mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
asset=bpy.data.collections.new('ShoppingTrolley_EXPORT');scene.collection.children.link(asset)
stage=bpy.data.collections.new('Studio_RENDER_ONLY');scene.collection.children.link(stage)
refs=bpy.data.collections.new('RobotFit_RENDER_ONLY');scene.collection.children.link(refs)
def move(o,c):
 for old in list(o.users_collection):old.objects.unlink(o)
 c.objects.link(o)
def mat(name,c,metal=0,rough=.4):
 m=bpy.data.materials.new(name);m.diffuse_color=(*c,1);m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 p.inputs['Base Color'].default_value=(*c,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
 return m
silver=mat('Trolley_Silver',(.57,.62,.69),.86,.26 if PASS>=3 else .16)
rubber=mat('Trolley_Rubber',(.018,.022,.028),0,.73)
pink=mat('Trolley_PinkGrip',(.60,.009,.22) if PASS>=3 else (.82,.025,.31),0,.51)
dark=mat('Trolley_Hardware',(.10,.125,.16),.8,.34)
def empty(name,p=(0,0,0),parent=None):
 o=bpy.data.objects.new(name,None);asset.objects.link(o);o.location=p;o.parent=parent;o.empty_display_size=.08;return o
root=empty('ShoppingTrolley');root['units']='metres';root['forward']='-Y Blender / +Z Unity';root['scope']='Model only'
groups={}
def mesh(name,v,f,m,group):
 d=bpy.data.meshes.new(name);d.from_pydata(v,[],f);d.update();o=bpy.data.objects.new(name,d);asset.objects.link(o);d.materials.append(m)
 for p in d.polygons:p.use_smooth=True
 groups.setdefault(group,[]).append(o);return o
def tube(name,pts,r=.015,sides=8,material=silver,group='Body',closed=False):
 pts=[Vector(p) for p in pts];v=[];f=[]
 for i,p in enumerate(pts):
  t=(pts[(i+1)%len(pts)]-pts[i-1] if closed else pts[min(i+1,len(pts)-1)]-pts[max(0,i-1)]).normalized()
  a=t.cross(Vector((0,0,1)))
  if a.length<.01:a=t.cross(Vector((0,1,0)))
  a.normalize();b=t.cross(a).normalized()
  for j in range(sides):v.append(p+r*(a*math.cos(j*math.tau/sides)+b*math.sin(j*math.tau/sides)))
 for i in range(len(pts) if closed else len(pts)-1):
  k=(i+1)%len(pts)
  for j in range(sides):f.append((i*sides+j,i*sides+(j+1)%sides,k*sides+(j+1)%sides,k*sides+j))
 if not closed:f.extend([tuple(reversed(range(sides))),tuple((len(pts)-1)*sides+j for j in range(sides))])
 return mesh(name,v,f,material,group)
def softened(pts,cut=.035):
 result=[Vector(pts[0])]
 for i in range(1,len(pts)-1):
  a,b,c=map(Vector,pts[i-1:i+2]);d=min(cut,(b-a).length*.35,(c-b).length*.35);u=b+(a-b).normalized()*d;v=b+(c-b).normalized()*d
  for j in range(5):
   t=j/4;result.append((1-t)**2*u+2*(1-t)*t*b+t*t*v)
 result.append(Vector(pts[-1]));return result
def rr(w,y0,y1,z0,z1,r=.075,n=5):
 pts=[]
 for cx,cy,start in [(w/2-r,y1-r,0),(-w/2+r,y1-r,90),(-w/2+r,y0+r,180),(w/2-r,y0+r,270)]:
  for j in range(n+1):
   a=math.radians(start+j*90/n);x=cx+r*math.cos(a);y=cy+r*math.sin(a);z=z0+(z1-z0)*(y-y0)/(y1-y0);pts.append((x,y,z))
 return pts
def bar(a,b,r=.02,group='Body',m=silver,sides=10):return tube('Tube', [a,b],r,sides,m,group)
def box(name,p,size,m,group,bevel=.015):
 bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.name=name;move(o,asset);o.dimensions=size;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(m)
 if bevel:
  mod=o.modifiers.new('Edge radius','BEVEL');mod.width=bevel;mod.segments=2;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
 for f in o.data.polygons:f.use_smooth=True
 mod=o.modifiers.new('Weighted normals','WEIGHTED_NORMAL');bpy.ops.object.modifier_apply(modifier=mod.name)
 groups.setdefault(group,[]).append(o);return o
# Basket is broad enough for a folded-arm default robot, without becoming the oversized variant.
bw=.92 if PASS==1 else 1.02
tw=1.22 if PASS==1 else 1.28
fy=-.64;by=.60;ty0=-.89;ty1=.83;floor=.60
def ring(t):return rr(bw+(tw-bw)*t,fy+(ty0-fy)*t,by+(ty1-by)*t,floor+.65*t,floor+.75*t,.055+ .025*t)
tube('Rolled upper rim',ring(1),.026,12,group='Basket',closed=PASS>=2)
tube('Lower perimeter',ring(0),.020,10,group='Basket',closed=PASS>=2)
for t in [.26,.51,.76]:tube('Horizontal basket wire',ring(t),.0085,6,group='Basket',closed=PASS>=2)
for side in [-1,1]:
 for j in range(14):
  u=(j+1)/15 if PASS>=4 else j/13;y=fy+(by-fy)*u;yt=ty0+(ty1-ty0)*u
  bar((side*bw/2,y,floor),(side*tw/2,yt,1.25+.10*u),.0085,'Basket',sides=6)
for back in [False,True]:
 for j in range(11):
  u=(j+1)/12 if PASS>=4 else (j+.5)/11;x=(u-.5)*bw;xt=(u-.5)*tw
  bar((x,by if back else fy,floor),(xt,ty1 if back else ty0,1.35 if back else 1.25),.0085,'Basket',sides=6)
if PASS>=4:
 for s in [-1,1]:
  for back in [False,True]:
   r0=.055;r1=.080;d=1-1/math.sqrt(2)
   bar((s*(bw/2-r0*d),by-r0*d if back else fy+r0*d,floor),(s*(tw/2-r1*d),ty1-r1*d if back else ty0+r1*d,1.35 if back else 1.25),.015,'Basket',sides=8)
for j in range(12):
 x=-bw/2+.035+j*(bw-.07)/11;bar((x,fy+.025,floor),(x,by-.025,floor),.008,'Basket',sides=6)
for j in range(16):
 y=fy+.04+j*(by-fy-.08)/15;bar((-bw/2+.025,y,floor+.010),(bw/2-.025,y,floor+.010),.008,'Basket',sides=6)
# Chassis rails and angled basket supports.
tube('Lower chassis',rr(1.00,-.75,.65,.345,.345,.085),.031,12,group='Frame',closed=True)
for s in [-1,1]:
 tube('Basket support',[(s*.47,-.65,.35),(s*.45,-.48,.40),(s*.40,.12,.59),(s*.40,.54,.60)],.029,10,group='Frame')
 tube('Rear upright',[(s*.47,.56,.35),(s*.46,.60,.42),(s*.46,.49,.60)],.029,10,group='Frame')
 # Rounded handle return, deliberately behind rear basket.
 handlepts=[(s*.61,.77,1.32),(s*.61,.85,1.36),(s*.60,.99,1.42),(s*.56,1.07,1.45),(s*.49,1.09,1.45)] if PASS>=3 else [(s*.61,.77,1.32),(s*.61,.85,1.42),(s*.60,.99,1.52),(s*.56,1.07,1.55),(s*.49,1.09,1.55)]
 tube('Handle return',softened(handlepts) if PASS>=3 else handlepts,.026,12,group='Frame')
hz=1.45 if PASS>=3 else 1.55
bar((-.49,1.09,hz),(.49,1.09,hz),.026,'Frame',sides=12)
bar((-.46,1.09,hz),(.46,1.09,hz),.038,'Grip',pink,20)
for s in [-1,1]:bar((s*.46,1.09,hz),(s*.478,1.09,hz),.040,'Grip',pink,20)
# Four independent vertical swivels with trailing axle, two fork cheeks, and axle-centred wheels.
def lathe(name,center,profile,material,group,n=24):
 v=[];f=[];c=Vector(center)
 for x,r in profile:
  for j in range(n):v.append(c+Vector((x,r*math.sin(j*math.tau/n),r*math.cos(j*math.tau/n))))
 for i in range(len(profile)-1):
  for j in range(n):f.append((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j))
 f.extend([tuple(reversed(range(n))),tuple((len(profile)-1)*n+j for j in range(n))]);return mesh(name,v,f,material,group)
for label,x,y in [('FL',-.50,-.68),('FR',.50,-.68),('RL',-.50,.58),('RR',.50,.58)]:
 g='Swivel_'+label;wg='Wheel_'+label
 bar((x,y,.285),(x,y,.365),.045,g,dark,12)
 # Circular swivel bearing and top plate.
 bar((x,y,.285),(x,y,.315),.067,g,silver,16)
 wy=y+.045;wz=.135
 for s in [-1,1]:
  a=Vector((x+s*.066,y,.285));b=Vector((x+s*.066,wy,wz))
  o=box('Fork cheek',(a+b)/2,(.020,.065,(b-a).length+.02),silver,g,.009);o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler()
 lathe('Rubber tyre',(x,wy,wz),[(-.050,.090),(-.052,.112),(-.037,.132),(-.022,.135),(.022,.135),(.037,.132),(.052,.112),(.050,.090)],rubber,wg)
 lathe('Wheel hub',(x,wy,wz),[(-.054,0),(-.054,.064),(-.043,.083),(.043,.083),(.054,.064),(.054,0)],silver,wg)
 lathe('Axle cap',(x,wy,wz),[(-.079,0),(-.079,.024),(.079,.024),(.079,0)],dark,wg,12)
def join_group(name,parent,pivot=(0,0,0)):
 obs=groups[name];bpy.ops.object.select_all(action='DESELECT')
 for o in obs:o.select_set(True)
 bpy.context.view_layer.objects.active=obs[0];bpy.ops.object.join();o=bpy.context.object;o.name=name
 scene.cursor.location=pivot;bpy.ops.object.origin_set(type='ORIGIN_CURSOR');bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
 world=o.matrix_world.copy();o.parent=parent;o.matrix_world=world
 if PASS>=4:
  bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.00001);bmesh.ops.dissolve_degenerate(bm,edges=bm.edges,dist=.000001);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(o.data);bm.free()
 return o
body=join_group('Basket',root);frame=join_group('Frame',root);grip=join_group('Grip',root)
for label,x,y in [('FL',-.50,-.68),('FR',.50,-.68),('RL',-.50,.58),('RR',.50,.58)]:
 s=join_group('Swivel_'+label,root,(x,y,.315));s['rotation_axis']='local Z';w=join_group('Wheel_'+label,s,(x,y+.045,.135));w['rotation_axis']='local X';w['radius_m']=.135
seat=empty('SeatPoint',(0,-.02,.65),root)
gx=.32 if PASS>=5 else .39
empty('LeftGripPoint',(-gx,1.09,hz),root);empty('RightGripPoint',(gx,1.09,hz),root)
scene.cursor.location=(0,0,0)
# Reuse the existing robot, posing only temporary render copies. All references excluded from FBX.
p=ROBOT
before=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(p),use_anim=False);imported=set(bpy.data.objects)-before
rig=next(o for o in imported if o.type=='ARMATURE')
robroot=next(o for o in imported if o.name=='CouchGuy_Root')
# Unity prefab overrides source root scale 100 -> 50 and position Y=.8.
robroot.scale=(.5,.5,.5);robroot.location=(0,1.48,.8)
for o in imported:move(o,refs)
weapons=set()
for o in imported:
 if o.name.startswith('Weapon'):weapons.update([o,*o.children_recursive])
for o in weapons:
 imported.discard(o);bpy.data.objects.remove(o,do_unlink=True)
def pose_arm(side,shoulder,elbow,wrist,handend):
 for name,a,b in [('UpperArm_'+side,shoulder,elbow),('LowerArm_'+side,elbow,wrist),('Hand_'+side,wrist,handend)]:
  pb=rig.pose.bones.get(name)
  if not pb:continue
  # All target coordinates are robot-local authored units. No animation is authored or exported.
  a,b=Vector(a),Vector(b);q=(b-a).to_track_quat('Y','Z');pb.matrix=Matrix.Translation(a)@q.to_matrix().to_4x4();bpy.context.view_layer.update()
def arms(push=True):
 for side,s in [('L',-1),('R',1)]:
  if push:
   z=1.30 if PASS>=3 else 1.50
   wx=.62 if PASS>=5 else .78
   pose_arm(side,(s*.58,-.015,1.19),(s*.80 if PASS>=5 else s*.89,-.29,1.18 if PASS>=3 else 1.30),(s*wx,-.62,z),(s*wx,-.91,z))
  else:pose_arm(side,(s*.58,-.015,1.19),(s*.76,-.30,1.03),(s*.56,-.51,1.15),(s*.56,-.80,1.15))
arms(True)
def freeze_robot(name,loc,push):
 robroot.location=loc;arms(push);bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get();copies=[]
 for o in list(refs.objects):
  if o.type!='MESH' or o.name.startswith('Fit_'):continue
  ev=o.evaluated_get(dg);d=bpy.data.meshes.new_from_object(ev);c=bpy.data.objects.new('Fit_'+name+'_'+o.name,d);refs.objects.link(c);c.matrix_world=o.matrix_world.copy();copies.append(c)
 return copies
pusher=freeze_robot('Pusher',(0,1.48,.8),True)
rider=freeze_robot('Rider',(0,-.02,.625),False)
for o in list(imported):
 if o.name in bpy.data.objects:bpy.data.objects.remove(o,do_unlink=True)
for o in refs.objects:o.hide_render=True
# Studio lighting, no decorative additions to the asset.
ground=mat('Studio_Porcelain',(.19,.225,.29),0,.83)
bpy.ops.mesh.primitive_plane_add(size=200);o=bpy.context.object;o.name='StudioFloor';o.location.z=-.006;o.data.materials.append(ground);move(o,stage)
world=bpy.data.worlds.new('StudioWorld');scene.world=world;world.use_nodes=True
next(n for n in world.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.34,.40,.52,1)
next(n for n in world.node_tree.nodes if n.type=='BACKGROUND').inputs[1].default_value=.3 if PASS>=3 else .45
def aim(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
for name,loc,power,size,color in [('Key',(0,-3,5),1000,4,(.90,.94,1)),('Rim',(2,3,4),1400,3,(.74,.83,1)),('Fill',(-3,1,2.5),900,3,(1,.83,.78))]:
 d=bpy.data.lights.new(name,'AREA');d.energy=power*(.55 if PASS>=3 else 1);d.shape='DISK';d.size=size;d.color=color;o=bpy.data.objects.new(name,d);stage.objects.link(o);o.location=loc;aim(o,(0,0,.8))
d=bpy.data.cameras.new('StudioCamera');cam=bpy.data.objects.new('StudioCamera',d);stage.objects.link(cam);scene.camera=cam;d.type='ORTHO';d.ortho_scale=2.9
scene.render.engine='CYCLES';scene.cycles.samples=32 if PASS<4 else 64;scene.cycles.use_denoising=True
scene.render.resolution_x=1000;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
def render(name,loc,target=(0,.05,.77),scale=2.75,fit=False):
 for o in refs.objects:o.hide_render=not fit
 cam.location=loc;aim(cam,target);cam.data.ortho_scale=scale;scene.render.filepath=str(OUT/('Renders' if PASS>=4 else 'Review')/(name+'.png'));bpy.ops.render.render(write_still=True)
if PASS<4:
 render(f'Iteration{PASS}_ThreeQuarter',(3,-4,2.65))
 if PASS>=2:render(f'Iteration{PASS}_RobotFit',(3,-4,2.8),(0,.45,1.0),3.6,True)
else:
 render('01_ThreeQuarter',(3,-4,2.65))
 render('02_Front',(0,-5,1.75))
 render('03_Rear',(0,10,1.55))
 render('04_Side',(5,0,1.75))
 render('05_RobotFit',(3,-4,2.8),(0,.45,1.04),3.55,True)
 render('06_RobotFit_Side',(5,.3,2.1),(0,.4,1.02),3.6,True)
 render('07_RobotFit_Rear',(3,4,2.8),(0,.45,1.0),3.55,True)
 for o in refs.objects:o.hide_render=True
 cam.location=(3,-4,2.65);aim(cam,(0,.05,.77));cam.data.ortho_scale=2.75
 # Explicit triangles and UVs on export meshes; no dependence on procedural shader nodes.
 for o in asset.objects:
  if o.type!='MESH':continue
  bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
  bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.01);bpy.ops.object.mode_set(mode='OBJECT')
  mod=o.modifiers.new('Export triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
 bpy.ops.object.select_all(action='DESELECT')
 for o in asset.objects:o.select_set(True)
 bpy.context.view_layer.objects.active=frame
 bpy.ops.export_scene.fbx(filepath=str(OUT/'ShoppingTrolley.fbx'),use_selection=True,object_types={'EMPTY','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_anim=False,use_mesh_modifiers=True,add_leaf_bones=False,use_custom_props=True)
 bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Source~'/'ShoppingTrolley_Studio.blend'))
 stats={'triangles':sum(len(o.data.polygons) for o in asset.objects if o.type=='MESH'),'meshes':sum(o.type=='MESH' for o in asset.objects),'materials':[m.name for m in [silver,rubber,pink,dark]],'robot_source':str(p),'robot_prefab_scale_ratio':.5,'pusher_root_blender_m':[0,1.48,.8],'rider_root_blender_m':[0,-.02,.625],'basket_floor_m':.61,'basket_inner_floor_width_m':bw-.04,'basket_inner_floor_length_m':by-fy-.04,'handle_height_m':hz,'objects':[{'name':o.name,'parent':o.parent.name if o.parent else None,'local_position':list(o.location)} for o in asset.objects]}
 (OUT/'ModelReport.json').write_text(json.dumps(stats,indent=2))
 # The primary source is clean for direct model import. Studio and robot references live in Unity-ignored Source~.
 for col in [stage,refs]:
  for o in list(col.objects):bpy.data.objects.remove(o,do_unlink=True)
  bpy.data.collections.remove(col)
 scene.camera=None
 for screen in bpy.data.screens:
  for area in screen.areas:
   if area.type=='VIEW_3D':
    area.spaces.active.region_3d.view_distance=3.7;area.spaces.active.region_3d.view_location=(0,.05,.78)
    area.spaces.active.region_3d.view_rotation=Vector((3,-4,2.65)).to_track_quat('Z','Y')
 bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'ShoppingTrolley.blend'))
print('COMPLETE PASS',PASS,flush=True)
