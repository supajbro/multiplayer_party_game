"""Copy only actor prefabs and their serialized dependencies into the isolated validation project.
Run with Python, or Blender --background --python when Python is not on PATH.
"""
import re, shutil, json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'.utmp/balloon-gameplay-unity'
guid_paths={}
for meta in (ROOT/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: ([a-f0-9]{32})',meta.read_text(encoding='utf-8-sig',errors='ignore'),re.M)
    if m:guid_paths[m[1]]=Path(str(meta)[:-5])
roots=['Assets/_Project/Prefabs/Couch.prefab','Assets/_Project/Prefabs/Vehicles/Sled.prefab',
       'Assets/_Project/Prefabs/Vehicles/Truck.prefab','Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab',
       'Assets/_Project/Prefabs/Vehicles/ThiefGetawayTruck.prefab','Assets/_Project/Prefabs/Enemies/Thief.prefab',
       'Assets/_Project/Prefabs/Enemies/RogueCar.prefab','Assets/_Project/Prefabs/Players/Player.prefab',
       'Assets/_Project/Resources/WeaponAudio/WeaponAudioSettings.asset']
pending=[ROOT/p for p in roots];seen=set();total=0
while pending:
    p=pending.pop()
    if p in seen or not p.is_file():continue
    seen.add(p)
    for file in (p,Path(str(p)+'.meta')):
        if not file.is_file():continue
        dest=STAGE/file.relative_to(ROOT);dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(file,dest);total+=file.stat().st_size
        if file.suffix in ('.prefab','.asset','.mat','.controller','.anim','.overrideController','.meta'):
            for guid in re.findall(r'guid: ([a-f0-9]{32})',file.read_text(encoding='utf-8-sig',errors='ignore')):
                if guid in guid_paths:pending.append(guid_paths[guid])
print(json.dumps({'copied_assets':len(seen),'bytes':total}))
