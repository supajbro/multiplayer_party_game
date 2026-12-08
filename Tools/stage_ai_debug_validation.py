"""Stage runtime and saved prefab dependencies for isolated headless AI debug checks."""
from pathlib import Path
import json
import os
import re
import shutil

ROOT = Path(__file__).resolve().parents[1]
STAGE = Path(os.environ['TEMP']) / 'CouchGuysAITeammatesDebugValidation'
for folder in ('Assets/Editor', 'Packages', 'ProjectSettings', 'Logs'):
    (STAGE / folder).mkdir(parents=True, exist_ok=True)

def copy(path):
    target = STAGE / path.relative_to(ROOT)
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(path, target)
    meta = Path(str(path) + '.meta')
    if meta.exists():
        shutil.copy2(meta, str(target) + '.meta')

for path in (ROOT / 'Assets').rglob('*'):
    if not path.is_file() or path.suffix not in ('.cs', '.asmdef', '.dll', '.rsp', '.shader', '.hlsl', '.cginc'):
        continue
    if '/Editor/' in path.as_posix() or '/Tests/' in path.as_posix():
        continue
    copy(path)

guids = {}
for meta in (ROOT / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: ([a-f0-9]{32})', meta.read_text(errors='ignore'), re.M)
    if match:
        guids[match[1]] = Path(str(meta)[:-5])
seen = set()
def dependency(path):
    if path in seen or not path.is_file():
        return
    seen.add(path)
    copy(path)
    if path.suffix in ('.prefab', '.asset', '.mat', '.controller', '.overrideController', '.anim'):
        for guid in re.findall(r'guid: ([a-f0-9]{32})', path.read_text(errors='ignore')):
            if guid in guids:
                dependency(guids[guid])

for name in ('SoloNetworkBootstrap', 'SteamMultiplayerBootstrap'):
    dependency(ROOT / f'Assets/_Project/Resources/{name}.prefab')
for name in ('ProjectVersion.txt', 'TagManager.asset', 'ProjectSettings.asset'):
    copy(ROOT / 'ProjectSettings' / name)
shutil.copy2(ROOT / 'Tools/Unity/ValidateAITeammateDebugMenu.cs', STAGE / 'Assets/Editor/ValidateAITeammateDebugMenu.cs')

cache = {}
for path in list((ROOT / 'Library/PackageCache').glob('*/package.json')) + list((ROOT / 'Packages').glob('*/package.json')):
    data = json.loads(path.read_text(encoding='utf-8-sig'))
    cache[data['name']] = (path.parent, data)
deps = {}
def package(name, version):
    if name in deps:
        return
    if name in cache:
        path, data = cache[name]
        deps[name] = 'file:' + path.as_posix()
        for child, ver in data.get('dependencies', {}).items():
            package(child, ver)
    else:
        deps[name] = version
for name, version in json.loads((ROOT / 'Packages/manifest.json').read_text())['dependencies'].items():
    if name not in ('com.unity.collab-proxy', 'com.unity.ide.rider', 'com.unity.ide.visualstudio', 'com.unity.multiplayer.center'):
        package(name, version)
(STAGE / 'Packages/manifest.json').write_text(json.dumps({'dependencies': deps}, indent=2))
print(f'Staged {len(seen)} assets at {STAGE}', flush=True)
