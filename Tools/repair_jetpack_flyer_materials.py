from pathlib import Path
import re
import shutil

ROOT = Path(__file__).resolve().parents[1]
prefab = ROOT / 'Assets/_Project/Prefabs/AI/JetpackFlyer.prefab'
text = prefab.read_text(encoding='utf-8')
white = '{fileID: 2100000, guid: 777decd3b9c2b3d4da786cee619490c4, type: 2}'
dark = '{fileID: 2100000, guid: ce662f1579d945248814428984d27af5, type: 2}'
cyan = '{fileID: 2100000, guid: 8cd44b80a94356c387b2189574a4d6a4, type: 2}'
for renderer, materials in [('8881633007609579514', [dark, cyan]), ('933894059129111798', [dark, white, cyan]), ('8650224114986785619', [dark, cyan])]:
    pattern = r'(--- !u!23 &' + renderer + r'\nMeshRenderer:.*?  m_Materials:\n)(.*?)(  m_StaticBatchInfo:)'
    match = re.search(pattern, text, re.S)
    assert match, renderer
    slots = ''.join('  - ' + material + '\n' for material in materials)
    text = text[:match.start(2)] + slots + text[match.end(2):]
prefab.write_text(text, encoding='utf-8', newline='\n')

# Refresh only the reviewed prefab's dependency closure in the disposable project.
stage = ROOT / '.utmp/jetpack-flyer-unity'
index = {}
for meta in (ROOT / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: (\w+)', meta.read_text(encoding='utf-8'), re.M)
    if match:
        index[match[1]] = Path(str(meta)[:-5])
pending = [prefab]
seen = set()
while pending:
    path = pending.pop()
    if path in seen or not path.is_file():
        continue
    seen.add(path)
    dest = stage / path.relative_to(ROOT)
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(path, dest)
    content = ''
    meta = Path(str(path) + '.meta')
    if meta.exists():
        shutil.copy2(meta, Path(str(dest) + '.meta'))
        content += meta.read_text(encoding='utf-8')
    if path.suffix in ('.prefab', '.asset', '.mat', '.shader', '.controller'):
        content += path.read_text(encoding='utf-8')
    for guid in re.findall(r'guid: (\w+)', content):
        if guid in index:
            pending.append(index[guid])
shutil.copy2(ROOT / 'Tools/Unity/ReviewJetpackFlyerMaterials.cs', stage / 'Assets/Editor/ReviewJetpackFlyerMaterials.cs')
for path in (ROOT / 'Assets/_Project/Scripts').rglob('*'):
    if path.is_file() and not any(part in ('Editor', 'Tests') for part in path.relative_to(ROOT / 'Assets/_Project/Scripts').parts):
        dest = stage / path.relative_to(ROOT)
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, dest)
print(f'Repaired jetpack material slots; staged {len(seen)} dependencies.')
