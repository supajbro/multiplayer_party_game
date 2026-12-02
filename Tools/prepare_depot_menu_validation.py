"""Stage menu authoring without opening or writing through the live Unity Editor."""
import re
import shutil
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
STAGE = ROOT / '.utmp/depot-menu-unity'

def copy(path):
    target = STAGE / path.relative_to(ROOT)
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(path, target)

new_scripts = list((ROOT / 'Assets/_Project/Scripts/UI').glob('Depot*.cs'))
new_scripts += [ROOT / 'Assets/_Project/Scripts/Editor/DepotMenuAuthoring.cs', ROOT / 'Assets/_Project/Scripts/Editor/DepotMenuValidation.cs']
for script in new_scripts:
    meta = Path(str(script) + '.meta')
    if not meta.exists():
        meta.write_text('fileFormatVersion: 2\nguid: ' + uuid.uuid4().hex + '\n', encoding='utf-8')

for directory in ['ProjectSettings', 'Packages']:
    (STAGE / directory).mkdir(parents=True, exist_ok=True)
for path in (ROOT / 'ProjectSettings').glob('*'):
    if path.is_file(): copy(path)
# Existing task-local manifests resolve packages to the installed read-only cache.
manifest = ROOT / '.utmp/balloon-gameplay-unity/Packages/manifest.json'
shutil.copy2(manifest, STAGE / 'Packages/manifest.json')

guid_paths = {}
for meta in (ROOT / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: ([a-f0-9]{32})', meta.read_text(encoding='utf-8-sig', errors='ignore'), re.M)
    if match: guid_paths[match[1]] = Path(str(meta)[:-5])

pending = [ROOT / 'Assets/Scenes/MainMenu.unity', ROOT / 'Assets/_Project/Resources/PlayerCharacters.asset',
           ROOT / 'Assets/_Project/Resources/SteamMultiplayerBootstrap.prefab',
           ROOT / 'Assets/_Project/Resources/UI/UIButtonAudioSettings.asset',
           ROOT / 'Assets/_Project/Concepts/logo.png',
           ROOT / 'Assets/_Project/Audio/UI/floraphonic-casual-click-pop-ui-5-262124.mp3']
pending += list((ROOT / 'Assets/_Project/Art/Fonts/Barlow_Semi_Condensed').glob('*'))
pending += list((ROOT / 'Assets').rglob('*.cs'))
pending += list((ROOT / 'Assets').rglob('*.asmdef'))
pending += list((ROOT / 'Assets').rglob('*.dll'))
pending += list((ROOT / 'Assets/TextMesh Pro').rglob('*'))
# Serialized renderer configuration is needed to render the actual depot scene.
for path in (ROOT / 'ProjectSettings').glob('*.asset'):
    for guid in re.findall(r'guid: ([a-f0-9]{32})', path.read_text(encoding='utf-8-sig', errors='ignore')):
        if guid in guid_paths: pending.append(guid_paths[guid])

seen = set()
while pending:
    path = pending.pop()
    if path in seen or not path.is_file(): continue
    seen.add(path)
    for file in (path, Path(str(path) + '.meta')):
        if not file.is_file(): continue
        copy(file)
        if file.suffix.lower() in {'.prefab', '.unity', '.asset', '.mat', '.controller', '.anim', '.overridecontroller', '.meta', '.spriteatlas', '.asmdef'}:
            for guid in re.findall(r'guid: ([a-f0-9]{32})', file.read_text(encoding='utf-8-sig', errors='ignore')):
                if guid in guid_paths: pending.append(guid_paths[guid])
# This unrelated legacy editor hook tries to build absent enemy art on entering
# Play mode. Disable that hook only in the isolated copy; never change the project.
thief_builder = STAGE / 'Assets/_Project/Scripts/Editor/ThiefPrefabBuilder.cs'
thief_builder.write_text(thief_builder.read_text(encoding='utf-8-sig').replace(
    '[InitializeOnLoadMethod]', '// Unrelated automatic authoring disabled in the menu-only validation copy.'), encoding='utf-8')
print(f'Staged {len(seen)} source assets in {STAGE}')
