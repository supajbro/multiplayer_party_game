from pathlib import Path
import re, shutil, uuid, json

root = Path(__file__).resolve().parents[1]
stage = root/'Temp/RailgunGameplay'
if not (stage/'Packages/manifest.json').exists():
    for folder in ('Assets/Editor','Packages','ProjectSettings','Logs'):
        (stage/folder).mkdir(parents=True,exist_ok=True)
    dependencies=json.loads((root/'Packages/manifest.json').read_text())['dependencies']
    for package in list(dependencies):
        if package.startswith('com.unity.modules.'): continue
        local=root/'Packages'/package
        cached=sorted((root/'Library/PackageCache').glob(package+'@*'))
        if local.is_dir(): dependencies[package]='file:'+local.as_posix()
        elif cached: dependencies[package]='file:'+cached[0].as_posix()
    (stage/'Packages/manifest.json').write_text(json.dumps({'dependencies':dependencies},indent=2))
    shutil.copy2(root/'ProjectSettings/ProjectVersion.txt',stage/'ProjectSettings/ProjectVersion.txt')
transport=root/'Assets/ThirdParty/FishySteamworks'
if transport.exists():
    shutil.copytree(transport,stage/'Assets/ThirdParty/FishySteamworks',dirs_exist_ok=True)
capture=root/'Assets/CaptureAndPromote/Runtime'
if capture.exists():
    shutil.copytree(capture,stage/'Assets/CaptureRuntime',dirs_exist_ok=True)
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
    'Assets/_Project/Prefabs/Players/Player.prefab',
    'Assets/_Project/Prefabs/Players/WheeliePlayer.prefab',
    'Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab',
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
for name in ('AuthorBaseballBatRobotGameplay','ValidateBaseballBatRobot','ExportBatTelegraphRig','ImportBatTelegraph','ValidateBatSwingRuntime'):
    src=root/f'Tools/Unity/{name}.cs'
    if src.exists():shutil.copy2(src,stage/f'Assets/Editor/{name}.cs')
print(f'Staged runtime scripts and {len(seen)} prefab dependencies')
