from pathlib import Path
from collections import defaultdict, Counter
import bpy,json
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(ROOT/'Assets/ThirdParty/Hodaart/HodaartLowPolyCharacterCollection3/Models/Character 03/Character 03 T-Pose.fbx'))
body=next(o for o in bpy.context.scene.objects if o.type=='MESH');mesh=body.data
adj=defaultdict(set)
for e in mesh.edges:
 a,b=e.vertices;adj[a].add(b);adj[b].add(a)
seen=set();report=[]
for v in mesh.vertices:
 if v.index in seen:continue
 stack=[v.index];seen.add(v.index);part=[]
 while stack:
  i=stack.pop();part.append(i)
  for j in adj[i]-seen:seen.add(j);stack.append(j)
 points=[body.matrix_world@mesh.vertices[i].co for i in part]
 polys=[p for p in mesh.polygons if p.vertices[0] in set(part)]
 slots=Counter((int(mesh.uv_layers.active.data[p.loop_start].uv.x*16),int(mesh.uv_layers.active.data[p.loop_start].uv.y*16)) for p in polys)
 report.append({'size':len(part),'min':[min(p[k] for p in points) for k in range(3)],'max':[max(p[k] for p in points) for k in range(3)],'slots':str(slots)})
out=ROOT/'Artifacts/Character03Thief';out.mkdir(parents=True,exist_ok=True)
(out/'SourceParts.json').write_text(json.dumps(report,indent=2))
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource/Characters/Character01Thief/Character01_Thief.blend'))
print('ACCESSORIES',[(o.name,tuple(o.dimensions),[tuple(o.matrix_world@Vector(v)) for v in [o.bound_box[0],o.bound_box[6]]]) for o in bpy.context.scene.objects if o.type=='MESH' and o.name.startswith('Thief_')])
