"""Change only mask positions/normals; preserve FBX IDs, clips and prefab edits."""
from pathlib import Path
import sys,json,hashlib,shutil,ast,array
import bpy
from mathutils import Vector
from mathutils.kdtree import KDTree
from io_scene_fbx import parse_fbx,encode_bin,data_types
sys.path.insert(0,str(Path(__file__).parent))
from character03_mask_fit import fit_mask
ROOT=Path(__file__).resolve().parents[2]
SRC=ROOT/'ArtSource/Characters/Character03Thief'
ASSET=ROOT/'Assets/_Project/Models/Thieves/Character03Thief'
OUT=ROOT/'Artifacts/Character03Thief/MaskFix';OUT.mkdir(parents=True,exist_ok=True)
# Reuse only the FBX serialization helpers, never run the old authoring script.
tree=ast.parse(Path(__file__).with_name('apply_character01_getaway_palette.py').read_text())
nodes=[n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name in {'child','encode'} or isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='type_methods' for t in n.targets)]
exec(compile(ast.Module(body=nodes,type_ignores=[]),'FBX helpers','exec'),globals())
def key(v):return tuple(round(float(x),5) for x in v)
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
protected={str(p.relative_to(ROOT)):digest(p) for folder in [ASSET,ROOT/'Assets/_Project/Prefabs/Enemies/Character03',ROOT/'Assets/_Project/Animations/Thieves/Character03'] for p in folder.rglob('*') if p.is_file() and p.suffix not in ['.fbx']}
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource/Characters/Character01Thief/Character01_Thief.blend'))
template=bpy.data.objects['Thief_FittedMask']
world_keys=set()
mask_points=[]
for v in template.data.vertices:
    p=v.co.copy();p.x*=1.30;p.y*=1.16;p.z-=.015;world_keys.add(key(p));mask_points.append(p)
mask_tree=KDTree(len(mask_points))
for i,p in enumerate(mask_points):mask_tree.insert(p,i)
mask_tree.balance()
def backup(p):
    target=OUT/'Before'/p.relative_to(ROOT)
    if target.exists():
        if '--refine' in sys.argv:
            assert (OUT/'Validation.json').exists(),'Validate initial correction before refinement'
            shutil.copy2(target,p)
            return
        assert digest(target)==digest(p),'Already repaired; preserve subsequent edits'
        return
    target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,target)
maps={};report={}
sources=[SRC/'Character03_Thief_Base.blend',SRC/'Character03_Thief.blend']+[SRC/'Armed'/f'Character03_Thief_{v}.blend' for v in ['Pistol','AssaultRifle','Shotgun']]
for path in sources:
    backup(path);bpy.ops.wm.open_mainfile(filepath=str(path));mapping={};count=0
    for obj in bpy.context.scene.objects:
        if obj.type!='MESH' or not (obj.name in ['Character03_Thief','Thief_FittedMask']):continue
        original=[tuple(v.co) for v in obj.data.vertices]
        changed=[]
        for v in obj.data.vertices:
            world=obj.matrix_world@v.co
            nearest=mask_tree.find(world)
            if nearest[2]>.00002:continue
            old=key(v.co);v.co=obj.matrix_world.inverted()@fit_mask(world,nearest[1]<462);changed.append((v.index,old));count+=1
        obj.data.update()
        for i,old in changed:mapping[old]=(tuple(obj.data.vertices[i].co),tuple(obj.data.vertices[i].normal))
        assert all(tuple(v.co)==original[v.index] for v in obj.data.vertices if v.index not in {i for i,_ in changed})
    assert count==924,(path,count)
    bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(path))
    if path.stem!='Character03_Thief_Base':maps[path.stem]=mapping
    report[path.stem]={'mask_vertices_changed':count,'all_other_vertices_preserved':True}
def stable(e):
    if e.id in [b'Vertices',b'Normals']:return (e.id,)
    return (e.id,tuple(bytes(p) if isinstance(p,array.array) else p for p in e.props),tuple(stable(c) for c in e.elems))
for path in ASSET.rglob('*.fbx'):
    backup(path);tree,version=parse_fbx.parse(str(path));before=stable(tree);mapping=maps[path.stem];count=0
    for geo in child(tree,b'Objects').elems:
        if geo.id!=b'Geometry' or geo.props[-1]!=b'Mesh':continue
        verts=child(geo,b'Vertices').props[0];old=[key(verts[i:i+3]) for i in range(0,len(verts),3)]
        hits={i:mapping[k] for i,k in enumerate(old) if k in mapping}
        if not hits:continue
        for i,(co,normal) in hits.items():
            for axis in range(3):verts[i*3+axis]=co[axis]
        count+=len(hits)
        layer=next(e for e in geo.elems if e.id==b'LayerElementNormal')
        normals=child(layer,b'Normals').props[0]
        ref=child(layer,b'ReferenceInformationType').props[0]
        indices=child(layer,b'NormalsIndex').props[0] if ref==b'IndexToDirect' else None
        for loop,index in enumerate(child(geo,b'PolygonVertexIndex').props[0]):
            index=index if index>=0 else -index-1
            if index not in hits:continue
            n=indices[loop] if indices is not None else loop
            for axis in range(3):normals[n*3+axis]=hits[index][1][axis]
    assert count==924,(path,count)
    encode_bin.write(str(path),encode(tree),version)
    check,_=parse_fbx.parse(str(path));assert stable(check)==before,'FBX non-geometry data changed'
    report[path.name]={'mask_vertices_changed':count,'rig_weights_clips_ids_uvs_preserved':True}
assert all(digest(ROOT/p)==h for p,h in protected.items()),'Protected asset changed'
(OUT/'Validation.json').write_text(json.dumps({'protected_assets_unchanged':True,'files':report},indent=2))
print('MASK_FIX_PASS',json.dumps(report))
