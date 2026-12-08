"""Stage gnome reward dependencies in the existing isolated, headless railgun QA project."""
from pathlib import Path
import re,shutil
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'Temp/RailgunGameplay'
assert (STAGE/'Packages/manifest.json').exists(),'Run stage_railgun_gameplay.py first'
def copy(p):
    target=STAGE/p.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,target)
    meta=Path(str(p)+'.meta')
    if meta.exists():shutil.copy2(meta,Path(str(target)+'.meta'))
index={}
for p in (ROOT/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: (\w+)',p.read_text(errors='ignore'),re.M)
    if m:index[m[1]]=Path(str(p)[:-5])
pending=[ROOT/p for p in ['Assets/_Project/Resources/GardenGnomeSettings.asset','Assets/_Project/Resources/AngryGnomeSettings.asset','Assets/_Project/Resources/Weapons/GnomeRailgun.asset']]
seen=set()
while pending:
    p=pending.pop()
    if p in seen or not p.is_file():continue
    seen.add(p);copy(p);meta=Path(str(p)+'.meta');text=meta.read_text(errors='ignore') if meta.exists() else ''
    if p.suffix in ['.prefab','.asset','.mat','.controller','.overrideController']:text+=p.read_text(errors='ignore')
    for guid in re.findall(r'guid: ([a-f0-9]{32})',text):
        if guid in index:pending.append(index[guid])
for p in (ROOT/'Assets/_Project/Scripts').rglob('*.cs'):
    if 'Editor' not in p.relative_to(ROOT).parts:copy(p)
copy(ROOT/'Assets/_Project/Shaders/RailgunEnergy.shader')
shutil.copy2(ROOT/'Tools/Unity/ValidateGnomeRewards.cs',STAGE/'Assets/Editor/ValidateGnomeRewards.cs')
print('Staged',len(seen),'reward dependencies and current runtime scripts')
