"""Install only the validated shotgun prefab, retaining gameplay Inspector values."""
from pathlib import Path
import re,json,hashlib
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Artifacts/Character03Shotgun';STAGE=OUT/'BatchProject'
REL=Path('Assets/_Project/Prefabs/Enemies/Thief_Shotgun.prefab')
digest=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
validation=OUT/'UnityShotgunValidation.txt';grips=OUT/'GripValidation.txt'
assert validation.exists() and validation.read_text().count('PASS:')==3,'Finish Unity validation'
assert not (OUT/'UnityShotgunFailure.txt').exists(),'Resolve Unity failure'
assert grips.exists(),'Check wrist positions and rotations'
hashes=json.loads((OUT/'Before/PrefabHashes.json').read_text())
assert all(digest(ROOT/p)==h for p,h in hashes.items()),'An existing prefab changed during authoring'
old=(OUT/'Before/Thief_Shotgun.prefab').read_text();new=(STAGE/REL).read_text()
pattern=re.compile(r'^--- !u!\d+ &(-?\d+)(?: stripped)?\n.*?(?=^--- !u!|\Z)',re.M|re.S)
a={m[1]:m[0] for m in pattern.finditer(old)};b={m[1]:m[0] for m in pattern.finditer(new)}
root='3721535447601552465'
field=lambda text,name:re.search(r'^  '+re.escape(name)+r':[^\n]*(?:\n(?:    .*|  - .*))*',text,re.M)
normalize=lambda t:'\n'.join(line.rstrip() for line in t.splitlines())
replacements={}
for key,block in a.items():
    if block.splitlines()[1]!='MonoBehaviour:' or not re.search(r'^  m_GameObject: \{fileID: '+root+r'\}',block,re.M):continue
    assert key in b,'Root component lost'
    expected=block
    for name in ['m_animator','m_ragdoll','m_muzzle','m_heldWeaponRenderers']:
        before=field(expected,name);after=field(b[key],name)
        if before and after:expected=expected[:before.start()]+after[0]+expected[before.end():]
    for prop in re.findall(r'^  (\w+):',expected,re.M):
        expected_prop=field(expected,prop);actual=field(b[key],prop)
        assert actual and normalize(actual[0])==normalize(expected_prop[0]),'Gameplay setting changed: '+prop
    replacements[key]=expected
new=pattern.sub(lambda m:replacements.get(m[1],m[0]),new)
assert (ROOT/Path(str(REL)+'.meta')).read_bytes()==(STAGE/Path(str(REL)+'.meta')).read_bytes(),'Prefab GUID changed'
model=Path('Assets/_Project/Models/Thieves/Character03Thief/Armed/Character03_Thief_Shotgun.fbx')
assert digest(ROOT/model)==digest(STAGE/model),'Validated model differs from installed model'
assert 'guid: b2b48c8835b34a1e8f0fddd81130adf0' not in new,'Old model still referenced'
assert validation.stat().st_mtime>(STAGE/REL).stat().st_mtime,'Validation predates prefab save'
(ROOT/REL).write_text(new)
assert all(digest(ROOT/p)==h for p,h in hashes.items() if p!=REL.as_posix()),'Another prefab changed'
(OUT/'InstallationValidation.json').write_text(json.dumps({'prefab':REL.as_posix(),'prefab_guid_preserved':True,'root_gameplay_components_preserved':len(replacements),'other_prefabs_unchanged':True,'grip_validation':grips.read_text(),'prefab_sha256':digest(ROOT/REL)},indent=2))
print('Installed Character03 shotgun prefab;',len(replacements),'gameplay component blocks preserved; other prefabs unchanged.')
