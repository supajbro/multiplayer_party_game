import bpy,json
from mathutils import Vector
from pathlib import Path
root=Path.cwd()
for path in ['Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.blend','ArtSource/Weapons/CG_GrappleGun.blend']:
 bpy.ops.wm.open_mainfile(filepath=str(root/path))
 print('FILE',path)
 for o in bpy.context.scene.objects:
  if o.type=='ARMATURE': print('RIG',o.name,[(b.name,tuple(round(v,3) for v in b.head_local),tuple(round(v,3) for v in b.tail_local)) for b in o.data.bones])
  if o.type=='MESH' and (path.endswith('CG_GrappleGun.blend') or o.name in ['Head','Torso','FaceDisplay']):
   vs=[o.matrix_world@Vector(c) for c in o.bound_box];print('MESH',o.name,'BOUNDS',[(round(min(v[i] for v in vs),3),round(max(v[i] for v in vs),3)) for i in range(3)],'MATS',[m.name for m in o.data.materials])
