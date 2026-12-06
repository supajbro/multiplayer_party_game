"""Install the reviewed saved House_02 asset without changing gameplay or the sky."""
from pathlib import Path
import hashlib, json, re, shutil, time

ROOT = Path(__file__).resolve().parents[1]
STAGE = ROOT / 'Temp/Depot02SurfaceConversion'
OUT = ROOT / 'Artifacts/House02Concept'
PREFAB = Path('Assets/_Project/Prefabs/Houses/House_02.prefab')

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

validation = (STAGE / 'Logs/House02ConceptValidation.txt').read_text()
runtime = (STAGE / 'Logs/House02ConceptRuntime.txt').read_text()
assert validation.startswith('PASS:') and runtime.startswith('PASS:')
assert 'Application.isPlaying=True' in runtime and 'runtime errors=0' in runtime
assert digest(ROOT / PREFAB) == digest(OUT / 'House_02.prefab.before'), 'Current prefab changed during authoring'
assert (ROOT / (str(PREFAB) + '.meta')).read_bytes() == (STAGE / (str(PREFAB) + '.meta')).read_bytes()
for source in ('small_house_01.fbx', 'small_house_01.blend'):
    assert digest(ROOT / 'Assets/_Project/Models/Houses/SmallHouses' / source) == digest(OUT / (source + '.before'))

original, updated = blocks(ROOT / PREFAB), blocks(STAGE / PREFAB)
assert not set(original) - set(updated), 'An existing saved object ID was removed'
protected = 0
for identifier, (kind, body) in original.items():
    after = updated[identifier][1]
    if kind in ('114', '65', '64', '54', '136', '135', '82', '95', '111', '33', '4'):
        if identifier == '200001':
            # Only the extra visual child may be appended to the original VisualRoot.
            strip_children = lambda value: re.sub(r'(?ms)^  m_Children:.*?(?=^  m_Father:)', '', value)
            assert normalized(strip_children(body)) == normalized(strip_children(after)), 'VisualRoot transform changed'
            children = lambda value: re.findall(r'^  - \{fileID: (-?\d+)\}', value, re.M)
            assert children(after)[:len(children(body))] == children(body), 'Original visual children changed'
        else:
            assert normalized(body) == normalized(after), f'Gameplay/transform changed: {identifier} type {kind}'
        protected += 1

folders = [Path('Assets/_Project/Models/Houses/SmallHouses/House02Concept'),
           Path('Assets/_Project/Art/Houses/House02Concept')]
model = STAGE / folders[0] / 'House02_Concept.fbx'
assert digest(model) == digest(ROOT / 'ArtSource/Houses/House02Concept/House02_Concept.fbx')
photos = ['House02_Concept_Prefab.png', 'House02_Concept_Prefab_Alternate.png',
          'House02_Concept_Runtime_ConceptAngle.png', 'House02_Concept_Runtime_Close.png']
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
for name in photos + ['House02ConceptValidation.txt', 'House02ConceptRuntime.txt', 'House02ConceptBuild.txt']:
    copy(STAGE / 'Logs' / name, OUT / name)
report = {'prefab': str(PREFAB), 'protectedOriginalComponentBlocks': protected,
          'preservedOriginalObjectIds': len(original), 'originalSourceModelsUnchanged': True,
          'skyboxUnchanged': True, 'runtimeErrors': 0, 'installedFiles': len(installed),
          'geometry': json.loads((ROOT / 'ArtSource/Houses/House02Concept/House02_Concept.json').read_text())}
(OUT / 'installation.json').write_text(json.dumps(report, indent=2))
print(json.dumps({k: v for k, v in report.items() if k != 'geometry'}, indent=2))
