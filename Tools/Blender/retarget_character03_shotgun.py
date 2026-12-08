"""Bake Character01 shotgun motion into Character03's actual bone rest axes.

Explicit offline repair: preserves names, bind rig, mask geometry and GUIDs.
The support arm is solved to the original shotgun grip in weapon space.
"""
from pathlib import Path
import bpy, math, json, shutil, hashlib
from mathutils import Vector,Matrix,Quaternion
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Artifacts/Character03Shotgun';OUT.mkdir(parents=True,exist_ok=True)
source=ROOT/'ArtSource/Characters/Character03Thief/Armed/Character03_Thief_Shotgun.blend'
fbx=ROOT/'Assets/_Project/Models/Thieves/Character03Thief/Armed/Character03_Thief_Shotgun.fbx'
for p in [source,fbx]:
 dest=OUT/'Before'/p.name;dest.parent.mkdir(exist_ok=True)
 if not dest.exists():shutil.copy2(p,dest)
meta=Path(str(fbx)+'.meta');meta_hash=hashlib.sha256(meta.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource/Characters/Character01Thief/Armed/Character01_Thief_Shotgun.blend'))
old=bpy.data.objects['Character01_Thief_Rig'];old_world=old.matrix_world.copy()
old_rest={b.name:b.matrix_local.copy() for b in old.data.bones}
motions={}
for a in bpy.data.actions:
 old.animation_data.action=a;old.animation_data.action_slot=a.slots[0]
 frames={}
 for frame in range(int(a.frame_range[0]),int(a.frame_range[1])+1):
  bpy.context.scene.frame_set(frame);frames[frame]={b.name:b.matrix.copy() for b in old.pose.bones}
 motions[a.name]=frames
weapon=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.name=='Weapon_Shotgun')
weapon_points=[weapon.matrix_world@v.co for v in weapon.data.vertices]
bpy.ops.wm.open_mainfile(filepath=str(source))
rig=bpy.data.objects['Character03_Thief_Rig'];body=bpy.data.objects['Character03_Thief'];weapon=bpy.data.objects['Weapon_Shotgun']
body_hash=hashlib.sha256(repr([tuple(v.co) for v in body.data.vertices]).encode()).hexdigest()
rest={b.name:b.matrix_local.copy() for b in rig.data.bones}
bone_order=sorted(rig.pose.bones,key=lambda b:len(b.parent_recursive))
transport=rig.matrix_world@rest['weapon_socket']@old_rest['weapon_socket'].inverted()@old_world.inverted()
assert len(weapon_points)==len(weapon.data.vertices)
for v,p in zip(weapon.data.vertices,weapon_points):v.co=weapon.matrix_world.inverted()@transport@p
weapon.data.update()
for a in list(bpy.data.actions):bpy.data.actions.remove(a)
rig.animation_data_create()

def solve_arm(side,target,rotation):
 upper=rig.pose.bones['mixamorig:'+side+'Arm'];lower=rig.pose.bones['mixamorig:'+side+'ForeArm'];hand=rig.pose.bones['mixamorig:'+side+'Hand']
 shoulder=upper.head.copy();l1=(lower.head-shoulder).length;l2=(hand.head-lower.head).length
 delta=target-shoulder;length=min(delta.length,l1+l2-.001);axis=delta.normalized()
 along=(l1*l1-l2*l2+length*length)/(2*length)
 # Bend in front of the broad torso, so sleeves/forearms cannot fold inside it.
 pole=Vector((.4 if side=='Left' else -.4,-.7,1));bend=(pole-axis*pole.dot(axis)).normalized()
 elbow=shoulder+axis*along+bend*math.sqrt(max(0,l1*l1-along*along))
 wrist=shoulder+axis*length
 for bone,head,tail in [(upper,shoulder,elbow),(lower,elbow,wrist)]:
  current=bone.matrix.to_quaternion();direction=current@Vector((0,1,0));turn=direction.rotation_difference((tail-head).normalized())
  bone.matrix=Matrix.Translation(head)@(turn@current).to_matrix().to_4x4();bpy.context.view_layer.update()
 hand.matrix=Matrix.Translation(wrist)@rotation.to_matrix().to_4x4();bpy.context.view_layer.update()
 error=(hand.head-target).length
 return error

report={};expected=[]
for name,frames in motions.items():
 action=bpy.data.actions.new(name);action.use_fake_user=True;rig.animation_data.action=action;max_error=0
 for frame,pose in frames.items():
  bpy.context.scene.frame_set(frame)
  for bone in bone_order:
   bone.rotation_mode='QUATERNION';bone.matrix_basis.identity()
  bpy.context.view_layer.update()
  for bone in bone_order:
   if bone.name not in pose or not bone.name.startswith('mixamorig:'):continue
   old_pose=pose[bone.name];old_bind=old_rest[bone.name];target_bind=rest[bone.name]
   if bone.parent:
    position=bone.parent.matrix@rest[bone.parent.name].inverted()@target_bind.translation
   else:position=target_bind.translation+(old_pose.translation-old_bind.translation)
   rotation=old_pose.to_quaternion()@old_bind.to_quaternion().inverted()@target_bind.to_quaternion()
   bone.matrix=Matrix.Translation(position)@rotation.to_matrix().to_4x4();bpy.context.view_layer.update()
  # Bake both wrists for this body's arm lengths and bone roll. Keep the gun's
  # world orientation from the working Character01 shotgun animation.
  chest_delta=(rest['mixamorig:LeftArm'].translation+rest['mixamorig:RightArm'].translation-old_rest['mixamorig:LeftArm'].translation-old_rest['mixamorig:RightArm'].translation)*.5+Vector((-.075,.025,.080))
  right_target=pose['mixamorig:RightHand'].translation+chest_delta
  right_rotation=pose['mixamorig:RightHand'].to_quaternion()@old_rest['mixamorig:RightHand'].to_quaternion().inverted()@rest['mixamorig:RightHand'].to_quaternion()
  if name in ['Thief_Idle','Thief_Walk','Thief_Shoot']:
   reference=motions['Thief_Idle'][1]
   fore_local=reference['weapon_socket'].inverted()@reference['mixamorig:LeftHand'].translation+Vector((.170,-.080,0))
   fore_target=right_target+(pose['weapon_socket'].translation-pose['mixamorig:RightHand'].translation)+pose['weapon_socket'].to_quaternion()@fore_local
   # Translate the weapon as a unit when recoil approaches either arm's reach.
   # Both grip offsets stay fixed; no stretching or hand separation is allowed.
   shift=Vector((0,0,0))
   for iteration in range(16):
    for side,target in [('Right',right_target),('Left',fore_target)]:
     upper=rig.pose.bones['mixamorig:'+side+'Arm'];lower=rig.pose.bones['mixamorig:'+side+'ForeArm'];hand=rig.pose.bones['mixamorig:'+side+'Hand']
     reach=(lower.head-upper.head).length+(hand.head-lower.head).length-.006
     delta=target+shift-upper.head
     if delta.length>reach:shift-=delta.normalized()*(delta.length-reach)
   right_target+=shift
   # Clamp the recoil wrist to this rig's reach; the weapon socket follows the
   # actual wrist, so the rear grip cannot drift when the arm reaches its limit.
   solve_arm('Right',right_target,right_rotation)
  right_actual=rig.pose.bones['mixamorig:RightHand'].head
  socket_position=right_actual+(pose['weapon_socket'].translation-pose['mixamorig:RightHand'].translation)
  rig.pose.bones['weapon_socket'].matrix=Matrix.Translation(socket_position)@pose['weapon_socket'].to_quaternion().to_matrix().to_4x4()
  bpy.context.view_layer.update()
  # Keep the left wrist registered to the pump, including recoil/pump travel.
  # The frustration/death clips intentionally release the supporting hand.
  if name in ['Thief_Idle','Thief_Walk','Thief_Shoot']:
   socket=rig.pose.bones['weapon_socket'].matrix.copy()
   reference=motions['Thief_Idle'][1]
   target=socket@reference['weapon_socket'].inverted()@reference['mixamorig:LeftHand'].translation
   target-=socket.to_3x3().col[1].normalized()*.080
   target+=socket.to_3x3().col[0].normalized()*.170
   # Place the support palm across the underside of the fore-end. This body's
   # wide torso requires a side grip, rather than both wrists crossing its chest.
   palm_x=Vector((-1,0,.15)).normalized();palm_y=Vector((0,1,0));palm_z=palm_x.cross(palm_y)
   palm_turn=Matrix((palm_x,palm_y,palm_z)).transposed().to_quaternion()
   rot=socket.to_quaternion()@reference['weapon_socket'].to_quaternion().inverted()@palm_turn@rest['mixamorig:LeftHand'].to_quaternion()
   max_error=max(max_error,solve_arm('Left',target,rot))
   for finger in rig.pose.bones:
    if finger.name.startswith('mixamorig:LeftHand') and finger.name!='mixamorig:LeftHand':finger.matrix_basis.identity()
   bpy.context.view_layer.update()
  for bone in rig.pose.bones:
   bone.keyframe_insert('location',frame=frame);bone.keyframe_insert('rotation_quaternion',frame=frame);bone.keyframe_insert('scale',frame=frame)
  if name in ['Thief_Idle','Thief_Walk','Thief_Shoot']:
   socket=rig.pose.bones['weapon_socket'].matrix
   left=rig.pose.bones['mixamorig:LeftHand'].matrix;right=rig.pose.bones['mixamorig:RightHand'].matrix
   expected.append({'state':name.replace('Thief_',''),'frame':frame,'left':list(socket.inverted()@left.translation),'right':list(socket.inverted()@right.translation),'leftAngle':abs((socket.to_quaternion().inverted()@left.to_quaternion()).w),'rightAngle':abs((socket.to_quaternion().inverted()@right.to_quaternion()).w)})
 report[name]={'frames':len(frames),'maximum_support_wrist_error_m':max_error}
 assert max_error<.002,(name,max_error)
assert hashlib.sha256(repr([tuple(v.co) for v in body.data.vertices]).encode()).hexdigest()==body_hash
rig.animation_data.action=None
for b in rig.pose.bones:b.matrix_basis.identity()
bpy.context.view_layer.update();bpy.context.scene.render.fps=30;bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(source))
bpy.ops.object.select_all(action='DESELECT')
for obj in [rig,body,weapon]:obj.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'ARMATURE','MESH','EMPTY'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,path_mode='AUTO')
assert hashlib.sha256(meta.read_bytes()).hexdigest()==meta_hash
(OUT/'RetargetValidation.json').write_text(json.dumps({'body_and_mask_geometry_preserved':True,'metadata_preserved':True,'actions':report,'grip_samples':expected},indent=2))
print('SHOTGUN_RETARGET_PASS',json.dumps(report))
