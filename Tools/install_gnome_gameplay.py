"""Install reviewed, saved assets only; append one network registry entry preserving every existing entry."""
from pathlib import Path
import shutil,re
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'Artifacts/GnomeGameplay/BatchProject'
for rel in ['Assets/_Project/Prefabs/Environment/Gnomes','Assets/_Project/Resources/GardenGnomeSettings.asset']:
 source=STAGE/rel;target=ROOT/rel;target.parent.mkdir(parents=True,exist_ok=True)
 if source.is_dir():
  target.mkdir(exist_ok=True)
  for p in source.rglob('*'):
   if p.is_file():
    dest=target/p.relative_to(source)
    if dest.exists() and dest.read_bytes()!=p.read_bytes():raise RuntimeError('Preserving existing customization: '+str(dest))
    dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,dest)
 else:
  if target.exists() and target.read_bytes()!=source.read_bytes():raise RuntimeError('Preserving existing settings: '+str(target))
  shutil.copy2(source,target)
 meta=Path(str(source)+'.meta');dest=Path(str(target)+'.meta')
 if meta.exists() and not dest.exists():shutil.copy2(meta,dest)
registry=ROOT/'Assets/_Project/Settings/NetworkSpawnablePrefabs.asset'
reference=(STAGE/'Logs/GnomeNetworkReference.txt').read_text().rstrip()
guid=re.search(r'guid: (\w+)',reference)[1];text=registry.read_text()
if guid not in text:
 if not text.endswith('\n'):text+='\n'
 registry.write_text(text+reference+'\n')
print('Installed normal gnome, fractured effect, settings and preserved network registry with one additional prefab.')
