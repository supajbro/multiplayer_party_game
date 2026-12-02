"""Install only the validated new visual assets, preserving their generated GUIDs."""
from pathlib import Path
import os, shutil, hashlib, json

ROOT=Path(__file__).resolve().parents[1]
PROJECT=Path(os.environ['TEMP'])/'CouchGuysArmedHoverboardAuthoring'
validation=(PROJECT/'Validation.txt').read_text()
assert 'ARMED_HOVERBOARD_PASSED' in validation
model='Assets/_Project/Models/Vehicles/ArmedHoverboard'
materials='Assets/_Project/Materials/Vehicles/ArmedHoverboard'
prefab='Assets/_Project/Prefabs/Vehicles/ArmedHoverboard.prefab'
paths=[Path(model+'.meta'),Path(model+'/ArmedHoverboard.fbx.meta'),Path(materials+'.meta'),Path(prefab),Path(prefab+'.meta')]
paths+=list(p.relative_to(PROJECT) for p in (PROJECT/materials).glob('*') if p.is_file())
assert (PROJECT/model/'ArmedHoverboard.fbx').read_bytes()==(ROOT/model/'ArmedHoverboard.fbx').read_bytes()
for relative in paths:
    target=ROOT/relative
    assert not target.exists(),f'Refusing to overwrite {target}'
for relative in paths:
    target=ROOT/relative
    target.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(PROJECT/relative,target)
source=ROOT/'ArtSource/Vehicles/ArmedHoverboard'
shutil.copy2(PROJECT/'Validation.txt',source/'UnityValidation.txt')
report=json.loads((source/'ModelReport.json').read_text())
assert hashlib.sha256((ROOT/'Assets/_Project/Models/Hoverboard/magnetic_hoverboard.blend').read_bytes()).hexdigest()==report['original_sha256']
print(f'Installed {len(paths)} new files. Original hoverboard source hash unchanged.')
print(validation)
