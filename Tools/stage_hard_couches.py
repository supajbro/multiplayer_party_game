"""Stage Hard couch authoring/checks in the existing isolated couch batch project."""
"""Stage actual runtime sources and required art for offline Unity authoring/checks."""
from pathlib import Path
import re, json, shutil, uuid
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Temp/MediumCouchesAuthoring'
for p in ('Assets/Editor','Packages','ProjectSettings','Logs'):(STAGE/p).mkdir(parents=True,exist_ok=True)
packages={}
for p in list((ROOT/'Library/PackageCache').glob('*/package.json'))+list((ROOT/'Packages').glob('*/package.json')):
    info=json.loads(p.read_text(encoding='utf-8-sig'));packages[info['name']]=(p.parent,info)
pending=list(json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies']);deps={}
while pending:
    name=pending.pop()
    if name in deps:continue
    if name in packages:
        folder,info=packages[name];deps[name]='file:'+folder.as_posix();pending.extend(info.get('dependencies',{}))
    else:deps[name]='1.0.0'
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
shutil.copy2(ROOT/'ProjectSettings/ProjectVersion.txt',STAGE/'ProjectSettings/ProjectVersion.txt')
def copy(path):
    target=STAGE/path.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,target)
    meta=Path(str(path)+'.meta')
    if meta.exists():shutil.copy2(meta,Path(str(target)+'.meta'))

for folder in ('Assets/_Project/Scripts','Assets/ThirdParty/FishySteamworks','Assets/CaptureAndPromote/Runtime'):
    for p in (ROOT/folder).rglob('*'):
        if p.is_file() and p.suffix in ('.cs','.asmdef','.dll') and 'Editor' not in p.relative_to(ROOT).parts:copy(p)
for name in ('HardCouchAuthoring','HardCouchBatchValidation'):
    p=ROOT/('Assets/_Project/Scripts/Editor/'+name+'.cs') if name=='HardCouchAuthoring' else ROOT/('Tools/Unity/'+name+'.cs')
    if p.exists():shutil.copy2(p,STAGE/('Assets/Editor/'+name+'.cs'))
index={}
for meta in (ROOT/'Assets').rglob('*.meta'):
    match=re.search(r'^guid: (\w+)',meta.read_text(errors='replace'),re.M)
    if match:index[match[1]]=Path(str(meta)[:-5])
pending=[ROOT/'Assets/_Project/Prefabs/Couch.prefab']
pending+=list((ROOT/'Assets/_Project/Prefabs/Couches/Easy').glob('*.prefab'))
pending+=list((ROOT/'Assets/_Project/Prefabs/Couches/Medium').glob('*.prefab'))
pending+=list((ROOT/'Assets/_Project/Models/Couch/Medium').rglob('*.fbx'))
pending+=list((ROOT/'Assets/_Project/Settings/Delivery').glob('*Delivery.asset'))
pending+=list((ROOT/'Assets/_Project/Models/Couch/Hard').glob('*.fbx'))
pending+=list((ROOT/'Assets/_Project/Prefabs/Couches/Hard').glob('*.prefab'))
pending+=list((ROOT/'Assets/_Project/Prefabs/Vehicles').glob('*.prefab'))
pending+=[ROOT/'Assets/_Project/Prefabs/Environment/ShoppingTrolley/ShoppingTrolley.prefab']
pending+=list((ROOT/'ProjectSettings').glob('*.asset'))
seen=set();size=0
while pending:
    p=pending.pop()
    if p in seen or not p.is_file():continue
    seen.add(p);size+=p.stat().st_size;copy(p)
    meta=Path(str(p)+'.meta');text=meta.read_text(errors='replace') if meta.exists() else ''
    # Delivery enemy references are irrelevant to couch art and are never saved here.
    if p.parent==ROOT/'Assets/_Project/Settings/Delivery':continue
    if p.suffix in ('.prefab','.asset','.mat','.controller','.overrideController','.anim','.shadergraph','.shadersubgraph'):
        text+=p.read_text(errors='replace')
    for guid in re.findall(r'guid: ([a-f0-9]{32})',text):
        if guid in index:pending.append(index[guid])
for directory in ('Assets/_Project/Shaders','Assets/TextMesh Pro/Shaders'):
    for p in (ROOT/directory).rglob('*'):
        if p.is_file():copy(p)
print('Staged',len(seen),'assets,',round(size/1024/1024,1),'MiB; actual runtime sources and local packages.',flush=True)
print(STAGE,flush=True)
