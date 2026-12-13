import bpy,json
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(ROOT/'Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.fbx'))
for o in bpy.data.objects:
 if o.type=='ARMATURE':
  o.animation_data_clear()
  for b in o.pose.bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update()
prefixes=('Head','Face','Ear','Neck','Torso','Chest','Shoulder','UpperArm','Forearm','Hand','Elbow','Hover','Wrist','Palm','Finger','Thumb')
obs=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith(prefixes) and 'Weapon' not in o.name]
vs=[o.matrix_world@v.co for o in obs for v in o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.vertices]
lo=[min(v[i] for v in vs)*.5 for i in range(3)];hi=[max(v[i] for v in vs)*.5 for i in range(3)]
print('ROBOT_DIMENSIONS',lo,hi,'SIZE',[hi[i]-lo[i] for i in range(3)],flush=True)
