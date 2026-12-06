"""Isolated headless authoring project, using local cached packages and current dependencies."""
from pathlib import Path
import json,re,shutil
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Temp/Depot02SurfaceConversion'
for name in ['Assets/Editor','Packages','ProjectSettings','Logs']:(STAGE/name).mkdir(parents=True,exist_ok=True)
def copy(p):
    d=STAGE/p.relative_to(ROOT);d.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,d)
    meta=Path(str(p)+'.meta')
    if meta.exists():shutil.copy2(meta,str(d)+'.meta')
for p in (ROOT/'Assets').rglob('*'):
    if not p.is_file() or p.suffix not in ('.cs','.asmdef','.dll','.rsp','.shader','.hlsl','.cginc'):continue
    if '/_Project/Scripts/Editor/' in p.as_posix() or '/_Project/Tests/' in p.as_posix():continue
    copy(p)
guids={}
for meta in (ROOT/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: ([a-f0-9]{32})',meta.read_text(errors='ignore'),re.M)
    if m:guids[m[1]]=Path(str(meta)[:-5])
seen=set()
def dependency(p):
    if p in seen or not p.is_file():return
    seen.add(p);copy(p)
    if p.suffix in ('.prefab','.asset','.mat','.controller','.anim'):
        for g in re.findall(r'guid: ([a-f0-9]{32})',p.read_text(errors='ignore')):
            if g in guids:dependency(guids[g])
    meta=Path(str(p)+'.meta')
    if p.suffix in ('.fbx','.blend') and meta.exists():
        for g in re.findall(r'guid: ([a-f0-9]{32})',meta.read_text(errors='ignore')):
            if g in guids and guids[g]!=p:dependency(guids[g])
dependency(ROOT/'Assets/_Project/Prefabs/World/depot_02.prefab')
for p in (ROOT/'Assets/_Project/Generated/Depot02').glob('*.mat'):dependency(p)
for n in ['ProjectVersion.txt','ProjectSettings.asset','TagManager.asset','GraphicsSettings.asset','QualitySettings.asset']:dependency(ROOT/'ProjectSettings'/n)
cache={}
for p in list((ROOT/'Library/PackageCache').glob('*/package.json'))+list((ROOT/'Packages').glob('*/package.json')):
    data=json.loads(p.read_text(encoding='utf-8'));cache[data['name']]=(p.parent,data)
deps={}
def package(name,version):
    if name in deps:return
    if name in cache:
        p,data=cache[name];deps[name]='file:'+p.as_posix()
        for child,v in data.get('dependencies',{}).items():package(child,v)
    else:deps[name]=version
for n,v in json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'].items():
    if n not in ['com.unity.collab-proxy','com.unity.ide.rider','com.unity.ide.visualstudio','com.unity.multiplayer.center']:package(n,v)
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
shutil.copy2(ROOT/'Tools/Unity/AuthorDepot02SurfacePass.cs',STAGE/'Assets/Editor/AuthorDepot02SurfacePass.cs')
shutil.copy2(ROOT/'ArtSource/Depot02/SurfacePass/meshes.json',STAGE/'surface.json')
art=STAGE/'Assets/_Project/Art/Environment/Depot02';art.mkdir(parents=True,exist_ok=True)
shutil.copy2(ROOT/'ArtSource/Depot02/SurfacePass/Depot02_ConcreteFinish.png',art/'Depot02_ConcreteFinish.png')
print(STAGE,'dependencies',len(seen))
