"""Install only the explicitly authored Character03 visual prefabs/controllers."""
from pathlib import Path
import hashlib,json,shutil
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Artifacts/Character03Thief';STAGE=OUT/'BatchProject'
report=OUT/'UnityValidation.txt'
assert report.exists() and report.read_text().count('PASS:')==4,'Finish batch validation first'
assert not (OUT/'UnityFailure.txt').exists(),'Resolve batch failure first'
before=json.loads((OUT/'ExistingAssets.json').read_text())
digest=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert all(digest(ROOT/p)==h for p,h in before.items()),'An existing thief asset changed during authoring'
installed=[]
for rel in ['Assets/_Project/Prefabs/Enemies/Character03','Assets/_Project/Animations/Thieves/Character03']:
    source=STAGE/rel;target=ROOT/rel
    assert not target.exists(),'Preserve existing Character03 Inspector edits before reinstalling'
    shutil.copytree(source,target);shutil.copy2(str(source)+'.meta',str(target)+'.meta')
    installed.extend(str(p.relative_to(ROOT)) for p in target.rglob('*') if p.is_file())
assert all(digest(ROOT/p)==h for p,h in before.items()),'An existing thief asset changed'
(OUT/'InstallationValidation.json').write_text(json.dumps({'existing_thief_assets_unchanged':True,'installed':installed,'unity_validation':report.read_text()},indent=2))
print('Installed four Character03 visual prefabs and matching animation overrides. Existing thief assets preserved.')
