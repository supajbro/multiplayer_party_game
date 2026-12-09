from pathlib import Path
import re, shutil, uuid

root = Path(__file__).resolve().parents[1]
stage = root/'Temp/RailgunGameplay'
assert (stage/'Packages/manifest.json').exists()
scripts = root/'Assets/_Project/Scripts'
for path in scripts.rglob('*'):
    if not path.is_file() or any(p in ('Editor','Tests') for p in path.relative_to(scripts).parts): continue
    if path.suffix == '.cs' and not Path(str(path)+'.meta').exists():
        Path(str(path)+'.meta').write_text(f'fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n')
    dst=stage/path.relative_to(root); dst.parent.mkdir(parents=True,exist_ok=True); shutil.copy2(path,dst)
    if path.suffix=='.cs': shutil.copy2(str(path)+'.meta',str(dst)+'.meta')
index={}
for path in (root/'Assets').rglob('*.meta'):
    match=re.search(r'^guid: (\w+)',path.read_text(errors='ignore'),re.M)
    if match:index[match[1]]=Path(str(path)[:-5])
pending=[root/p for p in (
    'Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab',
    'Assets/_Project/Resources/Weapons/BaseballBatAssets.asset',
    'Assets/_Project/Prefabs/Vehicles/Truck.prefab')]
seen=set()
while pending:
    path=pending.pop()
    if path in seen or not path.is_file():continue
    seen.add(path)
    if path.suffix=='.cs':continue
    dst=stage/path.relative_to(root);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,dst)
    meta=Path(str(path)+'.meta');data=''
    if meta.exists():shutil.copy2(meta,str(dst)+'.meta');data+=meta.read_text(errors='ignore')
    if path.suffix in ('.prefab','.asset','.mat','.controller','.overrideController'):data+=path.read_text(errors='ignore')
    for guid in re.findall(r'guid: (\w+)',data):
        if guid in index:pending.append(index[guid])
for name in ('AuthorBaseballBatRobotGameplay','ValidateBaseballBatRobot'):
    src=root/f'Tools/Unity/{name}.cs'
    if src.exists():shutil.copy2(src,stage/f'Assets/Editor/{name}.cs')
print(f'Staged runtime scripts and {len(seen)} prefab dependencies')
