import bpy, json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root/'Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.fbx'))
result=[]
for o in bpy.data.objects:
    if o.type=='MESH':
        pts=[o.matrix_world@Vector(v) for v in o.bound_box]
        result.append(dict(name=o.name, min=[min(v[i] for v in pts) for i in range(3)],max=[max(v[i] for v in pts) for i in range(3)], materials=[m.name for m in o.data.materials if m]))
print('ROBOT_INSPECTION',json.dumps(result))
print('MATERIALS', [(m.name,list(m.diffuse_color)) for m in bpy.data.materials])
