"""Install only the shared-player assets that passed the isolated Unity checks."""
from pathlib import Path
import re
import shutil

ROOT = Path(__file__).resolve().parents[1]
STAGE = ROOT / '.utmp/shared-player-validation'
report = STAGE / 'Logs/SharedPlayerRuntime.txt'
if not (STAGE / 'Logs/SharedPlayerSuccess.txt').exists() or not report.exists() or 'PASS: ALL CHECKS COMPLETED' not in report.read_text():
    raise SystemExit('Run Tools/run-shared-player.ps1 successfully before installing.')
for relative in (
    'Assets/_Project/Scripts/Player/PlayerCharacterAppearance.cs',
    'Assets/_Project/Scripts/Player/PlayerCharacterVisual.cs',
    'Assets/_Project/Scripts/Player/PlayerCharacterVisualBindings.cs',
    'Assets/_Project/Scripts/Networking/NeighbourhoodPlayerSpawner.cs',
    'Assets/_Project/Scripts/Editor/SharedPlayerAuthoring.cs',
):
    if (ROOT / relative).read_bytes() != (STAGE / relative).read_bytes():
        raise SystemExit('Validated source differs from the project: ' + relative)

assets = [
    'Assets/_Project/Prefabs/Players/Player.prefab',
    'Assets/_Project/Prefabs/Players/WheeliePlayer.prefab',
    'Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab',
    'Assets/_Project/Resources/PlayerCharacters.asset',
]
folder = Path('Assets/_Project/Prefabs/Players/Visuals')
assets.extend(str(p.relative_to(STAGE)).replace('\\', '/') for p in (STAGE / folder).glob('*.prefab'))
for relative in assets:
    source, target = STAGE / relative, ROOT / relative
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text('\n'.join(line.rstrip() for line in source.read_text().splitlines()) + '\n', encoding='utf-8')
    if Path(str(source) + '.meta').exists():
        shutil.copy2(str(source) + '.meta', str(target) + '.meta')
shutil.copy2(str(STAGE / folder) + '.meta', str(ROOT / folder) + '.meta')
# Preserve the Unity-generated metadata of the new editor authoring script.
editor = 'Assets/_Project/Scripts/Editor/SharedPlayerAuthoring.cs.meta'
shutil.copy2(STAGE / editor, ROOT / editor)

# The compatibility variants keep their asset GUIDs; update the changed component file IDs.
for relative in ('Assets/DefaultPrefabObjects.asset', 'Assets/_Project/Settings/NetworkSpawnablePrefabs.asset'):
    path = ROOT / relative
    text = path.read_text(encoding='utf-8-sig')
    for line in (STAGE / 'Logs/SharedPlayerCompatibility.txt').read_text().splitlines():
        guid, file_id = line.split(':')
        text = re.sub(r'\{fileID: -?\d+, guid: ' + re.escape(guid) + r', type: 3\}',
                      '{fileID: ' + file_id + ', guid: ' + guid + ', type: 3}', text)
    path.write_text(text, encoding='utf-8')
output = ROOT / 'Logs/SharedPlayer'
output.mkdir(parents=True, exist_ok=True)
for name in ('SharedPlayerAssets.txt', 'SharedPlayerRuntime.txt', 'SharedPlayerCompatibility.txt', 'SharedPlayerPresentation.txt', 'SharedPlayerBaseline.txt'):
    shutil.copy2(STAGE / 'Logs' / name, output / name)
print('Installed shared player, three saved visuals, character catalog, compatibility variants, and registry references.')
