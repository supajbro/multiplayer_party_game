"""Spread the opaque leaf blades over the front of each shrub; no extra geometry."""
from pathlib import Path
import bpy, json
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtSource/Houses/QueenslanderConcept'
bpy.ops.wm.open_mainfile(filepath=str(OUT/'QueenslanderConcept_Concept.blend'),load_ui=False)
mesh=bpy.data.objects['QL_Concept_L0'].data
neighbors=[set() for _ in mesh.vertices]
for edge in mesh.edges:
    a,b=edge.vertices;neighbors[a].add(b);neighbors[b].add(a)
seen=set();count=0
for index in range(len(neighbors)):
    if index in seen:continue
    pending=[index];component=[];seen.add(index)
    while pending:
        v=pending.pop();component.append(v)
        for n in neighbors[v]-seen:seen.add(n);pending.append(n)
    if len(component)!=8:continue
    if max(mesh.vertices[v].co.x for v in component)-min(mesh.vertices[v].co.x for v in component)>.5:continue
    center=sum((mesh.vertices[v].co for v in component),Vector())/8
    if not (-5.5<center.y<-4.1 and center.z<1.4):continue
    shift=(center.y+4.82)*.5
    for v in component:mesh.vertices[v].co.y+=shift
    count+=1
assert count==360, count
mesh.update()
for obj in bpy.data.objects:
    obj.hide_set(False);obj.hide_render=False;obj.select_set(obj.type in {'MESH','EMPTY'})
bpy.ops.export_scene.fbx(filepath=str(OUT/'QueenslanderConcept_Concept.fbx'),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
for i in range(4):
    o=bpy.data.objects['QL_Concept_L'+str(i)];o.hide_set(i>0);o.hide_render=i>0
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'QueenslanderConcept_Concept.blend'))
p=OUT/'QueenslanderConcept_Concept.json';report=json.loads(p.read_text());report['foliageBladesRefined']=count;p.write_text(json.dumps(report,indent=2))
print('Refined',count,'opaque leaf blades; geometry and material budgets unchanged.')
