"""Stage visual dependencies only; never modifies the player or shared source assets."""
from pathlib import Path
import re, json, shutil, hashlib

root = Path(__file__).resolve().parents[1]
stage = root / '.utmp/baseballbat-robot-unity'
for folder in ('Assets/Editor', 'Packages', 'ProjectSettings', 'Logs'):
    (stage / folder).mkdir(parents=True, exist_ok=True)
index = {}
for meta in (root / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: ([a-f0-9]{32})', meta.read_text(errors='ignore'), re.M)
    if match: index[match[1]] = Path(str(meta)[:-5])
pending = [root / p for p in (
    'Assets/_Project/Prefabs/Players/Player.prefab',
    'Assets/_Project/Prefabs/Weapons/BaseballBat/BaseballBat.prefab',
    'Assets/_Project/Art/RobotFace/RobotCRTDisplay.mat',
    'Assets/_Project/Materials/Vehicles/ThiefTruck/TT01_CabMagenta.mat',
    'Assets/_Project/Materials/Vehicles/ThiefTruck/TT01_CargoPurple.mat',
    'Assets/_Project/Materials/Vehicles/ThiefTruck/TT01_Yellow.mat')]
seen, hashes = set(), {}
allowed = {'.prefab','.fbx','.anim','.controller','.overrideController','.mask','.mat','.png','.jpg','.tga','.shader','.hlsl','.cginc'}
while pending:
    src = pending.pop()
    if src in seen or not src.is_file() or src.suffix not in allowed: continue
    seen.add(src)
    dst = stage / src.relative_to(root)
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    hashes[str(src.relative_to(root))] = hashlib.sha256(src.read_bytes()).hexdigest()
    meta = Path(str(src)+'.meta')
    data = ''
    if meta.exists():
        shutil.copy2(meta, str(dst)+'.meta')
        data += meta.read_text(errors='ignore')
    if src.suffix in {'.prefab','.mat','.controller','.overrideController','.shader'}:
        data += re.sub(r'--- !u!114 .*?(?=--- !u!|\Z)', '', src.read_text(errors='ignore'), flags=re.S)
    for guid in re.findall(r'guid: ([a-f0-9]{32})', data):
        if guid in index: pending.append(index[guid])
shutil.copy2(root/'Tools/Unity/AuthorBaseballBatRobot.cs', stage/'Assets/Editor/AuthorBaseballBatRobot.cs')
shutil.copy2(root/'ProjectSettings/ProjectVersion.txt', stage/'ProjectSettings/ProjectVersion.txt')
shutil.copy2(root/'ProjectSettings/ProjectSettings.asset', stage/'ProjectSettings/ProjectSettings.asset')
deps = json.loads((root/'.utmp/jetpack-flyer-unity/Packages/manifest.json').read_text())['dependencies']
deps = {k:v for k,v in deps.items() if k.startswith('com.unity.modules.') or k in ('com.unity.render-pipelines.universal','com.unity.ugui')}
(stage/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps}, indent=2))
(stage/'source-hashes.json').write_text(json.dumps(hashes, indent=2))
print(f'Staged {len(seen)} visual assets at {stage}')
