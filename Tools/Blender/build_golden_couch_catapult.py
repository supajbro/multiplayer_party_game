"""Explicit, offline asset authoring. No Unity/runtime behaviour is installed.

Run with Blender's Python, passing an iteration number (1..5). The source rig
uses ordinary expression drivers; FBX gets a separate, sampled skeleton.
"""
import bpy, math, sys, json
from pathlib import Path
from mathutils import Vector, Matrix
from math import sin, cos, pi, radians

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/_Project/Models/GoldenCouchCatapult'
OUT.mkdir(parents=True, exist_ok=True)
REVIEW = OUT / 'Review'
REVIEW.mkdir(exist_ok=True)
ITER = int(sys.argv[-1]) if sys.argv[-1].isdigit() else 1
bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene
S.unit_settings.system = 'METRIC'
S.render.fps = 30
parts = {}

def material(name, color, metal, rough, emission=0):
    m = bpy.data.materials.new(name); m.diffuse_color=(*color,1); m.use_nodes=True
    n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    n.inputs['Base Color'].default_value=(*color,1)
    n.inputs['Metallic'].default_value=metal; n.inputs['Roughness'].default_value=rough
    n.inputs['Emission Color'].default_value=(*color,1); n.inputs['Emission Strength'].default_value=emission
    return m
gold=material('GCC_PolishedGold',(0.83,.43,.045),.82,.23)
seat=material('GCC_GoldUpholstery',(.92,.49,.055),.52,.3 if ITER<3 else .26)
edge=material('GCC_ChampagneTrim',(.98,.73,.26),.8,.22)
white=material('GCC_CeramicAlloy',(.47,.53,.61),.55,.3)
dark=material('GCC_Graphite',(.025,.039,.061),.6,.32)
steel=material('GCC_PistonChrome',(.57,.7,.79),.9,.18)
cyan=material('GCC_CyanEmission',(.008,.72,.95),.3,.22,3)

def finish(o,name,mat,group):
    o.name=name; o.data.materials.append(mat)
    for p in o.data.polygons:p.use_smooth=True
    parts.setdefault(group,[]).append(o)
    return o
def box(name,loc,dim,mat,group='Base',bevel=.08):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc); o=bpy.context.object
    o.dimensions=dim; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        m=o.modifiers.new('Manufactured radii','BEVEL'); m.width=bevel; m.segments=3 if 1<ITER<5 else 2
        bpy.ops.object.modifier_apply(modifier=m.name)
        m=o.modifiers.new('Corner normals','WEIGHTED_NORMAL'); m.keep_sharp=True
        bpy.ops.object.modifier_apply(modifier=m.name)
    return finish(o,name,mat,group)
def cyl(name,loc,r,depth,mat,group='Base',axis='Z',vertices=32):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=r,depth=depth,location=loc)
    o=bpy.context.object
    if axis=='X':o.rotation_euler.y=pi/2
    if axis=='Y':o.rotation_euler.x=pi/2
    b=o.modifiers.new('Machined rim','BEVEL'); b.width=min(.035,depth*.15); b.segments=2
    bpy.ops.object.modifier_apply(modifier=b.name)
    return finish(o,name,mat,group)
def sphere(name,loc,scale,mat,group):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12 if ITER>=5 else 16,ring_count=6 if ITER>=5 else 8,location=loc)
    o=bpy.context.object; o.scale=scale
    return finish(o,name,mat,group)
def tube(name,pts,r,mat,group):
    c=bpy.data.curves.new(name,'CURVE'); c.dimensions='3D'; c.resolution_u=1
    c.bevel_depth=r; c.bevel_resolution=(0 if r<.06 else 1) if ITER>=5 else (0 if ITER>=3 and r<.035 else 2)
    sp=c.splines.new('POLY'); sp.points.add(len(pts)-1)
    for p,v in zip(sp.points,pts):p.co=(*v,1)
    o=bpy.data.objects.new(name,c); S.collection.objects.link(o)
    bpy.context.view_layer.objects.active=o; o.select_set(True)
    bpy.ops.object.convert(target='MESH'); o.select_set(False)
    return finish(o,name,mat,group)
def arc(name,r,z,start,end,mat,group='Base',thickness=.04):
    steps=max(8,int(abs(end-start)*16)) if ITER>=3 else 48
    return tube(name,[(r*cos(t),r*sin(t),z) for t in [start+(end-start)*i/steps for i in range(steps+1)]],thickness,mat,group)

# Fixed circular station and a genuinely separate slew bearing.
cyl('Foundation', (0,0,.14),3.65,.28,dark,vertices=96)
cyl('Lower alloy drum',(0,0,.32),3.56,.28,white,vertices=96)
cyl('Gold perimeter',(0,0,.5),3.6,.12,gold,vertices=96)
for k in range(12):
    a=2*pi*k/12
    arc('Segmented cyan belt',3.565,.35,a+.035,a+pi/6-.035,cyan,thickness=.045)
    o=box('Rim seam',(3.49*cos(a),3.49*sin(a),.34),(.13,.14,.3),dark,bevel=.025);o.rotation_euler.z=a
cyl('Upper deck',(0,0,.59),3.38,.12,white,vertices=96)
arc('Deck gold inlay',3.12,.658,0,2*pi,edge,thickness=.025)
cyl('Station pedestal',(0,0,.86),2.45,.48,dark,vertices=64)
cyl('Pedestal crown',(0,0,1.08),2.48,.11,gold,vertices=64)
for k in range(8):
    a=2*pi*k/8
    o=box('Armour buttress',(2.25*cos(a),2.25*sin(a),.85),(.62,.65,.53),white,bevel=.1);o.rotation_euler.z=a
    o=box('Gold buttress insert',(2.53*cos(a),2.53*sin(a),.85),(.12,.3,.35),gold,bevel=.04);o.rotation_euler.z=a
    cyl('Deck bolt',(2.85*cos(a),2.85*sin(a),.69),.07,.045,steel,vertices=12)
for i in range(4):
    # Stairs extend forwards; no floating treads or open foundation gap.
    y=-3.75+i*.30; height=.15+i*.15 if ITER>=2 else .18+i*.28; z=height/2
    box('Stair %d'%(i+1),(0,y,z),(2.35,1.0,height),white,bevel=.045)
    box('Stair nosing',(0,y-.49,height),(2.25,.05,.035),edge,bevel=.012)
for x in [-1.32,1.32]:
    o=box('Stair cheek',(x,-3.30,.35),(.3,1.8,.53),gold,bevel=.09)
cyl('Slew bearing lower race',(0,0,1.2),1.84,.2,steel,vertices=64)
cyl('Slew shadow gap',(0,0,1.32),1.79,.08,dark,vertices=64)
cyl('Rotating platform',(0,0,1.4),1.85,.12,gold,'Yaw',vertices=64)
arc('Slew light',1.8,1.35,0,2*pi,cyan,'Yaw',.025)
cyl('Turntable top',(0,0,1.48),1.68,.08,dark,'Yaw',vertices=64)

# Raised front plaque with a modeled, legible couch emblem.
box('Badge bezel',(0,-2.45,.99),(1.65,.22,.78),edge,bevel=.13)
box('Badge face',(0,-2.58,1.0),(1.43,.08,.61),dark,bevel=.1)
for x in [-.25,.25]:box('Emblem back',(x,-2.64,1.10),(.48,.07,.23),gold,bevel=.05)
box('Emblem seat',(0,-2.65,.91),(1.0,.09,.12),gold,bevel=.04)
for x in [-.53,.53]:
    box('Emblem arm',(x,-2.65,1.0),(.14,.1,.25),gold,bevel=.06)
    box('Emblem foot',(x*.8,-2.65,.80),(.07,.08,.12),gold,bevel=.02)

# Couch is built in couch-local coordinates, underside at z=0.
box('Couch undercarriage',(0,0,.12),(5.95,1.95,.24),dark,'Couch',.13)
box('Couch alloy apron',(0,0,.27),(6.12,2.02,.28),white,'Couch',.14)
box('Couch gold rail',(0,-.99,.42),(5.86,.14,.18),gold,'Couch',.07)
box('Apron cyan',(0,-1.062,.28),(3.7,.035,.06),cyan,'Couch',.025)
box('Back frame',(0,.77,1.20),(5.35,.42,1.65),gold,'Couch',.22)
box('Rear inset armour',(0,1.005,.91),(4.83,.10,.51),white,'Couch',.09)
box('Rear light',(0,1.067,.92),(3.7,.025,.055),cyan,'Couch',.02)
for i in range(4):
    x=(i-1.5)*1.18
    box('Seat %d piping'%(i+1),(x,-.19,.57),(1.16,1.36,.25),edge,'Couch',.115)
    box('Seat %d cushion'%(i+1),(x,-.18,.64),(1.11,1.31,.30),seat,'Couch',.14)
    tube('Seat seam',[(x-.45,-.845,.66),(x+.45,-.845,.66)],.012,gold,'Couch')

# Continuous diamond tuft upholstery with actual recessed button wells.
verts=[]; faces=[]; nx=72 if ITER>=5 else (80 if ITER>=3 else 100); nz=24 if ITER>=5 else (28 if ITER>=3 else 36)
buttons=[]
for row in range(4):
    z=.94+row*.30
    for col in range(9):
        x=-2.30+col*.575+(row%2)*.2875
        if x<2.4:buttons.append((x,z))
for j in range(nz+1):
    z=.78+1.25*j/nz
    for i in range(nx+1):
        x=-2.48+4.96*i/nx
        d=min(((x-bx)/.38)**2+((z-bz)/.24)**2 for bx,bz in buttons)
        # Puff between buttons; narrow diagonal channels give a Chesterfield read.
        u=(x+2.3)/.575; v=(z-.94)/.30
        diag=min(abs((u+v*.5)%1-.5),abs((u-v*.5)%1-.5))
        y=.465-.12*(1-math.exp(-d*3))+.022*math.exp(-diag*diag/.005)
        verts.append((x,y,z))
for j in range(nz):
    for i in range(nx):
        a=j*(nx+1)+i;faces.append((a,a+1,a+nx+2,a+nx+1))
me=bpy.data.meshes.new('Tufted continuous surface');me.from_pydata(verts,[],faces);me.update()
o=bpy.data.objects.new('Diamond tufted upholstery',me);S.collection.objects.link(o);finish(o,o.name,seat,'Couch')
if ITER>=2:
    bpy.context.view_layer.objects.active=o
    sol=o.modifiers.new('Closed upholstery backing','SOLIDIFY');sol.thickness=.25;sol.offset=-1
    bpy.ops.object.modifier_apply(modifier=sol.name)
for x,z in buttons:
    sphere('Tuft button',(x,.414,z),(.055,.032,.055),gold,'Couch')
    # Explicit diagonal seams between staggered button rows.
    if ITER>=2:
        for dx in [-.2875,.2875]:
            if z<1.8 and -2.4<x+dx<2.4:
                tube('Diamond stitched channel',[(x+dx*t/8,.405-.035*sin(pi*t/8),z+.30*t/8) for t in range(9)],.009,gold,'Couch')
if ITER>=3:
    tube('Upholstery top rolled welt',[(-2.47+4.94*i/48,.48,2.015) for i in range(49)],.065,edge,'Couch')
    for x in [-2.47,2.47]:tube('Upholstery side welt',[(x,.48,.80),(x,.48,2.015)],.055,edge,'Couch')
for s in [-1,1]:
    x=s*2.79
    box('Rolled arm pedestal',(x,0,.71),(.64,1.90,.95),gold,'Couch',.25)
    # Long roll and a front-facing inward scroll.
    o=cyl('Chesterfield rolled arm',(x,.02,1.31),.41,1.85,seat,'Couch','Y',32)
    pts=[]
    for i in range(65):
        t=i/64; a=-pi/2+2*pi*1.15*t; r=.35*(1-.82*t)
        pts.append((x+s*r*cos(a),-.943,1.31+r*sin(a)))
    tube('Gold scroll piping',pts,.048,edge,'Couch')
    cyl('Arm front medallion',(x,-1.025,.53),.18,.09,edge,'Couch','Y',24)
    cyl('Arm medallion inset',(x,-1.08,.53),.10,.04,dark,'Couch','Y',24)
    box('Arm side alloy',(s*3.12,0,.72),(.09,1.4,.45),white,'Couch',.07)
    box('Arm cyan panel',(s*3.173,-.09,.78),(.025,.92,.09),cyan,'Couch',.025)
    for y in [-.65,.5]:box('Apron gold clasp',(s*2.05,y,.19),(.15,.4,.29),edge,'Couch',.045)

# Each long mechanical member is modeled along local +Z, then rigidly skinned.
for s,label in [(-1,'L'),(1,'R')]:
    x=s*1.82
    box('Lower hinge pedestal',(x,.48,1.58),(.62,.7,.30),white,'Yaw',.10)
    for z in [0,1.88]:
        cyl('Arm pivot housing',(0,0,z),.265,.48,gold,'Arm_'+label,'X',24)
        for sx in [-.27,.27]:
            cyl('Pivot chrome rim',(sx,0,z),.205,.06,steel,'Arm_'+label,'X',24)
            cyl('Pivot dark inset',(sx*1.13,0,z),.143,.04,dark,'Arm_'+label,'X',20)
            cyl('Pivot luminous core',(sx*1.24,0,z),.075,.025,cyan,'Arm_'+label,'X',16)
    box('Arm structural spine',(0,0,.94),(.30,.37,1.63),dark,'Arm_'+label,.10)
    box('Arm fairing',(0,-.045,.94),(.40,.35,1.18),white,'Arm_'+label,.10)
    box('Arm gold stripe',(0,-.23,.94),(.17,.07,.98),gold,'Arm_'+label,.045)
    cyl('Hydraulic barrel',(0,0,.57),.16,1.14,gold,'Barrel_'+label,vertices=24)
    for z in [.12,1.05]:cyl('Barrel collar',(0,0,z),.2,.13,white,'Barrel_'+label,vertices=24)
    cyl('Barrel mounting eye',(0,0,0),.20,.34,steel,'Barrel_'+label,'X',24)
    cyl('Polished piston rod',(0,0,.60),.085,1.20,steel,'Rod_'+label,vertices=20)
    cyl('Rod eye',(0,0,0),.16,.30,gold,'Rod_'+label,'X',24)

# Rigid skin: one vertex weight per vertex, one combined mesh per moving member.
bone_names=['Base','Yaw','Couch','Arm_L','Arm_R','Barrel_L','Barrel_R','Rod_L','Rod_R']
ad=bpy.data.armatures.new('Catapult mechanical skeleton');rig=bpy.data.objects.new('GCC_Rig',ad);S.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
for name in bone_names:
    b=ad.edit_bones.new(name);b.head=(0,0,0);b.tail=(0,1,0)
    if name not in ['Base','Yaw']:b.parent=ad.edit_bones['Yaw']
    if name=='Yaw':b.parent=ad.edit_bones['Base']
bpy.ops.object.mode_set(mode='OBJECT');rig.select_set(False)
for pbone in rig.pose.bones:pbone.rotation_mode='XYZ'
for group,objs in parts.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:o.select_set(True)
    bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join();o=bpy.context.object
    o.name='GCC_'+group
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    vg=o.vertex_groups.new(name=group);vg.add(list(range(len(o.data.vertices))),1,'REPLACE')
    mod=o.modifiers.new('Rigid mechanical skin','ARMATURE');mod.object=rig;o.parent=rig
    o.select_set(False)

# Drivers are ordinary expressions: custom properties are editable in Blender.
rig['launch_angle_deg']=0.0;rig.id_properties_ui('launch_angle_deg').update(min=-15,max=60,description='Launch elevation: four synchronized arms/piston members. Positive raises the front.')
rig['direction_deg']=0.0;rig.id_properties_ui('direction_deg').update(min=-360,max=360,description='Independent yaw; unrestricted full-circle rotation.')
def drv(bone,path,index,expr):
    fc=rig.pose.bones[bone].driver_add(path,index);d=fc.driver;d.type='SCRIPTED'
    v=d.variables.new();v.name='p';v.targets[0].id=rig;v.targets[0].data_path='["launch_angle_deg"]'
    v=d.variables.new();v.name='yaw';v.targets[0].id=rig;v.targets[0].data_path='["direction_deg"]'
    d.expression=expr
A='(1.1344640138+p*0.006981317)' # 65deg + .4 * pitch
Y='(0.48-1.88*cos('+A+'))'; Z='(1.58+1.88*sin('+A+'))'
drv('Yaw','rotation_euler',2,'yaw*pi/180')
drv('Couch','location',1,Y);drv('Couch','location',2,Z)
drv('Couch','rotation_euler',0,'-p*pi/180')
for s,label in [(-1,'L'),(1,'R')]:
    drv('Arm_'+label,'location',0,str(s*1.82));drv('Arm_'+label,'location',1,'.48');drv('Arm_'+label,'location',2,'1.58')
    drv('Arm_'+label,'rotation_euler',0,'pi/2-'+A)
    # Piston anchors occupy an offset plane, clear of the structural arm.
    UY='(0.48-1.50*cos('+A+'))'; UZ='(1.58+1.50*sin('+A+'))'
    for name in ['Barrel_'+label,'Rod_'+label]:drv(name,'location',0,str(s*1.43))
    drv('Barrel_'+label,'location',1,'-.95');drv('Barrel_'+label,'location',2,'1.57')
    drv('Barrel_'+label,'rotation_euler',0,'-atan2('+UY+'+.95,'+UZ+'-1.57)')
    drv('Rod_'+label,'location',1,UY);drv('Rod_'+label,'location',2,UZ)
    drv('Rod_'+label,'rotation_euler',0,'pi-atan2('+UY+'+.95,'+UZ+'-1.57)')
    # Upper bracket spans from the arm plane to the hydraulic plane.

# Add attachment spacers rigidly to the arm to bridge the .39m offset.
for s,label in [(-1,'L'),(1,'R')]:
    before=len(parts['Arm_'+label])
    cyl('Piston upper clevis',(-s*.195,0,1.50),.13,.47,steel,'Arm_'+label,'X',20)
    o=parts['Arm_'+label][-1]
    bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    vg=o.vertex_groups.new(name='Arm_'+label);vg.add(list(range(len(o.data.vertices))),1,'REPLACE')
    m=o.modifiers.new('Rigid skin','ARMATURE');m.object=rig;o.parent=rig;o.select_set(False)
    # Stationary lower clevis, including a visible pivot eye.
    o=cyl('Lower piston clevis',(s*1.43,-.95,1.57),.22,.39,dark,'Yaw','X',24)
    bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    vg=o.vertex_groups.new(name='Yaw');vg.add(list(range(len(o.data.vertices))),1,'REPLACE')
    m=o.modifiers.new('Rigid skin','ARMATURE');m.object=rig;o.parent=rig;o.select_set(False)

# Couch upper hinges are located at local origin of the couch carrier.
for s in [-1,1]:
    o=box('Couch upper clevis',(s*1.82,0,-.08),(.53,.49,.30),white,'Couch',.07)
    bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    vg=o.vertex_groups.new(name='Couch');vg.add(list(range(len(o.data.vertices))),1,'REPLACE')
    m=o.modifiers.new('Rigid skin','ARMATURE');m.object=rig;o.parent=rig;o.select_set(False)

def set_pose(p=0,yaw=0):
    rig['launch_angle_deg']=p;rig['direction_deg']=yaw;rig.update_tag();bpy.context.view_layer.update()

# Four semantic motions + angle sweep. Yaw is deliberately absent from every clip.
clips=[('Idle',1,61),('WindUp',71,106),('Launch',116,134),('Reset',144,189),('LaunchAngle',199,274)]
def pitch_at(name,t):
    smooth=lambda v:v*v*(3-2*v)
    if name=='Idle':return 1.2*sin(2*pi*t)
    if name=='WindUp':return -15*smooth(t)
    if name=='Launch':return -15+75*(1-(1-t)**3)
    if name=='Reset':return 60*(1-smooth(t))
    return -15+75*t
act=bpy.data.actions.new('GCC_SourceSequence');rig.animation_data_create();rig.animation_data.action=act
for name,start,end in clips:
    S.timeline_markers.new(name,frame=start)
    for frame in range(start,end+1):
        rig['launch_angle_deg']=pitch_at(name,(frame-start)/(end-start));rig.keyframe_insert(data_path='["launch_angle_deg"]',frame=frame)
S.frame_start=1;S.frame_end=274;S.frame_set(1);set_pose()

# Studio objects are separated and excluded from the FBX selection.
studio=bpy.data.collections.new('Studio_ONLY_not_exported');S.collection.children.link(studio)
def to_studio(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    studio.objects.link(o)
floor=box('Studio floor',(0,0,-.15),(200,200,.1),material('Studio ground',(.025,.037,.065),.1,.42),'Studio',.02);to_studio(floor)
world=bpy.data.worlds.new('Studio world');S.world=world;world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.15,.21,.32,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.5
for name,pos,power,size,col in [('Key',(-5,-6,10),2200,7,(1,.88,.68)),('Fill',(6,-2,7),1700,6,(.56,.8,1)),('Rim',(1,6,10),2600,6,(1,.74,.4))]:
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size;d.color=col
    o=bpy.data.objects.new(name,d);studio.objects.link(o);o.location=pos;o.rotation_euler=(Vector((0,0,2))-o.location).to_track_quat('-Z','Y').to_euler()
camdata=bpy.data.cameras.new('Review camera');cam=bpy.data.objects.new('Review camera',camdata);studio.objects.link(cam);S.camera=cam
camdata.type='ORTHO';camdata.ortho_scale=10.2
S.render.engine='CYCLES';S.cycles.samples=24;S.cycles.use_denoising=True
S.render.resolution_x=1100;S.render.resolution_y=900;S.render.resolution_percentage=100
S.view_settings.view_transform='AgX'
def render(name,pos,pitch=0,yaw=0):
    rig.animation_data.action=None;set_pose(pitch,yaw)
    cam.location=pos;cam.rotation_euler=(Vector((0,-.15,2.25))-cam.location).to_track_quat('-Z','Y').to_euler()
    S.render.filepath=str(REVIEW/(name+'.png'));bpy.ops.render.render(write_still=True)

render('Iteration%d_Perspective'%ITER,(9,-12,8),0)
if ITER==1:render('Iteration1_Side',(12,0,4),30)
if ITER==2:
    render('Iteration2_WindUp',(10,-12,7),-15)
    render('Iteration2_LaunchSide',(12,0,5),60)
if ITER==3:
    render('Iteration3_Rear',(9,12,7),0)
    render('Iteration3_Launch',(9,-12,8),45,35)
if ITER>=4:
    for name,pos,p,y in [('Front',(0,-15,5),0,0),('Rear',(0,15,5),0,0),('Side',(15,0,4),0,0),('Perspective',(9,-12,8),0,0),('WindUp',(9,-12,7),-15,0),('Launch35',(10,-12,7),35,0),('Launch60_Side',(15,0,5),60,0),('Yaw135_Launch45',(9,-12,8),45,135)]:render(name,pos,p,y)

rig.animation_data.action=act;S.frame_set(1);set_pose()
rig.show_in_front=True;ad.display_type='STICK'
for name,start,end in clips:
    motion=bpy.data.actions.new(name);motion.use_fake_user=True;rig.animation_data.action=motion
    for frame in range(end-start+1):
        rig['launch_angle_deg']=pitch_at(name,frame/(end-start))
        rig.keyframe_insert(data_path='["launch_angle_deg"]',frame=frame+1)
rig.animation_data.action=act;S.frame_set(1);set_pose()
# Save source with its editable controls and drivers, without any external dependencies.
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'GoldenCouchCatapult.blend'))

if ITER>=4:
    # Duplicate evaluated rig and sample local bone matrices. No constraints or drivers
    # are required in the exported FBX. One bone weight per vertex remains exact.
    source=rig;export=rig.copy();export.data=rig.data.copy();S.collection.objects.link(export);export.name='GoldenCouchCatapult'
    export.animation_data_clear()
    source.animation_data.action=None;set_pose(0,0)
    idle_matrices={bn:source.pose.bones[bn].matrix.copy() for bn in bone_names}
    bpy.ops.object.select_all(action='DESELECT');export.select_set(True);bpy.context.view_layer.objects.active=export
    bpy.ops.object.mode_set(mode='EDIT')
    for bn in bone_names:export.data.edit_bones[bn].matrix=idle_matrices[bn]
    bpy.ops.object.mode_set(mode='OBJECT')
    for pbone in export.pose.bones:pbone.rotation_mode='QUATERNION'
    export_meshes=[]
    for o in list(S.objects):
        if o.type=='MESH' and o.parent==source:
            cp=o.copy();cp.data=o.data.copy();S.collection.objects.link(cp);cp.parent=export
            for v in cp.data.vertices:
                bn=cp.vertex_groups[v.groups[0].group].name
                v.co=idle_matrices[bn]@v.co
            for m in cp.modifiers:
                if m.type=='ARMATURE':m.object=export
            export_meshes.append(cp)
    bpy.ops.object.select_all(action='DESELECT')
    for o in export_meshes:o.select_set(True)
    bpy.context.view_layer.objects.active=export_meshes[0];bpy.ops.object.join()
    bpy.context.object.name='GCC_Mechanism';export_meshes=[bpy.context.object]
    # All clips share one take, with explicit frame ranges in Unity metadata.
    bake=bpy.data.actions.new('GoldenCouchCatapult_Take');export.animation_data_create();export.animation_data.action=bake
    source.animation_data.action=act
    for name,start,end in clips:
        for frame in range(start,end+1):
            S.frame_set(frame);bpy.context.view_layer.update()
            for bn in bone_names:
                if bn in ['Base','Yaw']:continue
                src=source.pose.bones[bn];dst=export.pose.bones[bn]
                dst.matrix_basis=export.data.bones[bn].matrix_local.inverted()@src.matrix.copy()
                dst.keyframe_insert('location',frame=frame);dst.keyframe_insert('rotation_quaternion',frame=frame)
    # Export yaw at its neutral rest; animation curves never claim it.
    S.frame_set(1);bpy.ops.object.select_all(action='DESELECT');export.select_set(True)
    for o in export_meshes:o.select_set(True)
    bpy.context.view_layer.objects.active=export
    bpy.ops.export_scene.fbx(filepath=str(OUT/'GoldenCouchCatapult.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,add_leaf_bones=False,bake_anim=True,bake_anim_use_all_bones=False,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,bake_anim_simplify_factor=.001,bake_anim_force_startend_keying=False,use_custom_props=False,mesh_smooth_type='FACE')
    tris=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in export_meshes)
    report={'iteration':ITER,'triangles':tris,'render_meshes':len(export_meshes),'bones':len(bone_names),'materials':7,'rigid_weights_per_vertex':1,'clips':[{'name':n,'first':a,'last':b,'seconds':(b-a)/30} for n,a,b in clips],'launch_range_deg':[-15,60],'direction_range_deg':'unrestricted','seat_centers_local':[[-1.77,-.18,.79],[-.59,-.18,.79],[.59,-.18,.79],[1.77,-.18,.79]]}
    (OUT/'Validation.json').write_text(json.dumps(report,indent=2))
    print('DELIVERY',json.dumps(report))
print('ITERATION_COMPLETE',ITER,flush=True)
