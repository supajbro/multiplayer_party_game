import bpy, json
from pathlib import Path
root=Path(__file__).resolve().parents[2]
bpy.ops.wm.open_mainfile(filepath=str(root/'Assets/_Project/Models/CouchGuy/CouchGuy_Redesigned.blend'))
rig=bpy.data.objects['CouchGuy_Rig']
print('RIG',rig.matrix_world, 'ACTIONS',[(a.name,list(a.frame_range)) for a in bpy.data.actions][:12])
for n in ('Torso','Head','UpperArm_R','LowerArm_R','Hand_R','UpperArm_L','LowerArm_L','Hand_L'):
    b=rig.data.bones[n];print('BONE',n,list(b.head_local),list(b.tail_local),b.length)
print('ROOTS',[(o.name,o.type,list(o.location),list(o.scale)) for o in bpy.data.objects if o.parent is None])
bpy.ops.wm.open_mainfile(filepath=str(root/'ArtSource/Weapons/CG_BaseballBat.blend'))
print('BAT',[(o.name,o.type,list(o.dimensions),list(o.location),o.parent.name if o.parent else None) for o in bpy.data.objects][:25])
