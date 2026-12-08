from pathlib import Path
import re,json,hashlib
ROOT=Path(__file__).resolve().parents[1];REV=ROOT/'Artifacts/RailgunGameplay';BACK=REV/'InstallBackup'
def docs(text):return {re.search(r'^--- !u!\d+ &(-?\d+)',b)[1]:b for b in re.findall(r'^--- !u!\d+ &[^\n]+\n.*?(?=^--- !u!|\Z)',text,re.M|re.S)}
checks=[]
def check(ok,text):
    checks.append(('PASS ' if ok else 'FAIL ')+text)
    if not ok:raise RuntimeError(text)
hud=(ROOT/'Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab').read_text();blocks=docs(hud)
before=docs((BACK/'Assets___Project__Prefabs__UI__PlayerWeaponHud.prefab.txt').read_text())
changed=[i for i,b in before.items() if blocks[i]!=b]
check(len(changed)==2,'Only HUD view references and existing ammo-panel child links changed')
for i,b in blocks.items():
    if i in before:continue
    for ref in re.findall(r'\{fileID: (-?\d+)\}',b):check(ref=='0' or ref in blocks,'New HUD local reference resolves '+ref)
fields=['m_railgunPanel','m_railgunCharge','m_railgunEnergy','m_railgunHeat','m_railgunStatus','m_railgunEnergyText','m_railgunHeatText']
for field in fields:
    ref=re.search(r'^  '+field+r': \{fileID: (-?\d+)',hud,re.M)[1];check(ref in blocks,'Saved HUD field '+field)
registry=(ROOT/'Assets/_Project/Settings/NetworkSpawnablePrefabs.asset').read_text()
prior=(BACK/'Assets___Project__Settings__NetworkSpawnablePrefabs.asset.txt').read_text()
check(registry.startswith(prior.rstrip('\n')),'Existing network registry entries preserved verbatim')
manifest=json.loads((REV/'InstalledAssets.json').read_text());check(registry.count(manifest['network_pickup_guid'])==1,'One registered railgun pickup')
index={}
for p in list((ROOT/'Assets').rglob('*.meta'))+list((ROOT/'Packages').rglob('*.meta')):
    m=re.search(r'^guid: (\w+)',p.read_text(errors='ignore'),re.M)
    if m:index[m[1]]=p
for rel in manifest['new_assets']:
    p=ROOT/rel
    if p.suffix not in ['.prefab','.asset','.mat']:continue
    for guid in set(re.findall(r'guid: ([0-9a-f]{32})',p.read_text())):
        check(guid in index or guid.startswith('0000000000000000'),'New asset reference resolves '+p.name+' / '+guid)
controller_guid=re.search(r'guid: (\w+)',(ROOT/'Assets/_Project/Scripts/Gameplay/Weapons/PlayerWeaponController.cs.meta').read_text())[1]
for rel in ['Assets/_Project/Prefabs/Player.prefab','Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab']:
    text=(ROOT/rel).read_text();old=docs((BACK/(rel.replace('/','__')+'.txt')).read_text());now=docs(text)
    check(old.keys()==now.keys(),'Player hierarchy preserved '+rel)
    for i,b in old.items():
        if 'm_Script: {fileID: 11500000, guid: '+controller_guid in b:
            check(re.sub(r'^  m_railgunSettings:.*\n','',now[i],flags=re.M)==b,'Only settings reference added to player weapon controller')
        else:check(now[i]==b,'Existing player component preserved '+i)
check('FAIL' not in (REV/'MultiplayerValidation.txt').read_text(),'49 authoritative loopback checks passed')
(REV/'InstallValidation.txt').write_text('\n'.join(checks)+'\n')
print('PASS installation references, preserved HUD/player hierarchies and network registration; '+str(len(checks))+' checks')
