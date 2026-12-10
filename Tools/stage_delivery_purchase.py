"""Synchronize delivery UI inputs into the existing isolated batch project."""
from pathlib import Path
import re
import shutil
import sys
import hashlib
import json

root = Path(__file__).resolve().parents[1]
stage = root / '.utmp/delivery-purchase-unity'
vehicle = '--vehicle' in sys.argv
gear = '--gear' in sys.argv or vehicle
if '--verify-art' in sys.argv:
    baseline = json.loads((root / 'Artifacts/UIReview/GearShop/Icon-art-baseline.json').read_text())
    changed = [p for p, digest in baseline.items() if not (root / p).is_file() or hashlib.sha256((root / p).read_bytes()).hexdigest() != digest]
    if changed:
        raise SystemExit('Icon art changed: ' + ', '.join(changed))
    print(f'Preserved all {len(baseline)} icon image/import-metadata files byte for byte')
    raise SystemExit(0)
assert (stage / 'ProjectSettings/ProjectVersion.txt').exists(), 'Cached batch project missing'
index = {}
for meta in (root / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: ([a-f0-9]{32})', meta.read_text(errors='ignore'), re.M)
    if match:
        index[match[1]] = Path(str(meta)[:-5])
pending = [root / p for p in ('Assets/_Project/Prefabs/DeliveryNPC.prefab',
    'Assets/_Project/Prefabs/UI/DispatcherMenuUI.prefab',
    'Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset',
    'Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset')]
seen = set()
if gear:
    pending.extend(root / p for p in ('Assets/_Project/Prefabs/UI/WeaponShopTerminal.prefab',
        'Assets/_Project/Prefabs/UI/GearShop/GearShopUI.prefab', 'Assets/_Project/Prefabs/UI/GearShop/GearShopRow.prefab'))
if vehicle:
    pending.extend(root / p for p in ('Assets/_Project/Prefabs/UI/VehicleShopTerminal.prefab',
        'Assets/_Project/Prefabs/UI/VehicleShop/VehicleShopUI.prefab',
        'Assets/_Project/Prefabs/UI/VehicleShop/VehicleShopRow.prefab',
        'Assets/_Project/Prefabs/Vehicles/Sled.prefab',
        'Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab',
        'Assets/_Project/Prefabs/Vehicles/Truck.prefab'))
while pending:
    source = pending.pop()
    if source in seen or not source.is_file():
        continue
    # Vehicle effect prefabs reference optional third-party demo scripts using
    # an obsolete Cinemachine namespace. Preview geometry needs no demo logic.
    if vehicle and source.suffix == '.cs' and 'Cinematic Explosions FREE' in source.parts:
        continue
    seen.add(source)
    dest = stage / source.relative_to(root)
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, dest)
    meta = Path(str(source) + '.meta')
    content = ''
    if meta.exists():
        shutil.copy2(meta, str(dest) + '.meta')
        content = meta.read_text(errors='ignore')
    if source.suffix in ('.prefab', '.asset', '.mat', '.controller'):
        content += source.read_text(errors='ignore')
    pending.extend(index[g] for g in re.findall(r'guid: ([a-f0-9]{32})', content) if g in index)
for source in (root / 'Assets/_Project/Scripts').rglob('*.cs'):
    if 'Editor' in source.relative_to(root).parts:
        continue
    dest = stage / source.relative_to(root)
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, dest)
    meta = Path(str(source) + '.meta')
    if meta.exists():
        shutil.copy2(meta, str(dest) + '.meta')
shutil.copytree(root / 'Assets/TextMesh Pro', stage / 'Assets/TextMesh Pro', dirs_exist_ok=True)
for tier in ('EasyDelivery', 'MediumDelivery', 'HardDelivery'):
    source = root / f'Assets/_Project/Settings/Delivery/{tier}.asset'
    dest = stage / source.relative_to(root)
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, dest)
    shutil.copy2(str(source) + '.meta', str(dest) + '.meta')
for name in ('AuthorDeliveryPurchase', 'ReviewDeliveryPurchase', 'AuthorDeliveryJobs'):
    shutil.copy2(root / f'Tools/Unity/{name}.cs', stage / f'Assets/Editor/{name}.cs')
if gear:
    data = [root / 'Assets/_Project/Resources/Shop/DeliveryManagerShop.asset']
    for folder in ('Assets/_Project/Settings/Shop', 'Assets/_Project/Settings/Healing'):
        data.extend((root / folder).glob('*.asset'))
    art_files = set()
    for source in data:
        dest = stage / source.relative_to(root)
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, dest)
        shutil.copy2(str(source) + '.meta', str(dest) + '.meta')
        for guid in re.findall(r'guid: ([a-f0-9]{32})', source.read_text(errors='ignore')):
            art = index.get(guid)
            if art and art.suffix.lower() in ('.png', '.jpg', '.tga'):
                target = stage / art.relative_to(root)
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(art, target)
                shutil.copy2(str(art) + '.meta', str(target) + '.meta')
                art_files.update((art, Path(str(art) + '.meta')))
    baseline = root / 'Artifacts/UIReview/GearShop/Icon-art-baseline.json'
    if not baseline.exists():
        baseline.parent.mkdir(parents=True, exist_ok=True)
        baseline.write_text(json.dumps({str(p.relative_to(root)).replace('\\','/'): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(art_files)}, indent=2))
    for name in ('AuthorGearShop', 'ReviewGearShop'):
        shutil.copy2(root / f'Tools/Unity/{name}.cs', stage / f'Assets/Editor/{name}.cs')
if vehicle:
    demo_scripts = stage / 'Assets/ThirdParty/Mirza Beig/Cinematic Explosions FREE/Scripts'
    for name in ('CustomImpulse.cs', 'DemoController.cs'):
        for suffix in ('', '.meta'):
            target = demo_scripts / (name + suffix)
            if target.is_file():
                target.unlink()
    for name in ('AuthorVehicleShop', 'ReviewVehicleShop'):
        shutil.copy2(root / f'Tools/Unity/{name}.cs', stage / f'Assets/Editor/{name}.cs')
print(f'Staged {len(seen)} delivery asset dependencies')
