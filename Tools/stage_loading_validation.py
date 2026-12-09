"""Create an isolated, offline Unity project for loading/build regression checks."""
from pathlib import Path
import json
import re
import shutil

ROOT = Path(__file__).resolve().parents[1]
STAGE = ROOT / 'Temp/LoadingValidation'
for folder in ('Assets/Editor', 'Assets/Scenes', 'Packages', 'ProjectSettings', 'Logs'):
    (STAGE / folder).mkdir(parents=True, exist_ok=True)

def copy(source):
    destination = STAGE / source.relative_to(ROOT)
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, destination)
    meta = Path(str(source) + '.meta')
    if meta.exists():
        shutil.copy2(meta, Path(str(destination) + '.meta'))

# Resolve packages from the installed local cache; no registry requests are needed.
packages = {}
for package in list((ROOT/'Library/PackageCache').glob('*/package.json')) + list((ROOT/'Packages').glob('*/package.json')):
    info = json.loads(package.read_text(encoding='utf-8-sig'))
    packages[info['name']] = (package.parent, info)
pending = list(json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'])
deps = {}
while pending:
    name = pending.pop()
    if name in deps:
        continue
    if name in packages:
        directory, info = packages[name]
        deps[name] = 'file:' + directory.as_posix()
        pending.extend(info.get('dependencies', {}))
    else:
        deps[name] = '1.0.0'
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies': deps}, indent=2))
shutil.copy2(ROOT/'ProjectSettings/ProjectVersion.txt', STAGE/'ProjectSettings/ProjectVersion.txt')
for folder in ('Assets/_Project/Scripts', 'Assets/ThirdParty/FishySteamworks', 'Assets/CaptureAndPromote/Runtime'):
    for source in (ROOT/folder).rglob('*'):
        if source.is_file() and source.suffix in ('.cs', '.asmdef', '.dll') and 'Editor' not in source.relative_to(ROOT).parts:
            copy(source)
copy(ROOT/'Assets/_Project/Scripts/Editor/GameplayLoadingBuildProcessor.cs')
shutil.copy2(ROOT/'Tools/Unity/ValidateGameplayLoading.cs', STAGE/'Assets/Editor/ValidateGameplayLoading.cs')
copy(ROOT/'Assets/Scenes/SampleScene.unity')
# Keep the actual selected region settings and their referenced configuration assets.
index = {}
for meta in (ROOT/'Assets').rglob('*.meta'):
    match = re.search(r'^guid: (\w+)', meta.read_text(errors='replace'), re.M)
    if match:
        index[match[1]] = Path(str(meta)[:-5])
pending = list((ROOT/'Assets/_Project/Settings/Regions').glob('*.asset'))
seen = set()
while pending:
    source = pending.pop()
    if source in seen or not source.is_file():
        continue
    seen.add(source)
    copy(source)
    content = ''
    meta = Path(str(source) + '.meta')
    if meta.exists():
        content += meta.read_text(errors='replace')
    if source.suffix in ('.asset', '.prefab', '.mat', '.controller', '.anim', '.overrideController'):
        content += source.read_text(errors='replace')
    for guid in re.findall(r'guid: ([a-f0-9]{32})', content):
        if guid in index:
            pending.append(index[guid])
print(f'Staged {len(seen)} referenced assets in {STAGE}', flush=True)
