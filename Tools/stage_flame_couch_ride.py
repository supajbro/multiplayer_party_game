"""Refresh the existing isolated gameplay-validation project without opening the Editor."""
from pathlib import Path
import shutil
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'.utmp/vehicle-combat-validation'
assert (STAGE/'ProjectSettings/ProjectVersion.txt').exists()
shutil.copy2(ROOT/'Packages/manifest.json',STAGE/'Packages/manifest.json')
for cached in (ROOT/'Library/PackageCache').glob('com.unity.cinemachine@*'):
 shutil.copytree(cached,STAGE/'Packages/com.unity.cinemachine',dirs_exist_ok=True)
for src in (ROOT/'Assets').rglob('*'):
 if src.is_file() and src.suffix in {'.cs','.asmdef','.asmref','.dll','.rsp'}:
  dst=STAGE/src.relative_to(ROOT);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,dst)
  meta=Path(str(src)+'.meta')
  if meta.exists():shutil.copy2(meta,str(dst)+'.meta')
for rel in ['Assets/_Project/Scripts','Assets/_Project/Tests','Assets/_Project/Models/FlameCouch','Assets/_Project/Settings/Vehicles','Assets/_Project/Settings/Regions','Assets/_Project/Art/UI/VehicleShop','Assets/_Project/Prefabs/Vehicles/VFX','Assets/_Project/Prefabs/Equipment/Jetpack']:
 shutil.copytree(ROOT/rel,STAGE/rel,dirs_exist_ok=True,ignore=shutil.ignore_patterns('*.blend','*.blend1','*.blend.meta','Review','Review.meta'))
for rel in ['Assets/_Project/Prefabs/Player.prefab','Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Resources/SoloNetworkBootstrap.prefab','Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab','Assets/_Project/Prefabs/World/depot_02.prefab','Assets/_Project/Prefabs/World/UphillExitRestriction.prefab','Assets/_Project/Settings/Shop/flamecouch_purchase.asset','Assets/_Project/Settings/Shop/flamecouch.asset','Assets/_Project/Settings/NetworkSpawnablePrefabs.asset','Assets/DefaultPrefabObjects.asset']:
 for suffix in ['', '.meta']:
  src=ROOT/(rel+suffix);dst=STAGE/(rel+suffix);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,dst)
print(STAGE)

# Dependencies used by the exhaust smoke and vehicle impact probe.
for rel in ['Assets/_Project/Prefabs/Vehicles/TrafficCar.prefab','Assets/_Project/Prefabs/Vehicles/Truck.prefab','Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab','Assets/_Project/Materials/Equipment/JetpackSmoke.mat','Assets/_Project/Shaders/JetpackSmoke.shader','Assets/ThirdParty/JMO Assets/WarFX/Desktop/Textures/Smoke/WFX_T_SmokeLoopAlpha.tga']:
 for suffix in ['', '.meta']:
  src=ROOT/(rel+suffix);dst=STAGE/(rel+suffix);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,dst)
