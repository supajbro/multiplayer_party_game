from pathlib import Path
import json, re, shutil

root = Path(__file__).resolve().parents[1]
stage = root / 'Artifacts/Character03Capture/BatchProject'
collection = root / 'Assets/ThirdParty/Hodaart/HodaartLowPolyCharacterCollection3'
for folder in ['Assets/Editor', 'Packages', 'ProjectSettings']:
    (stage / folder).mkdir(parents=True, exist_ok=True)
lookup = {}
for meta in collection.rglob('*.meta'):
    match = re.search(r'^guid: (\w+)', meta.read_text(errors='ignore'), re.M)
    if match:
        lookup[match[1]] = Path(str(meta)[:-5])
seen = set()
def copy_asset(path):
    if path in seen or not path.is_file():
        return
    seen.add(path)
    dest = stage / path.relative_to(root)
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(path, dest)
    meta = Path(str(path) + '.meta')
    if meta.exists():
        shutil.copy2(meta, str(dest) + '.meta')
    content = meta.read_text(errors='ignore') if path.suffix.lower() == '.fbx' else path.read_text(errors='ignore') if path.suffix in ['.prefab', '.mat', '.controller', '.asset', '.anim'] else ''
    for guid in re.findall(r'guid: ([a-f0-9]{32})', content):
        if guid in lookup:
            copy_asset(lookup[guid])
copy_asset(collection / 'Prefabs/Character 03.prefab')
shutil.copy2(root / 'Tools/Unity/CaptureCharacter03.cs', stage / 'Assets/Editor/CaptureCharacter03.cs')
shutil.copy2(root / 'ProjectSettings/ProjectVersion.txt', stage / 'ProjectSettings/ProjectVersion.txt')
(stage / 'Packages/manifest.json').write_text(json.dumps({'dependencies': {n: '1.0.0' for n in ['com.unity.modules.animation', 'com.unity.modules.imageconversion', 'com.unity.modules.physics', 'com.unity.modules.imgui']}}))
print(f'Staged {len(seen)} source assets in {stage}')
