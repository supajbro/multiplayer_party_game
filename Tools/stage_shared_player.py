"""Stage current runtime code and player dependencies for isolated offline Unity checks."""
from pathlib import Path
import json
import re
import shutil
import sys
import subprocess
import uuid

ROOT = Path(__file__).resolve().parents[1]
STAGE = ROOT / (sys.argv[sys.argv.index('--stage') + 1] if '--stage' in sys.argv else '.utmp/shared-player-validation')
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

# Presentation services also run in the isolated play-mode test.
index = {}
for meta in (ROOT / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: (\w+)', meta.read_text(errors='replace'), re.M)
    if match:
        index[match[1]] = Path(str(meta)[:-5])
pending = [ROOT / rel for rel in (
    'Assets/_Project/Resources/PersistentAudio.asset',
    'Assets/_Project/Resources/UI/UIButtonAudioSettings.asset',
    'Assets/_Project/Resources/WeaponAudio/WeaponAudioSettings.asset',
    'Assets/_Project/Resources/Weapons/BalloonGun.asset',
    'Assets/_Project/Resources/Weapons/GnomeRailgun.asset',
    'Assets/TextMesh Pro/Resources/TMP Settings.asset',
    'Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab')]
if '--scripts-only' not in sys.argv:
    pending.extend(ROOT / rel for rel in (
        'Assets/_Project/Prefabs/Players/Player.prefab',
        'Assets/_Project/Prefabs/Players/WheeliePlayer.prefab',
        'Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab',
        'Assets/_Project/Prefabs/Player.prefab',
        'Assets/_Project/Resources/PlayerCharacters.asset'))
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
copy(ROOT / 'Assets/_Project/Scripts/Editor/SharedPlayerAuthoring.cs')
shutil.copy2(ROOT / 'Tools/Unity/SharedPlayerValidation.cs', STAGE / 'Assets/Editor/SharedPlayerValidation.cs')
for test in ('CameraCollisionTests', 'FlameCouchRideTests', 'SharedPlayerTestVisuals'):
    shutil.copy2(ROOT / ('Assets/_Project/Tests/Editor/' + test + '.cs'), STAGE / ('Assets/Editor/' + test + '.cs'))
# Original prefabs are isolated baselines; the hover variant points to the isolated original base.
head_player = subprocess.check_output(['git', 'show', 'HEAD:Assets/_Project/Prefabs/Players/Player.prefab'], cwd=ROOT, text=True)
has_original = 'PlayerCharacterAppearance' not in head_player
(STAGE / 'Logs/HasOriginalPlayerBaseline.txt').write_text('1' if has_original else '0')
if has_original:
    baseline_guid = None
    for original, baseline in [('Player', 'OriginalPlayerBaseline'), ('WheeliePlayer', 'OriginalWheelieBaseline'), ('HoverDeliveryPlayer', 'OriginalHoverBaseline')]:
        target = STAGE / ('Assets/_Project/Prefabs/Players/' + baseline + '.prefab')
        meta = Path(str(target) + '.meta')
        if not meta.exists():
            meta.write_text('fileFormatVersion: 2\nguid: ' + uuid.uuid4().hex + '\n')
        if original == 'Player':
            baseline_guid = re.search(r'guid: ([a-f0-9]{32})', meta.read_text()).group(1)
        content = subprocess.check_output(['git', 'show', 'HEAD:Assets/_Project/Prefabs/Players/' + original + '.prefab'], cwd=ROOT, text=True)
        if original == 'HoverDeliveryPlayer':
            content = content.replace('f6f46f4c366e46d4969817a026491b76', baseline_guid)
        target.write_text(content)
source = (ROOT / 'Assets/_Project/Tests/Editor/BaseballBatTests.cs').read_text()
method = source[source.index('        [TestCase("Player", false)]'):source.index('        [Test]\n        public void ThinWallBlocks')]
method = method.replace('BaseballBatAuthoring.AnimationFolder', '"Assets/_Project/Animations/BaseballBat"')
(STAGE / 'Assets/Editor/SharedCharacterAnimationTests.cs').write_text(
    'using System.Linq; using System.Reflection; using CouchGuys.Gameplay.Weapons; using CouchGuys.Player; using NUnit.Framework; using UnityEditor; using UnityEditor.Animations; using UnityEngine;\n'
    + 'namespace CouchGuys.Tests.Editor { public class SharedCharacterAnimationTests {\n' + method + '\n}}\n')
print(f'Staged {len(seen)} shared player dependencies in {STAGE}', flush=True)
