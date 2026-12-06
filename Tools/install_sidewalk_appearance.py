"""Install the explicitly authored sidewalk assets from the isolated batch project.

Preserves the source scene and existing region settings; patches only the new reference.
Run only after AuthorSidewalkAppearance and ValidateSidewalkAppearance succeed.
"""
from pathlib import Path
import os
import re
import shutil

ROOT = Path(__file__).resolve().parents[1]
STAGE = Path(os.environ['TEMP']) / 'CouchGuysCatapultGameplay'
report = (STAGE / 'Logs/SidewalkValidation.txt').read_text()
assert report.count('PASS seed=') == 3 and 'GPU/frame-time' in report, 'Validation incomplete'

for folder in ['Assets/_Project/Art/Environment/Sidewalks',
               'Assets/_Project/Prefabs/Environment/Sidewalks']:
    source, destination = STAGE / folder, ROOT / folder
    assert not destination.exists(), f'Refusing to overwrite saved customizations: {destination}'
    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copytree(source, destination)
    shutil.copy2(Path(str(source) + '.meta'), Path(str(destination) + '.meta'))

settings = 'Assets/_Project/Settings/Environment/SuburbsSidewalkSettings.asset'
for relative in [settings, settings + '.meta',
    'Assets/_Project/Scripts/ProceduralGeneration/SuburbsSidewalkSettings.cs.meta',
    'Assets/_Project/Scripts/ProceduralGeneration/NeighbourhoodGenerator.SidewalkDetail.cs.meta',
    'Assets/_Project/Shaders/SuburbsSidewalk.shader.meta']:
    destination = ROOT / relative
    assert not destination.exists(), f'Refusing to overwrite {destination}'
    shutil.copy2(STAGE / relative, destination)

region = 'Assets/_Project/Settings/Regions/Region_Suburbs.asset'
reference = re.search(r'^  m_sidewalks: .+$', (STAGE / region).read_text(), re.M)[0]
path = ROOT / region
text = path.read_text()
assert '  m_sidewalks:' not in text
text = re.sub(r'(^  m_grass: .+$)', lambda match: match[0] + '\n' + reference, text, count=1, flags=re.M)
assert reference in text
path.write_text(text)

review = ROOT / 'Artifacts/SidewalkReview'
review.mkdir(parents=True, exist_ok=True)
for source in (STAGE / 'Logs').glob('Sidewalk_*.png'):
    shutil.copy2(source, review / source.name)
shutil.copy2(STAGE / 'Logs/SidewalkValidation.txt', review / 'SidewalkValidation.txt')
print('Installed saved sidewalk assets, configuration, and review captures.')
