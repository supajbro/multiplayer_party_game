"""Copy only runtime scripts and railgun dependencies to a headless batch project."""
from pathlib import Path
import json,re,shutil,uuid
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'Temp/RailgunGameplay'
for d in ['Assets/Editor','Packages','ProjectSettings','Logs']:(STAGE/d).mkdir(parents=True,exist_ok=True)
for p in list((ROOT/'Assets/_Project/Scripts/Gameplay/Weapons').glob('*Railgun*.cs'))+[ROOT/'Assets/_Project/Shaders/RailgunEnergy.shader']:
    meta=Path(str(p)+'.meta')
    if not meta.exists():
        body='MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n' if p.suffix=='.cs' else 'ShaderImporter:\n  externalObjects: {}\n  defaultTextures: []\n  nonModifiableTextures: []\n'
        meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,'CouchGuys/'+p.relative_to(ROOT).as_posix()).hex+'\n'+body)
def copy(p):
    t=STAGE/p.relative_to(ROOT);t.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,t)
    meta=Path(str(p)+'.meta')
    if meta.exists():shutil.copy2(meta,Path(str(t)+'.meta'))
for folder in ['Assets/_Project/Scripts','Assets/ThirdParty/FishySteamworks','Assets/CaptureAndPromote/Runtime']:
    for p in (ROOT/folder).rglob('*'):
        if p.is_file() and p.suffix in ['.cs','.dll','.asmdef'] and 'Editor' not in p.relative_to(ROOT).parts:copy(p)
index={}
for meta in (ROOT/'Assets').rglob('*.meta'):
    match=re.search(r'^guid: (\w+)',meta.read_text(errors='ignore'),re.M)
    if match:index[match[1]]=Path(str(meta)[:-5])
pending=[ROOT/p for p in ['Assets/_Project/Prefabs/Weapons/Railgun/GnomeRailgun.prefab','Assets/_Project/Prefabs/Weapons/BalloonGun/BalloonGunPickup.prefab','Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab','Assets/_Project/Prefabs/Player.prefab','Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab','Assets/_Project/Resources/Weapons/BalloonGun.asset','Assets/_Project/Resources/WeaponAudio/WeaponAudioSettings.asset','Assets/_Project/Shaders/RailgunEnergy.shader']]
seen=set()
while pending:
    p=pending.pop()
    if p in seen or not p.is_file():continue
    seen.add(p);copy(p);meta=Path(str(p)+'.meta');text=meta.read_text(errors='ignore') if meta.exists() else ''
    if p.suffix in ['.prefab','.asset','.mat','.controller','.overrideController']:text+=p.read_text(errors='ignore')
    for g in re.findall(r'guid: ([a-f0-9]{32})',text):
        if g in index:pending.append(index[g])
# Optional icon generated from the reviewed model, and previously authored settings on later passes.
for rel in ['Assets/_Project/Resources/Weapons/GnomeRailgun.asset','Assets/_Project/Art/UI/Weapons/GnomeRailgun.png']:
    p=ROOT/rel
    if p.exists():copy(p)
for name in ['AuthorRailgunGameplay','ValidateRailgunGameplay','CaptureRailgunGameplay']:
    p=ROOT/f'Tools/Unity/{name}.cs'
    if p.exists():shutil.copy2(p,STAGE/f'Assets/Editor/{name}.cs')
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
for name in ['ProjectVersion.txt','TagManager.asset','DynamicsManager.asset']:
    shutil.copy2(ROOT/'ProjectSettings'/name,STAGE/'ProjectSettings'/name)
print('Staged',len(seen),'railgun dependencies in',STAGE)
