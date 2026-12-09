"""Synchronize delivery UI inputs into the existing isolated batch project."""
from pathlib import Path
import re
import shutil

root = Path(__file__).resolve().parents[1]
stage = root / '.utmp/delivery-purchase-unity'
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
while pending:
    source = pending.pop()
    if source in seen or not source.is_file():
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
print(f'Staged {len(seen)} delivery asset dependencies')
