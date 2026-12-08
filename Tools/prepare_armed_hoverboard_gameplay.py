"""Stage current runtime and exact prefab dependencies for isolated headless validation."""
from pathlib import Path
import os, re, json, shutil, uuid, hashlib
ROOT=Path(__file__).resolve().parents[1]
PROJECT=Path(os.environ['TEMP'])/'CouchGuysArmedHoverboardGameplay'
for name in ['Assets/Editor','Packages','ProjectSettings','Logs']:(PROJECT/name).mkdir(parents=True,exist_ok=True)
def copy(path):
    dest=PROJECT/path.relative_to(ROOT)
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(path,dest)
    meta=Path(str(path)+'.meta')
    if meta.exists():shutil.copy2(meta,str(dest)+'.meta')
for path in (ROOT/'Assets').rglob('*'):
    if not path.is_file() or path.suffix not in ('.cs','.asmdef','.dll','.rsp','.shader','.hlsl','.cginc'):continue
    relative=path.relative_to(ROOT).as_posix()
    if '/_Project/Scripts/Editor/' in relative or '/_Project/Tests/' in relative:continue
    if path.suffix=='.cs' and not Path(str(path)+'.meta').exists():
        Path(str(path)+'.meta').write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n')
    copy(path)
guids={}
for meta in (ROOT/'Assets').rglob('*.meta'):
    match=re.search(r'^guid: ([a-f0-9]{32})',meta.read_text(errors='ignore'),re.M)
    if match:guids[match[1]]=Path(str(meta)[:-5])
seen=set()
def dependency(path):
    if path in seen or not path.is_file():return
    seen.add(path);copy(path)
    if path.suffix in ('.prefab','.asset','.mat','.controller','.anim'):
        for guid in re.findall(r'guid: ([a-f0-9]{32})',path.read_text(errors='ignore')):
            if guid in guids:dependency(guids[guid])
for relative in ['Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab',
                 'Assets/_Project/Prefabs/Vehicles/TrafficCar.prefab','Assets/_Project/Prefabs/Enemies/Thief.prefab',
                 'Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab','Assets/_Project/Prefabs/Vehicles/ArmedHoverboard.prefab',
                 'Assets/_Project/Prefabs/Player.prefab','Assets/_Project/Prefabs/Couch.prefab',
                 'Assets/_Project/Resources/SoloNetworkBootstrap.prefab','Assets/_Project/Resources/Shop/DeliveryManagerShop.asset',
                 'Assets/_Project/Settings/NetworkSpawnablePrefabs.asset']:
    dependency(ROOT/relative)
for name in ['ProjectVersion.txt','TagManager.asset','ProjectSettings.asset']:
    copy(ROOT/'ProjectSettings'/name)
for name in ['AuthorArmedHoverboardGameplay.cs','ValidateArmedHoverboardGameplay.cs','ValidateHoverboardWeapon.cs']:
    shutil.copy2(ROOT/'Tools/Unity'/name,PROJECT/'Assets/Editor'/name)
cache={}
for path in list((ROOT/'Library/PackageCache').glob('*/package.json'))+list((ROOT/'Packages').glob('*/package.json')):
    data=json.loads(path.read_text(encoding='utf-8'));cache[data['name']]=(path.parent,data)
deps={}
def package(name,version):
    if name in deps:return
    if name in cache:
        path,data=cache[name];deps[name]='file:'+path.as_posix()
        for child,ver in data.get('dependencies',{}).items():package(child,ver)
    else:deps[name]=version
for name,version in json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'].items():
    if name not in ['com.unity.collab-proxy','com.unity.ide.rider','com.unity.ide.visualstudio','com.unity.multiplayer.center']:package(name,version)
(PROJECT/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
originals=['Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab','Assets/Settings/Vehicles/MagneticHoverboardSettings.asset',
           'Assets/_Project/Settings/Shop/magnetic_hoverboard.asset','Assets/_Project/Settings/Shop/magnetic_hoverboard_purchase.asset']
(PROJECT/'OriginalHashes.json').write_text(json.dumps({p:hashlib.sha256((ROOT/p).read_bytes()).hexdigest() for p in originals},indent=2))
print(PROJECT)
