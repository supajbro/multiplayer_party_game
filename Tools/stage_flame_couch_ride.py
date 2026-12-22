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
for rel in ['Assets/_Project/Scripts','Assets/_Project/Tests','Assets/_Project/Models/FlameCouch','Assets/_Project/Settings/Vehicles','Assets/_Project/Settings/Regions','Assets/_Project/Art/UI/VehicleShop','Assets/_Project/Prefabs/Vehicles/VFX','Assets/_Project/Prefabs/Equipment/Jetpack','Assets/_Project/Prefabs/Enemies','Assets/_Project/Settings/Thieves']:
 shutil.copytree(ROOT/rel,STAGE/rel,dirs_exist_ok=True,ignore=shutil.ignore_patterns('*.blend','*.blend1','*.blend.meta','Review','Review.meta'))
for rel in ['Assets/_Project/Prefabs/Player.prefab','Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Resources/SoloNetworkBootstrap.prefab','Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab','Assets/_Project/Prefabs/World/depot_02.prefab','Assets/_Project/Prefabs/World/UphillExitRestriction.prefab','Assets/_Project/Settings/Shop/flamecouch_purchase.asset','Assets/_Project/Settings/Shop/flamecouch.asset','Assets/_Project/Settings/NetworkSpawnablePrefabs.asset','Assets/DefaultPrefabObjects.asset']:
 for suffix in ['', '.meta']:
  src=ROOT/(rel+suffix);dst=STAGE/(rel+suffix);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,dst)
for rel in ['Assets/_Project/Prefabs/Environment/Tunnel/CouchGuys_SummitTunnel.prefab',
            'Assets/_Project/Resources/Feedback/GameFeel.asset',
            'Assets/_Project/Prefabs/Feedback/GameFeelOverlay.prefab']:
 for suffix in ['', '.meta']:
  dst=STAGE/(rel+suffix);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(ROOT/(rel+suffix),dst)
print(STAGE)

for clip in ['spaceEngine_003.ogg', 'freesound_community-thrusters_loopwav-14699.mp3']:
 for suffix in ['', '.meta']:
  rel='Assets/_Project/Audio/Engine/'+clip+suffix
  dst=STAGE/rel;dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(ROOT/rel,dst)

for rel in ['Assets/_Project/Resources/PersistentAudio.asset', 'Assets/_Project/Prefabs/Audio/PersistentAudioListener.prefab']:
 for suffix in ['', '.meta']:
  dst=STAGE/(rel+suffix);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(ROOT/(rel+suffix),dst)

# Dependencies used by the exhaust smoke and vehicle impact probe.
for rel in ['Assets/_Project/Prefabs/Vehicles/TrafficCar.prefab','Assets/_Project/Prefabs/Vehicles/Truck.prefab','Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab','Assets/_Project/Materials/Equipment/JetpackSmoke.mat','Assets/_Project/Shaders/JetpackSmoke.shader','Assets/ThirdParty/JMO Assets/WarFX/Desktop/Textures/Smoke/WFX_T_SmokeLoopAlpha.tga']:
 for suffix in ['', '.meta']:
  src=ROOT/(rel+suffix);dst=STAGE/(rel+suffix);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,dst)
