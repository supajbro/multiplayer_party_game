"""Author an editable Blender action on an exact snapshot of the existing Unity rig.
No player model or materials are replaced. Export only calibrated bone rotations.
"""
import bpy, json, math
from pathlib import Path
from mathutils import Vector, Quaternion, Matrix, Euler

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtSource/Animations/BaseballBatTelegraph'
data=json.loads((OUT/'UnityRig.json').read_text())
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.fps=60
scene.frame_start=1;scene.frame_end=70
C=Matrix(((1,0,0),(0,0,-1),(0,1,0)))
def vec(d):return Vector((d['x'],d['y'],d['z']))
def quat(d):return Quaternion((d['w'],d['x'],d['y'],d['z']))
def bq(q):return (C@q.to_matrix()@C.inverted()).to_quaternion()
def uq(q):return (C.inverted()@q.to_matrix()@C).to_quaternion()
records={b['name']:b for b in data['bones']}
positions={n:C@vec(b['position']) for n,b in records.items()}
unity_ready={n:bq(quat(b['rotation'])) for n,b in records.items()}
armature=bpy.data.armatures.new('ExistingRobot_BatRig')
rig=bpy.data.objects.new('Robot_BatTelegraph_Rig',armature)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig;rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
for n in records:
    bone=armature.edit_bones.new(n);bone.head=positions[n]
    children=[x for x,b in records.items() if b['parent']==n]
    preferred=next((x for x in children if x.startswith('LowerArm') or x.startswith('Hand_') or x=='Head'),None)
    bone.tail=positions[preferred] if preferred else bone.head+Vector((0,0,.09))
    if (bone.tail-bone.head).length<.01:bone.tail=bone.head+Vector((0,0,.1))
for n,b in records.items():
    if b['parent'] in records:armature.edit_bones[n].parent=armature.edit_bones[b['parent']]
bpy.ops.object.mode_set(mode='OBJECT')
rest={b.name:b.matrix_local.to_quaternion() for b in armature.bones}
for b in rig.pose.bones:b.rotation_mode='QUATERNION'

for surface in data['surfaces']:
    mesh=bpy.data.meshes.new(surface['name'])
    vertices=[C@vec(v) for v in surface['vertices']]
    # Unity and Blender use opposite winding conventions.
    triangles=[tuple(reversed(surface['triangles'][i:i+3])) for i in range(0,len(surface['triangles']),3)]
    mesh.from_pydata(vertices,[],triangles);mesh.update()
    obj=bpy.data.objects.new(surface['name'],mesh);scene.collection.objects.link(obj)
    color=surface['color'];rgba=(color['r'],color['g'],color['b'],1)
    material=bpy.data.materials.new(surface['name']+'_Preview');material.diffuse_color=rgba
    obj.data.materials.append(material)
    if surface['bone']:
        obj.vertex_groups.new(name=surface['bone']).add(list(range(len(vertices))),1,'REPLACE')
        modifier=obj.modifiers.new('Existing rigid bone weights','ARMATURE');modifier.object=rig
    for p in mesh.polygons:p.use_smooth=True

dominant=data['hand'];support='Hand_R' if dominant=='Hand_L' else 'Hand_L'
side=dominant[-1];other=support[-1]
shoulder=vec(records['UpperArm_'+side]['position']).y
grip0=C@vec(data['grip']);forward0=(C@vec(data['batForward'])).normalized()
bat0=bq(quat(data['batRotation']))
socket=unity_ready[dominant].inverted()@bat0
offset0=grip0-positions[dominant]

def solve(side,target,hand_rotation):
    upper=rig.pose.bones['UpperArm_'+side];lower=rig.pose.bones['LowerArm_'+side];hand=rig.pose.bones['Hand_'+side]
    start=upper.head.copy();a=upper.length;b=lower.length
    delta=target-start;distance=max(abs(a-b)+.00001,min(delta.length,a+b-.00001));axis=delta.normalized()
    target=start+axis*distance
    sign=1 if positions[upper.name].x>0 else -1
    pole=Vector((sign*.45,.10,-.45));bend=(pole-axis*pole.dot(axis)).normalized()
    along=(a*a-b*b+distance*distance)/(2*distance)
    elbow=start+axis*along+bend*math.sqrt(max(0,a*a-along*along))
    torso_delta=rig.pose.bones['Torso'].matrix.to_quaternion()@rest['Torso'].inverted()
    for bone,head,tail in ((upper,start,elbow),(lower,elbow,target)):
        basis=torso_delta@rest[bone.name]
        rotation=(basis@Vector((0,1,0))).rotation_difference((tail-head).normalized())@basis
        bone.matrix=Matrix.Translation(head)@rotation.to_matrix().to_4x4()
        bpy.context.view_layer.update()
    hand.matrix=Matrix.Translation(target)@hand_rotation.to_matrix().to_4x4()
    bpy.context.view_layer.update()

# seconds, grip (Unity coordinates relative to shoulder height), bat direction,
# torso twist/lean. A deliberate one-handed warning frees the other hand to guard.
poses=[
    (0,(.46,-.20,.17),(.60,.55,.58),0,0),
    (.16,(.50,.04,.07),(.65,.70,-.30),20,-5),
    (.32,(.42,.10,-.15),(.42,.84,-.35),40,-10),
    (.58,(.43,.11,-.15),(.42,.84,-.35),42,-11),
    (.60,(.42,.10,-.14),(.42,.84,-.35),40,-10),
    (.66,(.30,.02,.16),(.34,.53,.78),12,-1),
    (.70,(.12,-.13,.34),(0,.06,1),-30,12),
    (.76,(-.10,-.13,.40),(-.96,.1,.25),-60,18),
    (.81,(-.04,-.13,.43),(-.88,.18,.40),-54,16),
    (.88,(.08,-.16,.43),(-.60,.30,.60),-43,10),
    (.96,(.22,-.18,.33),(.30,.45,.84),-25,5),
    (1.04,(.46,-.20,.17),(.60,.55,.58),-10,2),
    (1.15,(.46,-.20,.17),(.60,.55,.58),0,0),
]
rig.animation_data_create();action=bpy.data.actions.new('Bat_Swing_Telegraph');rig.animation_data.action=action;action.use_fake_user=True
previous_key={}
for seconds,grip,direction,yaw,lean in poses:
    for bone in rig.pose.bones:bone.matrix_basis=Matrix.Identity(4)
    bpy.context.view_layer.update()
    if grip is not None:
        delta=Euler((math.radians(lean),0,math.radians(yaw)),'XYZ').to_quaternion()
        torso=rig.pose.bones['Torso'];torso.matrix=Matrix.Translation(positions['Torso'])@(delta@rest['Torso']).to_matrix().to_4x4()
        bpy.context.view_layer.update()
        head=rig.pose.bones['Head'];counter=Euler((math.radians(-lean*.45),0,math.radians(-yaw*.75)),'XYZ').to_quaternion()
        head.matrix=Matrix.Translation(head.head)@(delta@counter@rest['Head']).to_matrix().to_4x4()
        desired_direction=(C@Vector(direction)).normalized()
        desired_bat=forward0.rotation_difference(desired_direction)@bat0
        desired_hand=desired_bat@socket.inverted()
        blender_hand=desired_hand@unity_ready[dominant].inverted()@rest[dominant]
        offset=(desired_hand@unity_ready[dominant].inverted())@offset0
        target=C@Vector((grip[0],shoulder+grip[1],grip[2]))-offset
        solve(side,target,blender_hand)
        guard=positions['Torso']+delta@(C@Vector((-.40,shoulder-.20,.22))-positions['Torso'])
        guard_rotation=delta@rest[support]
        solve(other,guard,guard_rotation)
    for bone in rig.pose.bones:
        if bone.name in previous_key and bone.rotation_quaternion.dot(previous_key[bone.name])<0:bone.rotation_quaternion.negate()
        previous_key[bone.name]=bone.rotation_quaternion.copy()
        bone.keyframe_insert(data_path='rotation_quaternion',frame=1+seconds*60,group=bone.name)

curves=[]
if hasattr(action,'fcurves'):curves=list(action.fcurves)
else:
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:curves.extend(bag.fcurves)
for curve in curves:
    for key in curve.keyframe_points:
        key.handle_left_type='AUTO_CLAMPED';key.handle_right_type='AUTO_CLAMPED'

# Calibrated world deltas preserve the Unity rig's original local axes and paths.
samples=[];previous={}
for frame in range(70):
    scene.frame_set(frame+1);rotations={}
    mapped={n:rig.pose.bones[n].matrix.to_quaternion()@rest[n].inverted()@unity_ready[n] for n in records}
    for n,b in records.items():
        parent=mapped[b['parent']] if b['parent'] in mapped else bq(quat(b['parentRotation']))
        local=uq(parent.inverted()@mapped[n])
        if n in previous and local.dot(previous[n])<0:local.negate()
        previous[n]=local.copy();rotations[n]={'x':local.x,'y':local.y,'z':local.z,'w':local.w}
    hand=rig.pose.bones[dominant];hand_delta=hand.matrix.to_quaternion()@rest[dominant].inverted()
    grip=C.inverted()@(hand.head+hand_delta@offset0);direction=C.inverted()@(hand_delta@forward0)
    samples.append({'time':frame/60,'grip':dict(zip('xyz',grip)),'forward':dict(zip('xyz',direction)),
                    'rotations':[{'name':n,'rotation':rotations[n]} for n in records]})
(OUT/'BlenderAnimation.json').write_text(json.dumps({'duration':1.15,'windupEnd':.60,'activeStart':.66,'impact':.70,'activeEnd':.76,'samples':samples}))
scene.timeline_markers.new('ANTICIPATION',frame=10);scene.timeline_markers.new('WARNING HOLD',frame=20)
scene.timeline_markers.new('STRIKE - DAMAGE START',frame=41);scene.timeline_markers.new('CONTACT',frame=43)
scene.timeline_markers.new('DAMAGE END',frame=47);scene.timeline_markers.new('RECOVER',frame=54)
rig['Unity_export']='BlenderAnimation.json, imported onto existing Bat_Swing.anim GUID'
rig['Timing']='0-.32 coil; .32-.60 warning hold; .60-.76 strike; .76-1.15 follow-through/recovery'

scene.render.engine='BLENDER_WORKBENCH';scene.render.resolution_x=800;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.display.shading.light='STUDIO';scene.display.shading.color_type='MATERIAL';scene.display.shading.show_shadows=True
scene.display.shading.show_cavity=True;scene.display.shading.background_type='WORLD'
scene.world=bpy.data.worlds.new('Review world');scene.world.color=(.055,.065,.08)
camera_data=bpy.data.cameras.new('Animation review');camera=bpy.data.objects.new('Animation review',camera_data);scene.collection.objects.link(camera)
camera.location=(3,-6,3);look=Vector((0,0,1.35));camera.rotation_euler=(look-camera.location).to_track_quat('-Z','Y').to_euler();camera_data.type='ORTHO';camera_data.ortho_scale=2.8;scene.camera=camera
scene.frame_set(20)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'BaseballBat_Telegraph.blend'))
for seconds,label in ((0,'Ready'),(.32,'Windup'),(.58,'Warning'),(.70,'Strike'),(.76,'FollowThrough'),(1.15,'Recovered')):
    scene.frame_set(round(seconds*60)+1);scene.render.filepath=str(OUT/(label+'.png'));bpy.ops.render.render(write_still=True)
print('AUTHORED Blender action and 70 calibrated samples; hand',dominant)
