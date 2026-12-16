"""Install only the validated tank enemy and its static recovery animation assets."""
from pathlib import Path
import re,shutil
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Artifacts/RocketThiefTank/BatchProject'
report=STAGE/'Logs/RocketTankIntegration.txt'
assert report.is_file() and report.read_text().startswith('PASS:'),'Run the isolated authoring/validation first'
relative=Path('Assets/_Project/Prefabs/Enemies/Thief_RocketLauncher.prefab')
before=(ROOT/relative).read_text();after=(STAGE/relative).read_text()
def block(text,identifier):
 return next(b for b in re.split(r'(?=^--- !u!)',text,flags=re.M) if identifier in b)
# Keep the actual existing spawn identity and all network behaviour IDs.
for identifier in ['&681364413288839071\n','&2252572029441003077\n','&3809826975680670715\n','&710000000000000001\n']:
 old=block(before,identifier);new=block(after,identifier)
 # Serialization may refresh cache state; gameplay references and identity may not change.
 for line in old.splitlines():
  if any(key in line for key in ['<AssetPathHash>','<PrefabId>','<SpawnableCollectionId>','m_settings:','m_agent:','_componentIndexCache:','_networkObjectCache:','_addedNetworkObject:']):
   assert line in new,('Changed preserved network/gameplay field',line)
old=block(before,'&944067661141093412\n');new=block(after,'&944067661141093412\n')
old_definition=old[old.index('  m_rocketWeapon:'):old.index('  m_rocketTargetInterval:')]
new_definition=new[new.index('  m_rocketWeapon:'):new.index('  m_rocketTargetInterval:')]
# Unity may serialize newly introduced WeaponDefinition defaults that were implicit before.
# Every previously authored line must remain identical and in its original order.
old_lines=old_definition.splitlines();new_lines=new_definition.splitlines();position=0
for line in old_lines:
 position=new_lines.index(line,position)+1
assert '681364413288839071' in after
shutil.copy2(STAGE/relative,ROOT/relative)
anim=Path('Assets/_Project/Animations/Enemies/RocketThiefTank')
for source in (STAGE/anim).rglob('*'):
 if source.is_file():
  target=ROOT/source.relative_to(STAGE);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target)
for folder in [anim.parent,anim]:
 source=STAGE/Path(str(folder)+'.meta');target=ROOT/Path(str(folder)+'.meta')
 if source.exists() and not target.exists():target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target)
delivery=ROOT/'Artifacts/RocketThiefTank'
shutil.copy2(report,delivery/'IntegrationValidation.txt')
shutil.copy2(STAGE/'Logs/RocketTankUnity.png',delivery/'RocketTankUnity.png')
print('Installed tank enemy: existing prefab GUID, network identity, AI settings and rocket definition preserved.')
