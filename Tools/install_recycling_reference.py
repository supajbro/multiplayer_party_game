"""Install only the explicitly authored guidance update and its reference-style assets."""
from pathlib import Path
import hashlib
import json
import re
import shutil

root = Path(__file__).resolve().parents[1]
stage = root / 'Temp/Depot02SurfaceConversion'
report = stage / 'Logs/RecyclingReferenceBuild.txt'
assert report.read_text().startswith('PASS:')
assert (stage / 'Logs/RecyclingGuidanceValidation.txt').read_text().startswith('PASS:')
for item in json.loads((stage / 'Logs/RecyclingReferenceBefore.json').read_text(encoding='utf-8-sig')):
    path = Path(item['Path'])
    assert hashlib.sha256(path.read_bytes()).hexdigest().upper() == item['Hash'], f'Unexpected change: {path}'

relative = Path('Assets/_Project/Prefabs/World/Depot02Details/RecyclingGuidance.prefab')
before = (root / relative).read_text()
after = (stage / relative).read_text()
root_id = '9203788433897596357'
assert re.search(r'^--- !u!4 &' + root_id + r'$', before, re.M)
assert re.search(r'^--- !u!4 &' + root_id + r'$', after, re.M), 'Root transform must retain its existing fileID'
assert (root / (str(relative)+'.meta')).read_bytes() == (stage / (str(relative)+'.meta')).read_bytes()
assets = Path('Assets/_Project/Generated/Depot02/RecyclingGuidance/ReferenceStyle')
assert not (root / assets).exists()
shutil.copytree(stage / assets, root / assets)
shutil.copy2(stage / (str(assets)+'.meta'), root / (str(assets)+'.meta'))
shutil.copy2(stage / relative, root / relative)
artifacts = root / 'Artifacts/RecyclingGuidance'
artifacts.mkdir(parents=True, exist_ok=True)
shutil.copy2(stage / 'Logs/RecyclingGuidancePreview.png', artifacts / 'ReferenceStyle.png')
shutil.copy2(stage / 'Logs/RecyclingGuidanceValidation.txt', artifacts / 'ReferenceStyleValidation.txt')
(artifacts / 'ReferenceStyleBuild.txt').write_text(report.read_text() + '\nVerified unchanged hashes for RecyclingBin.prefab and depot_02.prefab. Guidance prefab GUID and root fileID preserved.\n')
print((artifacts / 'ReferenceStyleBuild.txt').read_text())
