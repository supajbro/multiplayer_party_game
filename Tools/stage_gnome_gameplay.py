"""Isolated batch project: actual runtime scripts and local packages; no live Editor."""
from pathlib import Path
import json,re,shutil,uuid
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'Artifacts/GnomeGameplay/BatchProject'
for p in ['Assets/Editor','Packages','ProjectSettings','Logs']:(STAGE/p).mkdir(parents=True,exist_ok=True)
# Stable GUIDs for the new scripts/folders before any authoring references them.
new=[ROOT/'Assets/_Project/Scripts/Gameplay/Gnomes',ROOT/'Assets/_Project/Scripts/ProceduralGeneration/NeighbourhoodGenerator.Gnomes.cs',ROOT/'Assets/_Project/Scripts/ProceduralGeneration/NeighbourhoodGenerator.GnomeSwarm.cs']
new+=list(new[0].glob('*.cs'))
for p in new:
 meta=Path(str(p)+'.meta')
 if not meta.exists():
  guid=uuid.uuid5(uuid.NAMESPACE_URL,'CouchGuys/'+p.relative_to(ROOT).as_posix()).hex
  body='folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n' if p.is_dir() else 'MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
  meta.write_text('fileFormatVersion: 2\nguid: '+guid+'\n'+body)
def copy(p):
 target=STAGE/p.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,target)
 meta=Path(str(p)+'.meta')
 if meta.exists():shutil.copy2(meta,Path(str(target)+'.meta'))
for folder in ['Assets/_Project/Scripts','Assets/ThirdParty/FishySteamworks','Assets/CaptureAndPromote/Runtime']:
 for p in (ROOT/folder).rglob('*'):
  if p.is_file() and p.suffix in ['.cs','.dll','.asmdef'] and 'Editor' not in p.relative_to(ROOT).parts:copy(p)
index={}
for meta in (ROOT/'Assets').rglob('*.meta'):
 match=re.search(r'^guid: (\w+)',meta.read_text(errors='ignore'),re.M)
 if match:index[match[1]]=Path(str(meta)[:-5])
pending=list((ROOT/'Assets/_Project/Models/Gnomes').glob('*.fbx'))+list((ROOT/'Assets/_Project/Models/Gnomes').glob('*.mat'))
# Real trolley/vehicle prefabs let the probe exercise existing motion and collision paths.
pending+=[ROOT/'Assets/_Project/Resources/ShoppingTrolleySpawnSettings.asset',ROOT/'Assets/_Project/Prefabs/Vehicles/Truck.prefab']
pending+=[ROOT/'Assets/_Project/Resources/WeaponAudio/WeaponAudioSettings.asset',ROOT/'Assets/_Project/Prefabs/Enemies/Thief_Pistol.prefab']
pending+=list((ROOT/'Assets/_Project/Prefabs/Environment/Gnomes').glob('*.prefab'))
if (ROOT/'Assets/_Project/Resources/GardenGnomeSettings.asset').exists():pending.append(ROOT/'Assets/_Project/Resources/GardenGnomeSettings.asset')
if (ROOT/'Assets/_Project/Resources/AngryGnomeSettings.asset').exists():pending.append(ROOT/'Assets/_Project/Resources/AngryGnomeSettings.asset')
seen=set()
while pending:
 p=pending.pop()
 if p in seen or not p.is_file():continue
 seen.add(p);copy(p);meta=Path(str(p)+'.meta');text=meta.read_text(errors='ignore') if meta.exists() else ''
 if p.suffix in ['.prefab','.asset','.mat','.controller','.overrideController']:text+=p.read_text(errors='ignore')
 for g in re.findall(r'guid: ([a-f0-9]{32})',text):
  if g in index:pending.append(index[g])
for name in ['AuthorGardenGnomes','ValidateGardenGnomeGameplay','AuthorAngryGnomes','ValidateAngryGnomeSwarm']:
 p=ROOT/('Tools/Unity/'+name+'.cs')
 if p.exists():shutil.copy2(p,STAGE/('Assets/Editor/'+name+'.cs'))
cache={}
for p in list((ROOT/'Library/PackageCache').glob('*/package.json'))+list((ROOT/'Packages').glob('*/package.json')):
 data=json.loads(p.read_text(encoding='utf-8-sig'));cache[data['name']]=(p.parent,data)
deps={};pending=list(json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'])
while pending:
 name=pending.pop()
 if name in deps:continue
 if name in cache:
  path,data=cache[name];deps[name]='file:'+path.as_posix();pending.extend(data.get('dependencies',{}))
 else:deps[name]='1.0.0'
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
for p in ['ProjectVersion.txt','TagManager.asset','DynamicsManager.asset']:
 if (ROOT/'ProjectSettings'/p).exists():shutil.copy2(ROOT/'ProjectSettings'/p,STAGE/'ProjectSettings'/p)
print('Staged',len(seen),'referenced assets and actual runtime scripts into',STAGE)
