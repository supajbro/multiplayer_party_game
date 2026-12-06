"""Synchronize current depot dependencies into the cached, isolated batch project."""
from pathlib import Path
import re, shutil, hashlib, json, sys

ROOT = Path(__file__).resolve().parents[1]
STAGE = ROOT / 'Temp/Depot02SurfaceConversion'
OUT = ROOT / 'Artifacts/Depot02Lighting'
OUT.mkdir(parents=True, exist_ok=True)
guid_paths = {}
for p in (ROOT/'Assets').rglob('*.meta'):
    m = re.search(r'^guid: ([a-f0-9]{32})', p.read_text(errors='ignore'), re.M)
    if m: guid_paths[m[1]] = Path(str(p)[:-5])
seen = set()
def copy(p):
    if p in seen or not p.is_file(): return
    seen.add(p)
    d = STAGE/p.relative_to(ROOT)
    d.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(p,d)
    meta = Path(str(p)+'.meta')
    if meta.is_file(): shutil.copy2(meta,str(d)+'.meta')
    for f in (p,meta):
        if f.is_file() and f.suffix in ('.prefab','.unity','.asset','.mat','.controller','.anim','.meta'):
            for g in re.findall(r'guid: ([a-f0-9]{32})', f.read_text(errors='ignore')):
                if g in guid_paths: copy(guid_paths[g])
if '--resources-only' in sys.argv:
    for name in ('UI/UIButtonAudioSettings.asset','World/UphillExitRestriction.asset'):
        copy(ROOT/'Assets/_Project/Resources'/name)
else:
    for p in (ROOT/'Assets').rglob('*'):
        if p.is_file() and p.suffix in ('.cs','.asmdef','.asmref','.dll','.rsp','.shader','.hlsl','.cginc'):
            if '/_Project/Scripts/Editor/' not in p.as_posix() and '/_Project/Tests/' not in p.as_posix(): copy(p)
    copy(ROOT/'Assets/_Project/Prefabs/World/depot_02.prefab')
    copy(ROOT/'Assets/_Project/Settings/Regions/Region_Suburbs.asset')
    for n in ('ProjectVersion.txt','ProjectSettings.asset','TagManager.asset','GraphicsSettings.asset','QualitySettings.asset'):
        copy(ROOT/'ProjectSettings'/n)
    shutil.copy2(ROOT/'Tools/Unity/AuthorDepot02Lighting.cs',STAGE/'Assets/Editor/AuthorDepot02Lighting.cs')
    # Record hashes for guarded installation, preserving ongoing project work.
    manifest = {str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest()
                for p in seen if p.suffix in ('.prefab','.mat','.asset','.cs')}
    if '--capture-sync' not in sys.argv:
        (OUT/'source-hashes.json').write_text(json.dumps(manifest,indent=2))
print(f'Synchronized {len(seen)} current dependencies into {STAGE}')
