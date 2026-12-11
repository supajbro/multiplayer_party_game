from pathlib import Path
import re, shutil
root = Path(__file__).resolve().parents[1]
stage = root / 'Temp/RailgunGameplay'
exec((root / 'Tools/stage_weapon_hud_capture.py').read_text(), {'__file__': str(root / 'Tools/stage_weapon_hud_capture.py')})
index = {}
for meta in (root / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: ([a-f0-9]{32})', meta.read_text(errors='ignore'), re.M)
    if match: index[match[1]] = Path(str(meta)[:-5])
pending = [root / 'Assets/_Project/Prefabs/Vehicles/Truck.prefab']
seen = set()
while pending:
    source = pending.pop()
    if source in seen or not source.is_file(): continue
    seen.add(source)
    dest = stage / source.relative_to(root)
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, dest)
    meta = Path(str(source) + '.meta')
    content = meta.read_text(errors='ignore') if meta.exists() else ''
    if meta.exists(): shutil.copy2(meta, str(dest) + '.meta')
    if source.suffix in ('.prefab', '.asset', '.mat', '.controller', '.anim'): content += source.read_text(errors='ignore')
    pending.extend(index[g] for g in re.findall(r'guid: ([a-f0-9]{32})', content) if g in index)
shutil.copy2(root / 'Tools/Unity/CaptureTruckUI.cs', stage / 'Assets/CaptureTruckUI.cs')
print('Current truck and HUD dependencies staged')
