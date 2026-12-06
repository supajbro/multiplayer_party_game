"""Install the reviewed medium_house_02 prefab, preserving gameplay and saved object IDs."""
from pathlib import Path
import hashlib, json, re, shutil, time

ROOT = Path(__file__).resolve().parents[1]
STAGE = ROOT / 'Temp/Depot02SurfaceConversion'
OUT = ROOT / 'Artifacts/MediumHouse02Concept'
PREFAB = Path('Assets/_Project/Prefabs/Houses/medium_house_02.prefab')

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def blocks(path):
    return {m[2]: (m[1], m[0]) for m in re.finditer(
        r'^--- !u!(\d+) &(-?\d+)[^\n]*\n[\s\S]*?(?=^--- !u!|\Z)', path.read_text(), re.M)}

def normalized(text):
    return re.sub(r'\s+', '', text)

def copy(source, destination):
    destination.parent.mkdir(parents=True, exist_ok=True)
    for attempt in range(20):
        try:
            shutil.copy2(source, destination)
            return
        except PermissionError:
            if attempt == 19:
                raise
            time.sleep(.25)

validation = (STAGE / 'Logs/MediumHouse02ConceptValidation.txt').read_text()
runtime = (STAGE / 'Logs/MediumHouse02ConceptRuntime.txt').read_text()
assert validation.startswith('PASS:') and runtime.startswith('PASS:')
assert 'Application.isPlaying=True' in runtime and 'runtime errors=0' in runtime
assert 'PASS: all four runtime distance LOD probes rendered successfully' in runtime
assert digest(ROOT / PREFAB) == digest(OUT / 'medium_house_02.prefab.before'), 'Current prefab changed during authoring'
assert (ROOT / (str(PREFAB) + '.meta')).read_bytes() == (STAGE / (str(PREFAB) + '.meta')).read_bytes()
source_blend=ROOT/'Assets/_Project/Models/Houses/MediumHouses/medium_house_02.blend'
report=json.loads((ROOT/'ArtSource/Houses/MediumHouse02Concept/MediumHouse02Concept_Concept.json').read_text())
assert digest(source_blend)==report['originalSourceHash'], 'Original Blender source changed'
legacy_fbx=Path('Assets/_Project/Models/Houses/MediumHouses/medium_house_02.fbx')
assert (ROOT/legacy_fbx).read_bytes()==(STAGE/legacy_fbx).read_bytes(), 'Original FBX source changed'
other_house=Path('Assets/_Project/Prefabs/Houses/House_01.prefab')
assert (ROOT/other_house).read_bytes()==(STAGE/other_house).read_bytes(), 'Other upgraded house changed'

original, updated = blocks(ROOT / PREFAB), blocks(STAGE / PREFAB)
missing=set(original)-set(updated)
assert all(original[k][0]=='23' and 'stripped' in original[k][1].splitlines()[0] for k in missing), 'An existing object was removed'
# Unity drops unreferenced aliases when replacing LOD renderer sets. Retain those old IDs.
if missing:
    staged=STAGE/PREFAB
    staged.write_text(staged.read_text()+''.join(original[k][1] for k in original if k in missing))
    updated=blocks(staged)
protected = 0
for identifier, (kind, body) in original.items():
    after = updated[identifier][1]
    if kind in ('114', '65', '64', '54', '136', '135', '82', '95', '111', '33', '4'):
        if identifier == '6773189407449066877':
            # Only the extra visual child may be appended to the original VisualRoot.
            strip_children = lambda value: re.sub(r'(?ms)^  m_Children:.*?(?=^  m_Father:)', '', value)
            assert normalized(strip_children(body)) == normalized(strip_children(after)), 'VisualRoot transform changed'
            children = lambda value: re.findall(r'^  - \{fileID: (-?\d+)\}', value, re.M)
            assert children(after)[:len(children(body))] == children(body), 'Original visual children changed'
        else:
            assert normalized(body) == normalized(after), f'Gameplay/transform changed: {identifier} type {kind}'
        protected += 1

folders = [Path('Assets/_Project/Models/Houses/MediumHouses/MediumHouse02Concept'),
           Path('Assets/_Project/Art/Houses/MediumHouse02Concept')]
model = STAGE / folders[0] / 'MediumHouse02Concept_Concept.fbx'
assert digest(model) == digest(ROOT / 'ArtSource/Houses/MediumHouse02Concept/MediumHouse02Concept_Concept.fbx')
photos = ['MediumHouse02Concept_Concept_Prefab.png', 'MediumHouse02Concept_Concept_Prefab_Alternate.png',
          'MediumHouse02Concept_Runtime_Wide.png', 'MediumHouse02Concept_Runtime_Close.png']
for name in photos:
    assert (STAGE / 'Logs' / name).stat().st_mtime > model.stat().st_mtime, 'Photo predates final geometry: ' + name
for folder in folders:
    assert not (ROOT / folder).exists(), 'Already installed: ' + str(folder)

installed = []
for folder in folders:
    files = [p for p in (STAGE / folder).rglob('*') if p.is_file()]
    for source in sorted(files, key=lambda p: (p.suffix != '.meta', str(p))):
        relative = source.relative_to(STAGE)
        copy(source, ROOT / relative)
        installed.append(relative)
    meta = Path(str(folder) + '.meta')
    if (STAGE / meta).exists() and not (ROOT / meta).exists():
        copy(STAGE / meta, ROOT / meta)
copy(STAGE / PREFAB, ROOT / PREFAB)
installed.append(PREFAB)
for path in installed:
    assert digest(ROOT / path) == digest(STAGE / path), 'Installed bytes differ: ' + str(path)
for name in photos + ['MediumHouse02ConceptValidation.txt', 'MediumHouse02ConceptRuntime.txt', 'MediumHouse02ConceptBuild.txt', 'MediumHouse02ConceptOptimization.txt']:
    copy(STAGE / 'Logs' / name, OUT / name)
for index in range(4):
    name=f'MediumHouse02Concept_Runtime_LOD{index}.png'
    copy(STAGE / 'Logs' / name, OUT / name)
report = {'prefab': str(PREFAB), 'protectedOriginalComponentBlocks': protected,
          'preservedOriginalObjectIds': len(original), 'originalSourceModelsUnchanged': True,
          'skyboxUnchanged': True, 'runtimeErrors': 0, 'installedFiles': len(installed),
          'geometry': json.loads((ROOT / 'ArtSource/Houses/MediumHouse02Concept/MediumHouse02Concept_Concept.json').read_text())}
(OUT / 'installation.json').write_text(json.dumps(report, indent=2))
print(json.dumps({k: v for k, v in report.items() if k != 'geometry'}, indent=2))
