"""Install the reviewed swarm prefab/config/controller without overwriting existing normal gnomes."""
from pathlib import Path
import shutil,re
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'Artifacts/GnomeGameplay/BatchProject'
report=STAGE/'Logs/AngryGnomeValidation.txt'
if 'FAIL:' in report.read_text() or 'networking verified.' not in report.read_text():raise RuntimeError('Swarm QA is incomplete or has failures')
for rel in ['Assets/_Project/Prefabs/Enemies/Gnomes','Assets/_Project/Animations/Gnomes','Assets/_Project/Resources/AngryGnomeSettings.asset']:
 source=STAGE/rel;target=ROOT/rel;target.parent.mkdir(parents=True,exist_ok=True)
 pairs=[(p,target/p.relative_to(source)) for p in source.rglob('*') if p.is_file()] if source.is_dir() else [(source,target)]
 for p,dest in pairs:
  if dest.exists() and dest.read_bytes()!=p.read_bytes():raise RuntimeError('Preserving existing customized asset: '+str(dest))
  dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,dest)
 meta=Path(str(source)+'.meta');dest=Path(str(target)+'.meta')
 if meta.exists() and not dest.exists():shutil.copy2(meta,dest)
registry=ROOT/'Assets/_Project/Settings/NetworkSpawnablePrefabs.asset';text=registry.read_text()
reference=(STAGE/'Logs/AngryGnomeNetworkReference.txt').read_text().rstrip();guid=re.search(r'guid: (\w+)',reference)[1]
if guid not in text:registry.write_text(text.rstrip('\n')+'\n'+reference+'\n')
shutil.copy2(report,ROOT/'Artifacts/GnomeGameplay/SwarmValidation.txt')
print('Installed angry gnome prefab, animation controller and settings; preserved normal gnome assets and existing network registrations.')
