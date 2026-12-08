"""Install reviewed railgun assets and append precise references; preserve existing prefab edits."""
from pathlib import Path
import re,shutil,uuid,json,hashlib
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'Temp/RailgunGameplay';REV=ROOT/'Artifacts/RailgunGameplay';BACK=REV/'InstallBackup'
BACK.mkdir(parents=True,exist_ok=True)
installed=[]
def backup(p):
    t=BACK/(p.relative_to(ROOT).as_posix().replace('/','__')+'.txt')
    if not t.exists():t.write_bytes(p.read_bytes())
def write(p,text,original=None):
    newline='\r\n' if original and b'\r\n' in original else '\n'
    p.write_bytes(text.replace('\r\n','\n').replace('\n',newline).encode('utf-8'))
def folder_meta(folder):
    if folder==ROOT/'Assets' or not folder.is_relative_to(ROOT/'Assets'):return
    folder.parent.mkdir(parents=True,exist_ok=True);folder_meta(folder.parent)
    p=Path(str(folder)+'.meta')
    if not p.exists():
        source=STAGE/p.relative_to(ROOT)
        if source.exists():shutil.copy2(source,p)
        else:p.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,'CouchGuys/'+folder.relative_to(ROOT).as_posix()).hex+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
def copy(source):
    target=ROOT/source.relative_to(STAGE);target.parent.mkdir(parents=True,exist_ok=True);folder_meta(target.parent)
    if target.exists() and target.read_bytes()!=source.read_bytes():raise RuntimeError('Preserving existing asset: '+str(target))
    shutil.copy2(source,target);installed.append(target.relative_to(ROOT).as_posix())
for source in (STAGE/'Assets/_Project/Prefabs/Weapons/Railgun').rglob('*'):
    if source.is_file() and source.name not in ['GnomeRailgun.prefab','GnomeRailgun.prefab.meta']:copy(source)
for rel in ['Assets/_Project/Resources/Weapons/GnomeRailgun.asset','Assets/_Project/Settings/Weapons/GnomeRailgunReticle.asset','Assets/_Project/Art/UI/Weapons/GnomeRailgun.png']:
    copy(STAGE/rel);copy(STAGE/(rel+'.meta'))
settings_guid=re.search(r'guid: (\w+)',(ROOT/'Assets/_Project/Resources/Weapons/GnomeRailgun.asset.meta').read_text())[1]
controller_guid=re.search(r'guid: (\w+)',(ROOT/'Assets/_Project/Scripts/Gameplay/Weapons/PlayerWeaponController.cs.meta').read_text())[1]
def docs(text):return re.findall(r'^--- !u!\d+ &(-?\d+)[^\n]*\n.*?(?=^--- !u!|\Z)',text,re.M|re.S)
def docmap(text):
    return {re.search(r'^--- !u!\d+ &(-?\d+)',m)[1]:m for m in re.findall(r'^--- !u!\d+ &[^\n]+\n.*?(?=^--- !u!|\Z)',text,re.M|re.S)}
for rel in ['Assets/_Project/Prefabs/Player.prefab','Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab']:
    p=ROOT/rel;raw=p.read_bytes();text=raw.decode('utf-8').replace('\r\n','\n');backup(p)
    for block in docmap(text).values():
        if 'm_Script: {fileID: 11500000, guid: '+controller_guid not in block:continue
        value=f'  m_railgunSettings: {{fileID: 11400000, guid: {settings_guid}, type: 2}}\n'
        new=re.sub(r'^  m_railgunSettings:.*\n',value,block,flags=re.M) if '  m_railgunSettings:' in block else block.rstrip('\n')+'\n'+value
        text=text.replace(block,new,1)
    write(p,text,raw)
# Append only the new HUD objects and references. Do not reserialize other UI data.
p=ROOT/'Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab';raw=p.read_bytes();original=raw.decode('utf-8').replace('\r\n','\n');text=original;backup(p)
source=(STAGE/p.relative_to(ROOT)).read_text();old=docmap(text);new=docmap(source)
assert not old.keys()-new.keys(),'Authoring unexpectedly removed an existing HUD object'
fields=['m_railgunPanel','m_railgunCharge','m_railgunEnergy','m_railgunHeat','m_railgunStatus','m_railgunEnergyText','m_railgunHeatText']
view=next(b for b in new.values() if '\n  m_railgunPanel:' in b)
viewid=re.search(r'^--- !u!\d+ &(-?\d+)',view)[1];base=old[viewid];replacement=base
for field in fields:
    line=re.search(r'^  '+field+r':.*\n',view,re.M)[0]
    replacement=re.sub(r'^  '+field+r':.*\n',line,replacement,flags=re.M) if '\n  '+field+':' in replacement else replacement.rstrip('\n')+'\n'+line
text=text.replace(base,replacement,1)
panel_id=re.search(r'm_railgunPanel: \{fileID: (-?\d+)',view)[1];panel_transform=re.search(r'component: \{fileID: (-?\d+)',new[panel_id])[1];parent=re.search(r'm_Father: \{fileID: (-?\d+)',new[panel_transform])[1]
base=old[parent];ref=f'  - {{fileID: {panel_transform}}}\n'
if ref not in base:
    replacement=base.replace('  m_Children: []\n','  m_Children:\n'+ref,1) if '  m_Children: []\n' in base else base.replace('  m_Children:\n','  m_Children:\n'+ref,1)
    text=text.replace(base,replacement,1)
text=text.rstrip('\n')+'\n'+''.join('\n'.join(line.rstrip() for line in b.splitlines())+'\n' for i,b in new.items() if i not in old)
patched=docmap(text)
assert all(patched[i]==block for i,block in old.items() if i not in [parent,viewid]),'Unrelated HUD component changed'
write(p,text,raw)
registry=ROOT/'Assets/_Project/Settings/NetworkSpawnablePrefabs.asset';raw=registry.read_bytes();text=raw.decode('utf-8').replace('\r\n','\n');reference=(STAGE/'Logs/RailgunNetworkReference.txt').read_text().strip('\r\n');guid=re.search(r'guid: (\w+)',reference)[1]
backup(registry)
if guid not in text:write(registry,text.rstrip('\n')+'\n'+reference+'\n',raw)
shutil.copy2(STAGE/'Logs/RailgunGameplayValidation.txt',REV/'MultiplayerValidation.txt')
shutil.copy2(STAGE/'Logs/RailgunAuthoring.txt',REV/'AssetAuthoring.txt')
(REV/'InstalledAssets.json').write_text(json.dumps({'new_assets':installed,'hud_existing_blocks_preserved':len(old)-2,'hud_new_blocks':len(new)-len(old),'player_settings_guid':settings_guid,'network_pickup_guid':guid},indent=2))
print('Installed railgun assets; preserved',len(old)-2,'existing HUD blocks and all existing registry entries.')
