"""Append the validated saved decoration to depot_02; preserve every existing asset block."""
from pathlib import Path
import hashlib,json,re,shutil
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Temp/Depot02SurfaceConversion'
OUT=ROOT/'ArtSource/Depot02/SurfacePass'
assert (STAGE/'Logs/SurfaceBuild.txt').read_text().startswith('PASS:')
prefab=ROOT/'Assets/_Project/Prefabs/World/depot_02.prefab'
original=prefab.read_text()
assert 'm_Name: Depot02_SurfaceDetails\n' not in original,'Already installed; edit saved assets instead'
split=lambda t:re.split(r'(?=--- !u!)',t)
ident=lambda b:re.search(r'^--- !u!\d+ &(-?\d+)',b)[1]
blocks=split(original);byid={ident(b):b for b in blocks[1:]}
detailtext=(STAGE/'Assets/_Project/Prefabs/World/Depot02Details/Depot02SurfaceDetails.prefab').read_text().replace('m_Name: Depot02SurfaceDetails\n','m_Name: Depot02_SurfaceDetails\n')
source=split(detailtext)[1:]
# Stable, disjoint IDs for the appended serialized objects/components.
mapping={ident(b):str(int(hashlib.sha256(('depot02-surface-pass:'+ident(b)).encode()).hexdigest()[:15],16)) for b in source}
assert len(set(mapping.values()))==len(mapping) and not set(mapping.values())&set(byid)
source=[re.sub(r'(&|fileID: )(-?\d+)',lambda m:m[1]+mapping.get(m[2],m[2]),b) for b in source]
detailgo=ident(next(b for b in source if 'm_Name: Depot02_SurfaceDetails\n' in b))
dt=next(b for b in source if b.startswith('--- !u!4 ') and f'm_GameObject: {{fileID: {detailgo}}}' in b)
visualgo=ident(next(b for b in blocks[1:] if 'm_Name: Depot02_Visuals\n' in b))
vt=next(b for b in blocks[1:] if b.startswith('--- !u!4 ') and f'm_GameObject: {{fileID: {visualgo}}}' in b)
newvt=vt.replace('  m_Children:\n',f'  m_Children:\n  - {{fileID: {ident(dt)}}}\n',1)
source[source.index(dt)]=dt.replace('  m_Father: {fileID: 0}',f'  m_Father: {{fileID: {ident(vt)}}}')
result=blocks[0]+''.join(newvt if b==vt else b for b in blocks[1:])+''.join(source)
final=split(result);newids={ident(b) for b in final[1:]}
assert len(newids)==len(final)-1
assert all(b in final for b in blocks[1:] if b!=vt)
assert newvt.replace(f'  - {{fileID: {ident(dt)}}}\n','',1)==vt
for fileid in re.findall(r'\{fileID: (-?\d+)\}',result):
    assert fileid=='0' or fileid in newids,'Dangling local reference: '+fileid
for relative in ['Assets/_Project/Generated/Depot02/SurfacePass','Assets/_Project/Art/Environment/Depot02','Assets/_Project/Prefabs/World/Depot02Details']:
    src=STAGE/relative;dst=ROOT/relative
    assert not dst.exists(),'Refuse to overwrite existing assets: '+relative
    shutil.copytree(src,dst);shutil.copy2(str(src)+'.meta',str(dst)+'.meta')
(STAGE/'depot-before.prefab').write_text(original,newline='\n')
prefab.write_text(result,newline='\n')
# Validate the complete installed prefab in the isolated project next.
shutil.copy2(prefab,STAGE/prefab.relative_to(ROOT))
report=dict(preservedExistingSerializedBlocks=len(blocks)-1,addedSerializedBlocks=len(source),existingBlocksChanged=1,changedExistingBlock='Depot02_Visuals child list only',originalPrefabSha256=hashlib.sha256(original.encode()).hexdigest(),installedPrefabSha256=hashlib.sha256(result.encode()).hexdigest(),originalSourceModelUnchanged=True)
(OUT/'prefab-preservation.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
