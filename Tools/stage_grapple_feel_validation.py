"""Stage current runtime code and player dependencies for isolated offline Unity checks."""
from pathlib import Path
import json
import re
import shutil

ROOT = Path(__file__).resolve().parents[1]
STAGE = ROOT / '.utmp/grapple-feel-validation'
for folder in ('Assets/Editor', 'Packages', 'ProjectSettings', 'Logs'):
    (STAGE / folder).mkdir(parents=True, exist_ok=True)

def copy(source):
    target = STAGE / source.relative_to(ROOT)
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, target)
    meta = Path(str(source) + '.meta')
    if meta.exists():
        shutil.copy2(meta, str(target) + '.meta')

for folder in ('Assets/_Project/Scripts', 'Assets/ThirdParty/FishySteamworks', 'Assets/CaptureAndPromote/Runtime'):
    for source in (ROOT / folder).rglob('*'):
        if source.is_file() and source.suffix in ('.cs', '.dll', '.asmdef') and 'Editor' not in source.relative_to(ROOT).parts:
            copy(source)

# Shader include dependencies are referenced by filename, rather than GUID.
for source in (ROOT / 'Assets/TextMesh Pro/Shaders').glob('*'):
    if source.is_file() and source.suffix == '.cginc':
        copy(source)

index = {}
for meta in (ROOT / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: (\w+)', meta.read_text(errors='replace'), re.M)
    if match:
        index[match[1]] = Path(str(meta)[:-5])
pending = [ROOT / rel for rel in (
    'Assets/_Project/Prefabs/Players/Player.prefab',
    'Assets/_Project/Prefabs/Players/WheeliePlayer.prefab',
    'Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab',
    'Assets/_Project/Prefabs/Player.prefab',
    'Assets/_Project/Prefabs/Weapons/GrappleGun.prefab',
    'Assets/_Project/Prefabs/Enemies/Thief.prefab',
    'Assets/_Project/Prefabs/Vehicles/Truck.prefab',
    'Assets/_Project/Prefabs/Couch.prefab',
    'Assets/_Project/Resources/Pedestrians/Pedestrian_01.prefab',
    'Assets/_Project/Resources/Audio/InteractionAudioSettings.asset',
    'Assets/_Project/Resources/PersistentAudio.asset',
    'Assets/_Project/Resources/WeaponAudio/WeaponAudioSettings.asset',
    'ProjectSettings/GraphicsSettings.asset',
    'ProjectSettings/QualitySettings.asset')]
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
deps = {}
pending = list(json.loads((ROOT / 'Packages/manifest.json').read_text())['dependencies'])
while pending:
    name = pending.pop()
    if name in deps:
        continue
    if name in cache:
        directory, data = cache[name]
        deps[name] = 'file:' + directory.as_posix()
        pending.extend(data.get('dependencies', {}))
    else:
        deps[name] = '1.0.0'
(STAGE / 'Packages/manifest.json').write_text(json.dumps({'dependencies': deps}, indent=2))
for name in ('ProjectVersion.txt', 'TagManager.asset', 'DynamicsManager.asset'):
    shutil.copy2(ROOT / 'ProjectSettings' / name, STAGE / 'ProjectSettings' / name)
shutil.copy2(ROOT / 'Tools/Unity/ValidateGrappleFeel.cs', STAGE / 'Assets/Editor/ValidateGrappleFeel.cs')
print(f'Staged {len(seen)} grapple dependencies in {STAGE}', flush=True)
