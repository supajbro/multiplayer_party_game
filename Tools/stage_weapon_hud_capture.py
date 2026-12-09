"""Refresh the saved HUD and dependencies in the isolated, cached batch project."""
from pathlib import Path
import re
import shutil

root = Path(__file__).resolve().parents[1]
stage = root / 'Temp/RailgunGameplay'
if (root / 'Assets/_Project/Art/UI/Stamina').exists():
    shutil.copytree(root / 'Assets/_Project/Art/UI/Stamina', stage / 'Assets/_Project/Art/UI/Stamina', dirs_exist_ok=True)
index = {}
for meta in (root / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: ([a-f0-9]{32})', meta.read_text(errors='ignore'), re.M)
    if match:
        index[match[1]] = Path(str(meta)[:-5])
pending = [root / 'Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab']
seen = set()
while pending:
    source = pending.pop()
    if source in seen or not source.is_file():
        continue
    seen.add(source)
    destination = stage / source.relative_to(root)
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, destination)
    meta = Path(str(source) + '.meta')
    content = ''
    if meta.exists():
        shutil.copy2(meta, str(destination) + '.meta')
        content = meta.read_text(errors='ignore')
    if source.suffix in ('.prefab', '.asset', '.mat', '.controller', '.overrideController'):
        content += source.read_text(errors='ignore')
    pending.extend(index[g] for g in re.findall(r'guid: ([a-f0-9]{32})', content) if g in index)
# Keep runtime types in sync, without copying project editor authoring tools.
# TMP loads its settings by Resources path and its shaders use relative includes.
# Neither dependency is expressed by a prefab GUID.
shutil.copytree(root / 'Assets/TextMesh Pro', stage / 'Assets/TextMesh Pro', dirs_exist_ok=True)
for source in (root / 'Assets/_Project/Scripts').rglob('*.cs'):
    if 'Editor' in source.relative_to(root).parts:
        continue
    destination = stage / source.relative_to(root)
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, destination)
    meta = Path(str(source) + '.meta')
    if meta.exists():
        shutil.copy2(meta, str(destination) + '.meta')
(stage / 'Assets/Editor').mkdir(parents=True, exist_ok=True)
for name in ('CapturePlayerWeaponHud', 'AuthorPlayerHudLayout', 'ValidatePlayerHudLayout', 'AuthorStaminaHud', 'ValidateStaminaHud', 'AuthorHealthHud'):
    source = root / f'Tools/Unity/{name}.cs'
    if source.exists():
        shutil.copy2(source, stage / f'Assets/Editor/{name}.cs')
print(f'Staged {len(seen)} HUD dependencies in {stage}')
