"""Check installed sidewalk GUID references and parity with batch-authored assets."""
from pathlib import Path
import os
import re

ROOT = Path(__file__).resolve().parents[1]
STAGE = Path(os.environ['TEMP']) / 'CouchGuysCatapultGameplay'
files = []
for folder in ['Assets/_Project/Art/Environment/Sidewalks',
               'Assets/_Project/Prefabs/Environment/Sidewalks']:
    files.extend(p for p in (ROOT/folder).rglob('*') if p.is_file())
for name in ['NeighbourhoodGenerator.cs', 'NeighbourhoodGenerator.SidewalkDetail.cs',
             'NeighbourhoodGenerator.Driveways.cs', 'RegionDefinition.cs', 'SuburbsSidewalkSettings.cs']:
    files.append(ROOT/'Assets/_Project/Scripts/ProceduralGeneration'/name)
files.extend([ROOT/'Assets/_Project/Settings/Environment/SuburbsSidewalkSettings.asset',
              ROOT/'Assets/_Project/Shaders/SuburbsSidewalk.shader'])
for path in files:
    assert path.read_bytes() == (STAGE/path.relative_to(ROOT)).read_bytes(), f'Staged asset differs: {path}'

guids = set()
for meta in (ROOT/'Assets').rglob('*.meta'):
    match = re.search(r'^guid: ([a-f0-9]{32})', meta.read_text(errors='ignore'), re.M)
    if match: guids.add(match[1])
references = set()
for path in files:
    if path.suffix in ('.prefab', '.asset', '.mat'):
        references.update(re.findall(r'guid: ([a-f0-9]{32})', path.read_text(errors='ignore')))
assert references <= guids, f'Unresolved references: {references-guids}'
settings_guid = re.search(r'^guid: (\w+)',
    (ROOT/'Assets/_Project/Settings/Environment/SuburbsSidewalkSettings.asset.meta').read_text(), re.M)[1]
region = (ROOT/'Assets/_Project/Settings/Regions/Region_Suburbs.asset').read_text()
assert re.search(r'^  m_sidewalks: .*guid: '+settings_guid, region, re.M)
print(f'PASS: {len(files)} installed files match the batch project; {len(references)} asset GUID references resolve; Suburbs configuration assigned.')
