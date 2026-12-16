import bpy,json
from mathutils import Vector
from pathlib import Path
root=Path.cwd()
report={}
for rel in ['ArtSource/Weapons/RocketLauncher.blend','ArtSource/Vehicles/ArmedHoverboard/ArmedHoverboard.blend','Assets/_Project/Models/robot_01.blend']:
 bpy.ops.wm.open_mainfile(filepath=str(root/rel))
 obs=[]
 for o in bpy.data.objects:
  if o.type=='MESH':
   pts=[o.matrix_world@Vector(c) for c in o.bound_box]
   obs.append({'name':o.name,'size':list(o.dimensions),'min':[min(p[i] for p in pts) for i in range(3)],'max':[max(p[i] for p in pts) for i in range(3)],'materials':[m.name for m in o.data.materials if m]})
 report[rel]={'objects':obs,'materials':{m.name:list(m.diffuse_color) for m in bpy.data.materials}}
(root/'ArtSource/Vehicles/RocketThiefTank/source_inspection.json').write_text(json.dumps(report,indent=2))
