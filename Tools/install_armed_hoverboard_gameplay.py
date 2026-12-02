"""Install validated gameplay assets while retaining existing prefab customizations."""
from pathlib import Path
import os, json, hashlib, shutil, re
ROOT=Path(__file__).resolve().parents[1]
PROJECT=Path(os.environ['TEMP'])/'CouchGuysArmedHoverboardGameplay'
report=(PROJECT/'Logs/armed-hoverboard-validation.txt').read_text()
assert 'COMPLETE:' in report and 'FAIL:' not in report,'Gameplay validation must pass before installing'
for relative,digest in json.loads((PROJECT/'OriginalHashes.json').read_text()).items():
    assert hashlib.sha256((ROOT/relative).read_bytes()).hexdigest()==digest,'Original asset changed: '+relative
new_paths=['Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab',
           'Assets/Settings/Vehicles/ArmedMagneticHoverboardSettings.asset',
           'Assets/_Project/Settings/Shop/armed_hoverboard.asset',
           'Assets/_Project/Settings/Shop/armed_hoverboard_purchase.asset']
for relative in new_paths:
    assert not (ROOT/relative).exists(),'Refusing to overwrite '+relative
for relative in new_paths:
    for suffix in ['', '.meta']:
        target=ROOT/(relative+suffix);target.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(PROJECT/(relative+suffix),target)
# Patch only the catalogue replacement and the appended network registration.
# Everything else in these shared assets remains byte-for-byte intact.
item_meta=(PROJECT/'Assets/_Project/Settings/Shop/armed_hoverboard.asset.meta').read_text()
new_guid=re.search(r'^guid: (\w+)',item_meta,re.M)[1]
old_guid=re.search(r'^guid: (\w+)',(ROOT/'Assets/_Project/Settings/Shop/magnetic_hoverboard.asset.meta').read_text(),re.M)[1]
catalogue=ROOT/'Assets/_Project/Resources/Shop/DeliveryManagerShop.asset'
content=catalogue.read_text();assert content.count(old_guid)==1
catalogue.write_text(content.replace(old_guid,new_guid))
meta=(ROOT/'Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab.meta').read_text()
prefab_guid=re.search(r'^guid: (\w+)',meta,re.M)[1]
staged=(PROJECT/'Assets/_Project/Settings/NetworkSpawnablePrefabs.asset').read_text()
line=next(line for line in staged.splitlines() if prefab_guid in line)
collection=ROOT/'Assets/_Project/Settings/NetworkSpawnablePrefabs.asset'
content=collection.read_text();assert prefab_guid not in content
# The serialized list is the final field in this ScriptableObject.
assert content.rstrip().splitlines()[-1].lstrip().startswith('- {fileID:')
collection.write_text(content.rstrip()+'\n'+line+'\n')
(ROOT/'ArtSource/Vehicles/ArmedHoverboard/GameplayValidation.txt').write_text(report)
print('Installed separate gameplay prefab and settings; swapped shop at 8,000; registered network spawning. Original assets unchanged.')
