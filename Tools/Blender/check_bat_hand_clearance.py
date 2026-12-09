import bpy, json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
root=Path(__file__).resolve().parents[2]
bpy.ops.wm.open_mainfile(filepath=str(root/'ArtSource/Animations/BaseballBatTelegraph/BaseballBat_Telegraph.blend'))
scene=bpy.context.scene
bodies=[o for o in bpy.data.objects if o.type=='MESH' and o.name in ('Torso_0','Head_0','ChestPanel_0')]
hands=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith(('Hand_L_','Hand_R_'))]
assert len(bodies)==3 and len(hands)>=2, 'Expected the real robot torso/head/chest and both hand meshes'
rows=[]
def geometry(obj,deps):
    evaluated=obj.evaluated_get(deps);mesh=evaluated.to_mesh()
    vertices=[evaluated.matrix_world@v.co for v in mesh.vertices]
    polygons=[tuple(p.vertices) for p in mesh.polygons]
    used=sorted(set(i for p in polygons for i in p))
    evaluated.to_mesh_clear()
    return vertices,polygons,used
for frame in range(1,71):
    scene.frame_set(frame);deps=bpy.context.evaluated_depsgraph_get()
    body_data=[]
    for body in bodies:
        vertices,polygons,used=geometry(body,deps);tree=BVHTree.FromPolygons(vertices,polygons)
        center=sum((vertices[i] for i in used),Vector())/len(used)
        p,n,_,_=tree.find_nearest(center);orientation=-1 if (center-p).dot(n)>0 else 1
        body_data.append((body.name,tree,orientation))
    for hand in hands:
        vertices,polygons,used=geometry(hand,deps);hand_tree=BVHTree.FromPolygons(vertices,polygons)
        for name,tree,orientation in body_data:
            minimum=100
            for i in used:
                p,n,_,distance=tree.find_nearest(vertices[i])
                signed=distance if (vertices[i]-p).dot(n)*orientation>=0 else -distance
                minimum=min(minimum,signed)
            overlaps=len(hand_tree.overlap(tree))
            if minimum<-.001 or overlaps:
                rows.append(dict(time=(frame-1)/60,hand=hand.name,body=name,clearance=minimum,overlaps=overlaps))
output=root/'Artifacts/BatTelegraph/HandClearance.json'
output.write_text(json.dumps({'bodyMeshes':[o.name for o in bodies],'handMeshes':[o.name for o in hands],'violations':rows},indent=2))
print('CLEARANCE',len(rows),'violations',rows[:12])
