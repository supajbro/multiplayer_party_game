"""Install only the reviewed gameplay prefab/config/controller and append its network registration."""
from pathlib import Path
import re, shutil

root=Path(__file__).resolve().parents[1]
stage=root/'Temp/RailgunGameplay'
validation=(stage/'Logs/BaseballBatRobotValidation.txt').read_text()
assert 'FAIL' not in validation and 'PASS Dead target cleans up its pursuer' in validation, 'Gameplay validation must pass before installation'
paths=[
    'Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab',
    'Assets/_Project/Resources/BaseballBatRobotSettings.asset',
    'Assets/_Project/Animations/Enemies/BaseballBat_Robot/BaseballBat_Robot.controller',
]
for relative in paths:
    src=stage/relative;dst=root/relative
    assert src.exists(),src
    source_meta=Path(str(src)+'.meta');dest_meta=Path(str(dst)+'.meta')
    if dest_meta.exists():
        assert re.search(r'^guid: (\w+)',source_meta.read_text(),re.M)[1]==re.search(r'^guid: (\w+)',dest_meta.read_text(),re.M)[1],relative
    shutil.copy2(src,dst)
    if not dest_meta.exists():shutil.copy2(source_meta,dest_meta)
prefab=root/paths[0]
guid=re.search(r'^guid: (\w+)',Path(str(prefab)+'.meta').read_text(),re.M)[1]
network_guid=re.search(r'^guid: (\w+)',(root/'Packages/com.firstgeargames.fishnet/Runtime/Object/NetworkObject/NetworkObject.cs.meta').read_text(),re.M)[1]
network_block=next(b for b in re.split(r'(?=--- !u!)',prefab.read_text()) if f'guid: {network_guid},' in b)
file_id=re.search(r'--- !u!114 &(-?\d+)',network_block)[1]
for relative in ('Assets/_Project/Settings/NetworkSpawnablePrefabs.asset','Assets/DefaultPrefabObjects.asset'):
    path=root/relative;data=path.read_text()
    if f'guid: {guid},' not in data:
        entries=list(re.finditer(r'^  - \{fileID: .*$',data,re.M));assert entries,relative
        end=entries[-1].end()
        data=data[:end]+f'\n  - {{fileID: {file_id}, guid: {guid}, type: 3}}'+data[end:]
        path.write_text(data,newline='\n')
output=root/'Artifacts/BaseballBat_Robot'
shutil.copy2(stage/'Logs/BaseballBatRobotValidation.txt',output/'GameplayValidation.txt')
shutil.copy2(stage/'Logs/BaseballBatRobotAuthoring.txt',output/'GameplayAuthoring.txt')
print('Installed enemy gameplay assets with preserved GUIDs and appended both network spawnable lists.')
