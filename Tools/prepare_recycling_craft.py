"""Sync only the current depot's asset dependencies and dedicated sign authoring inputs."""
from pathlib import Path
import re, shutil, hashlib, json, sys
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'Temp/Depot02SurfaceConversion'
OUT=ROOT/'Artifacts/RecyclingGuidance/Crafted';OUT.mkdir(parents=True,exist_ok=True)
mapping={}
for p in (ROOT/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: ([a-f0-9]{32})',p.read_text(errors='ignore'),re.M)
    if m:mapping[m[1]]=Path(str(p)[:-5])
seen=set()
def copy(p):
    if p in seen or not p.is_file():return
    seen.add(p);dst=STAGE/p.relative_to(ROOT);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,dst)
    meta=Path(str(p)+'.meta')
    if meta.exists():shutil.copy2(meta,str(dst)+'.meta')
    for f in [p,meta]:
        if f.exists() and f.suffix in ['.prefab','.asset','.mat','.meta','.controller','.anim']:
            for guid in re.findall(r'guid: ([a-f0-9]{32})',f.read_text(errors='ignore')):
                if guid in mapping:copy(mapping[guid])
if '--initial' in sys.argv:
    copy(ROOT/'Assets/_Project/Prefabs/World/depot_02.prefab')
    copy(ROOT/'Assets/TextMesh Pro/Resources/TMP Settings.asset')
    for name in ['ProjectSettings/GraphicsSettings.asset','ProjectSettings/QualitySettings.asset']:copy(ROOT/name)
    guarded=[ROOT/'Assets/_Project/Prefabs/World/depot_02.prefab',ROOT/'Assets/_Project/Prefabs/Props/RecyclingBin.prefab']
    (OUT/'protected-hashes.json').write_text(json.dumps({str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for p in guarded},indent=2))
for p in (ROOT/'Assets/_Project/Art/Environment/Depot02/RecyclingSign').glob('*.png'):copy(p)
for name in ['RecyclingSignCraft.cs']:shutil.copy2(ROOT/'Tools/Unity'/name,STAGE/'Assets/Editor'/name)
data=json.loads((ROOT/'ArtSource/Depot02/RecyclingSign/meshes.json').read_text())
for part in data['parts']:
    for field,axes in [('vertices','xyz'),('normals','xyz'),('uv','xy')]:
        part[field]=[dict(zip(axes,v)) for v in part[field]]
(STAGE/'recycling-sign.json').write_text(json.dumps(data))
print('Synced',len(seen),'relevant dependencies')
