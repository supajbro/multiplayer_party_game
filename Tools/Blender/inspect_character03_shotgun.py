from pathlib import Path
import bpy,json
ROOT=Path(__file__).resolve().parents[2]
report={}
for num in ['01','03']:
 bpy.ops.wm.open_mainfile(filepath=str(ROOT/f'ArtSource/Characters/Character{num}Thief/Armed/Character{num}_Thief_Shotgun.blend'))
 rig=bpy.data.objects[f'Character{num}_Thief_Rig']
 rig.animation_data.action=bpy.data.actions['Thief_Idle'];rig.animation_data.action_slot=bpy.data.actions['Thief_Idle'].slots[0];bpy.context.scene.frame_set(12)
 data={'rig':list(map(list,rig.matrix_world)),'bones':{},'weapons':[]}
 for b in rig.pose.bones:
  if 'Hand' in b.name or 'weapon' in b.name.lower():
   data['bones'][b.name]={'parent':b.parent.name if b.parent else '', 'rest':list(b.bone.head_local),'pose':list(b.head),'matrix':list(map(list,b.matrix))}
 for o in bpy.context.scene.objects:
  if o.type!='MESH' or not o.name.startswith('Weapon'):continue
  ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get());mesh=ev.to_mesh();points=[o.matrix_world@v.co for v in mesh.vertices]
  data['weapons'].append({'name':o.name,'parent':o.parent.name if o.parent else '', 'groups':[g.name for g in o.vertex_groups],'center':[sum(p[i] for p in points)/len(points) for i in range(3)],'matrix':list(map(list,o.matrix_world))});ev.to_mesh_clear()
 report[num]=data
(ROOT/'Artifacts/Character03Shotgun/SourceInspection.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report))
