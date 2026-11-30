"""Stage only visual dependencies for headless bat animation authoring.
No scripts from the game execute, and no source prefab is resaved.
"""
from pathlib import Path
import re, shutil, json

root = Path(__file__).resolve().parents[1]
project = root / 'Temp/BatSwingAuthoring'
for folder in ('Assets/Editor', 'Packages', 'ProjectSettings'):
    (project / folder).mkdir(parents=True, exist_ok=True)
index = {}
for meta in (root / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: (\w+)', meta.read_text(errors='ignore'), re.M)
    if match:
        index[match[1]] = Path(str(meta)[:-5])
queue = [root / ('Assets/_Project/Prefabs/Players/' + name + '.prefab')
         for name in ('Player', 'WheeliePlayer', 'HoverDeliveryPlayer')]
seen = set()
allowed = {'.prefab', '.fbx', '.anim', '.controller', '.overrideController', '.mask', '.mat', '.png', '.jpg', '.tga', '.asset'}
while queue:
    src = queue.pop()
    if src in seen or not src.is_file() or src.suffix not in allowed:
        continue
    seen.add(src)
    dest = project / src.relative_to(root)
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dest)
    meta = Path(str(src) + '.meta')
    if meta.exists(): shutil.copy2(meta, str(dest) + '.meta')
    # Ignore MonoBehaviour data: gameplay settings must not pull in unrelated scenes/prefabs.
    data = src.read_text(errors='ignore') if src.suffix != '.fbx' else ''
    data = re.sub(r'--- !u!114 .*?(?=--- !u!|\Z)', '', data, flags=re.S)
    for guid in re.findall(r'guid: ([0-9a-f]{32})', data):
        if guid in index: queue.append(index[guid])
shutil.copy2(root / 'Tools/Unity/AuthorBatSwing.cs', project / 'Assets/Editor/AuthorBatSwing.cs')
shutil.copy2(root / 'ProjectSettings/ProjectVersion.txt', project / 'ProjectSettings/ProjectVersion.txt')
(project / 'Packages/manifest.json').write_text(json.dumps({'dependencies': {
    'com.unity.modules.' + name: '1.0.0' for name in
    ('animation', 'audio', 'physics', 'particlesystem', 'imgui', 'imageconversion', 'jsonserialize', 'ui')
}}))
print(f'{project}: {len(seen)} visual assets')
