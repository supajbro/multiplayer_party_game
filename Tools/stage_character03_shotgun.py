"""Isolate current shotgun prefab and runtime code for explicit headless migration."""
from pathlib import Path
import json,re,shutil,hashlib
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Artifacts/Character03Shotgun';STAGE=OUT/'BatchProject'
for name in ['Assets/Editor','Packages','ProjectSettings']:(STAGE/name).mkdir(parents=True,exist_ok=True)
index={}
for meta in (ROOT/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: (\w+)',meta.read_text(errors='ignore'),re.M)
    if m:index[m[1]]=Path(str(meta)[:-5])
seen=set()
def copy(p,dependencies=True):
    if p in seen or not p.is_file():return
    seen.add(p);dest=STAGE/p.relative_to(ROOT);dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,dest)
    meta=Path(str(p)+'.meta');text=''
    if meta.exists():shutil.copy2(meta,str(dest)+'.meta');text=meta.read_text(errors='ignore')
    if not dependencies:return
    if p.suffix.lower() in ['.prefab','.asset','.mat','.controller','.overridecontroller','.anim']:text+=p.read_text(errors='ignore')
    for guid in re.findall(r'guid: ([a-f0-9]{32})',text):
        if guid in index and index[guid].suffix!='.cs':copy(index[guid])
copy(ROOT/'Assets/_Project/Prefabs/Enemies/Thief_Shotgun.prefab')
copy(ROOT/'Assets/_Project/Models/Thieves/Character03Thief/Armed/Character03_Thief_Shotgun.fbx')
copy(ROOT/'Assets/_Project/Animations/Thieves/Character03/Character03_Thief_Shotgun.overrideController')
for folder in ['Assets/_Project/Scripts','Assets/ThirdParty/FishySteamworks','Assets/CaptureAndPromote/Runtime']:
    for p in (ROOT/folder).rglob('*'):
        if p.is_file() and 'Editor' not in p.relative_to(ROOT/folder).parts and p.suffix in ['.cs','.asmdef','.dll']:copy(p,False)
for name in ['ProjectVersion.txt','TagManager.asset']:shutil.copy2(ROOT/'ProjectSettings'/name,STAGE/'ProjectSettings'/name)
shutil.copy2(ROOT/'Tools/Unity/UseCharacter03Shotgun.cs',STAGE/'Assets/Editor/UseCharacter03Shotgun.cs')
cache={}
for p in list((ROOT/'Library/PackageCache').glob('*/package.json'))+list((ROOT/'Packages').glob('*/package.json')):
    data=json.loads(p.read_text(encoding='utf-8'));cache[data['name']]=(p.parent,data)
deps={}
def package(n,v):
    if n in deps:return
    if n in cache:
        p,data=cache[n];deps[n]='file:'+p.as_posix()
        for c,cv in data.get('dependencies',{}).items():package(c,cv)
    else:deps[n]=v
for n,v in json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'].items():
    if n not in ['com.unity.collab-proxy','com.unity.ide.rider','com.unity.ide.visualstudio','com.unity.multiplayer.center']:package(n,v)
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
before=OUT/'Before';before.mkdir(exist_ok=True)
prefab=ROOT/'Assets/_Project/Prefabs/Enemies/Thief_Shotgun.prefab'
if not (before/prefab.name).exists():
    shutil.copy2(prefab,before/prefab.name)
    hashes={p.relative_to(ROOT).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in (ROOT/'Assets/_Project/Prefabs/Enemies').rglob('*') if p.is_file()}
    (before/'PrefabHashes.json').write_text(json.dumps(hashes,indent=2))
print('Staged',len(seen),'assets and scripts in',STAGE)
