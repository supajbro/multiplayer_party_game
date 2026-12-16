"""Stage only the rocket thief's referenced art/gameplay dependencies for offline Unity authoring."""
from pathlib import Path
import json,re,shutil,uuid
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Artifacts/RocketThiefTank/BatchProject'
for name in ['Assets/Editor','Packages','ProjectSettings','Logs']:(STAGE/name).mkdir(parents=True,exist_ok=True)
script=ROOT/'Assets/_Project/Scripts/Gameplay/Enemies/RocketThiefTankPresentation.cs'
meta=Path(str(script)+'.meta')
if not meta.exists():
 meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nMonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
def copy(source):
 target=STAGE/source.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target)
 meta=Path(str(source)+'.meta')
 if meta.exists():shutil.copy2(meta,Path(str(target)+'.meta'))
for folder in ['Assets/_Project/Scripts','Assets/ThirdParty/FishySteamworks','Assets/CaptureAndPromote/Runtime']:
 for source in (ROOT/folder).rglob('*'):
  if source.is_file() and source.suffix in ['.cs','.dll','.asmdef'] and 'Editor' not in source.relative_to(ROOT).parts:copy(source)
index={}
for meta in (ROOT/'Assets').rglob('*.meta'):
 match=re.search(r'^guid: (\w+)',meta.read_text(errors='ignore'),re.M)
 if match:index[match[1]]=Path(str(meta)[:-5])
pending=[ROOT/p for p in ['Assets/_Project/Prefabs/Enemies/Thief_RocketLauncher.prefab','Assets/_Project/Prefabs/Enemies/RocketThiefTank.prefab','ProjectSettings/GraphicsSettings.asset']]
seen=set()
while pending:
 source=pending.pop()
 if source in seen or not source.is_file():continue
 seen.add(source);copy(source)
 meta=Path(str(source)+'.meta');text=meta.read_text(errors='ignore') if meta.exists() else ''
 if source.suffix in ['.prefab','.asset','.mat','.controller','.anim','.overrideController']:text+=source.read_text(errors='ignore')
 for guid in re.findall(r'guid: ([a-f0-9]{32})',text):
  if guid in index:pending.append(index[guid])
cache={}
for file in list((ROOT/'Library/PackageCache').glob('*/package.json'))+list((ROOT/'Packages').glob('*/package.json')):
 data=json.loads(file.read_text(encoding='utf-8-sig'));cache[data['name']]=(file.parent,data)
deps={};pending=list(json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'])
while pending:
 name=pending.pop()
 if name in deps:continue
 if name in cache:
  directory,data=cache[name];deps[name]='file:'+directory.as_posix();pending.extend(data.get('dependencies',{}))
 else:deps[name]='1.0.0'
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
for name in ['ProjectVersion.txt','TagManager.asset','DynamicsManager.asset']:
 shutil.copy2(ROOT/'ProjectSettings'/name,STAGE/'ProjectSettings'/name)
shutil.copy2(ROOT/'Tools/Unity/IntegrateRocketThiefTank.cs',STAGE/'Assets/Editor/IntegrateRocketThiefTank.cs')
print('Staged',len(seen),'rocket thief dependencies into',STAGE)
