"""Stage runtime code and saved arrow/house assets for offline batch validation."""
from pathlib import Path
import json
import re
import shutil

ROOT = Path(__file__).resolve().parents[1]
STAGE = ROOT / '.utmp/delivery-arrow-validation'
for folder in ('Assets/Editor', 'Packages', 'ProjectSettings', 'Logs'):
    (STAGE / folder).mkdir(parents=True, exist_ok=True)

def copy(source):
    dest = STAGE / source.relative_to(ROOT)
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, dest)
    meta = Path(str(source) + '.meta')
    if meta.exists():
        shutil.copy2(meta, str(dest) + '.meta')

for folder in ('Assets/_Project/Scripts', 'Assets/ThirdParty/FishySteamworks', 'Assets/CaptureAndPromote/Runtime'):
    for source in (ROOT / folder).rglob('*'):
        if source.is_file() and source.suffix in ('.cs', '.dll', '.asmdef') and 'Editor' not in source.relative_to(ROOT).parts:
            copy(source)
index = {}
for meta in (ROOT / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: (\w+)', meta.read_text(errors='replace'), re.M)
    if match:
        index[match[1]] = Path(str(meta)[:-5])
pending = [ROOT / rel for rel in (
    'Assets/_Project/Resources/UI/DeliveryPings.asset',
    'Assets/_Project/Prefabs/Houses/House_01.prefab',
    'Assets/_Project/Prefabs/Houses/medium_house_02.prefab',
    'Assets/_Project/Settings/Delivery/EasyDelivery.asset',
    'Assets/_Project/Settings/Delivery/MediumDelivery.asset',
    'Assets/_Project/Settings/Delivery/HardDelivery.asset')]
seen = set()
while pending:
    source = pending.pop()
    if source in seen or not source.is_file():
        continue
    seen.add(source)
    copy(source)
    meta = Path(str(source) + '.meta')
    content = meta.read_text(errors='replace') if meta.exists() else ''
    if source.suffix in ('.prefab', '.asset', '.mat', '.controller', '.anim', '.overrideController'):
        content += source.read_text(errors='replace')
    pending.extend(index[g] for g in re.findall(r'guid: ([a-f0-9]{32})', content) if g in index)
cache = {}
for package in list((ROOT / 'Library/PackageCache').glob('*/package.json')) + list((ROOT / 'Packages').glob('*/package.json')):
    data = json.loads(package.read_text(encoding='utf-8-sig'))
    cache[data['name']] = (package.parent, data)
dependencies = {}
pending_packages = list(json.loads((ROOT / 'Packages/manifest.json').read_text())['dependencies'])
while pending_packages:
    name = pending_packages.pop()
    if name in dependencies:
        continue
    if name in cache:
        directory, data = cache[name]
        dependencies[name] = 'file:' + directory.as_posix()
        pending_packages.extend(data.get('dependencies', {}))
    else:
        dependencies[name] = '1.0.0'
(STAGE / 'Packages/manifest.json').write_text(json.dumps({'dependencies': dependencies}, indent=2))
for name in ('ProjectVersion.txt', 'TagManager.asset', 'DynamicsManager.asset'):
    shutil.copy2(ROOT / 'ProjectSettings' / name, STAGE / 'ProjectSettings' / name)
for stale in ('Assets/Editor/DeliveryArrowValidation.cs', 'Assets/Editor/DeliveryArrowValidation.cs.meta',
              'Assets/_Project/Scripts/UI/PingWaypointView.cs', 'Assets/_Project/Scripts/UI/PingWaypointView.cs.meta',
              'Assets/_Project/Scripts/UI/PingMarkerGraphic.cs', 'Assets/_Project/Scripts/UI/PingMarkerGraphic.cs.meta'):
    (STAGE / stale).unlink(missing_ok=True)
shutil.copy2(ROOT / 'Tools/Unity/DeliveryArrowValidation.cs', STAGE / 'Assets/DeliveryArrowValidation.cs')
print(f'Staged {len(seen)} dependencies in {STAGE}')
