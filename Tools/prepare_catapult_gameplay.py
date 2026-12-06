"""Stage runtime sources and exact region dependencies for isolated Unity authoring/QA."""
from pathlib import Path
import os,re,json,shutil,uuid
ROOT=Path(__file__).resolve().parents[1]
STAGE=Path(os.environ['TEMP'])/'CouchGuysCatapultGameplay'
for name in ['Assets/Editor','Packages','ProjectSettings','Logs']:(STAGE/name).mkdir(parents=True,exist_ok=True)
def copy(p):
    d=STAGE/p.relative_to(ROOT);d.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,d)
    meta=Path(str(p)+'.meta')
    if meta.exists():shutil.copy2(meta,str(d)+'.meta')
for p in (ROOT/'Assets').rglob('*'):
    if not p.is_file() or p.suffix not in ('.cs','.asmdef','.dll','.rsp','.shader','.hlsl','.cginc'):continue
    if '/_Project/Scripts/Editor/' in p.as_posix() or '/_Project/Tests/' in p.as_posix():continue
    if p.suffix=='.cs' and not Path(str(p)+'.meta').exists():Path(str(p)+'.meta').write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n')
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
    if p.suffix=='.fbx':
        for g in re.findall(r'guid: ([a-f0-9]{32})',Path(str(p)+'.meta').read_text(errors='ignore')):
            if g in guids and guids[g]!=p:dependency(guids[g])
for rel in ['Assets/_Project/Settings/Regions/Region_Suburbs.asset','Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Prefabs/Couch.prefab','Assets/_Project/Resources/SoloNetworkBootstrap.prefab','Assets/_Project/Resources/GoldenCouchCatapultSettings.asset','Assets/_Project/Resources/ShoppingTrolleySpawnSettings.asset','Assets/_Project/Resources/DistantSuburbs.asset','Assets/_Project/Settings/NetworkSpawnablePrefabs.asset']:
    dependency(ROOT/rel)
dependency(ROOT/'Assets/_Project/Models/GoldenCouchCatapult/GoldenCouchCatapult.fbx')
for p in (ROOT/'Assets/_Project/Models/GoldenCouchCatapult/Materials').glob('*'):copy(p)
for name in ['ProjectVersion.txt','TagManager.asset','ProjectSettings.asset','GraphicsSettings.asset','QualitySettings.asset']:dependency(ROOT/'ProjectSettings'/name)
for name in ['AuthorGoldenCouchCatapultGameplay.cs','ValidateCatapultGameplay.cs','LowerGoldenCouchCatapult.cs']:
    p=ROOT/'Tools/Unity'/name
    if p.exists():shutil.copy2(p,STAGE/'Assets/Editor'/name)
cache={}
for p in list((ROOT/'Library/PackageCache').glob('*/package.json'))+list((ROOT/'Packages').glob('*/package.json')):
    data=json.loads(p.read_text(encoding='utf-8'));cache[data['name']]=(p.parent,data)
deps={}
def package(name,version):
    if name in deps:return
    if name in cache:
        p,data=cache[name];deps[name]='file:'+p.as_posix()
        for child,ver in data.get('dependencies',{}).items():package(child,ver)
    else:deps[name]=version
for n,v in json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'].items():
    if n not in ['com.unity.collab-proxy','com.unity.ide.rider','com.unity.ide.visualstudio','com.unity.multiplayer.center']:package(n,v)
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
print(STAGE, 'dependencies',len(seen))
