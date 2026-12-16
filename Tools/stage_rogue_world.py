from pathlib import Path
import re, uuid
ROOT=Path(__file__).resolve().parents[1]
for name in ['RogueCar.RoadTravel','RogueCarWorldPresentation']:
 p=ROOT/f'Assets/_Project/Scripts/Gameplay/Enemies/{name}.cs.meta'
 if not p.exists():p.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n')
# Reuse the project's offline dependency staging pattern with a dedicated batch project.
source=(ROOT/'Tools/stage_rocket_tank.py').read_text()
source=source.replace("ROOT=Path(__file__).resolve().parents[1]",'ROOT=Path('+repr(str(ROOT))+')')
source=source.replace('Artifacts/RocketThiefTank/BatchProject','Artifacts/RogueCarWorld/BatchProject')
source=source.replace("'Assets/_Project/Prefabs/Enemies/Thief_RocketLauncher.prefab','Assets/_Project/Prefabs/Enemies/RocketThiefTank.prefab'", "'Assets/_Project/Prefabs/Enemies/RogueCar.prefab','Assets/_Project/Settings/Delivery/RogueCarSettings_HardDelivery.asset','Assets/_Project/Audio/Car/truck_horn.wav','Assets/_Project/Audio/Car/CouchGuys_Car_Engine_Seamless_Loop.wav'")
source=source.replace('IntegrateRocketThiefTank.cs','AuthorRogueCarWorld.cs')
exec(compile(source,'stage_rogue_world','exec'))
import shutil
shutil.copy2(ROOT/'ProjectSettings/QualitySettings.asset',ROOT/'Artifacts/RogueCarWorld/BatchProject/ProjectSettings/QualitySettings.asset')
for path in (ROOT/'Assets/_Project/Settings').rglob('*Rogue*Settings*.asset'):
 text=path.read_text(); text=re.sub(r'^  MaxSpawnsPerDelivery:.*\n','',text,flags=re.M)
 if 'MinimumSpawnDistance:' not in text and path.parent.name=='Delivery':
  text+='  MinimumSpawnDistance: 45\n  DepotClearance: 20\n  DepotExitGrace: 8\n  RoadArrivalDistance: 24\n  RoadArrivalSpeed: 10\n'
 if path.name=='RogueCarSettings_HardDelivery.asset':text=text.replace('  MaxActiveCars: 10','  MaxActiveCars: 3')
 path.write_text(text)
 # Keep staged settings current as well.
 staged=ROOT/'Artifacts/RogueCarWorld/BatchProject'/path.relative_to(ROOT)
 if staged.exists():staged.write_text(text)
print('Rogue world staged; active limit 3, unlimited spawns per delivery.')
