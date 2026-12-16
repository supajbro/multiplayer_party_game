from pathlib import Path
import shutil, uuid
ROOT=Path(__file__).resolve().parents[1]
for path in ['Assets/_Project/Scripts/ProceduralGeneration/TunnelPlayerBarrier.cs','Assets/_Project/Materials/Environment/Tunnel/TunnelDarkness.shader']:
 p=ROOT/(path+'.meta')
 if not p.exists(): p.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n')
source=(ROOT/'Tools/stage_rocket_tank.py').read_text()
source=source.replace('ROOT=Path(__file__).resolve().parents[1]', 'ROOT=Path('+repr(str(ROOT))+')')
source=source.replace('Artifacts/RocketThiefTank/BatchProject','Artifacts/TunnelFix/BatchProject')
source=source.replace("'Assets/_Project/Prefabs/Enemies/Thief_RocketLauncher.prefab','Assets/_Project/Prefabs/Enemies/RocketThiefTank.prefab'", "'Assets/_Project/Settings/Regions/Region_Suburbs.asset','Assets/_Project/Resources/Region_Suburbs_Menu.asset','Assets/_Project/Materials/Environment/Tunnel/TunnelDarkness.shader','Assets/_Project/Prefabs/Vehicles/TrafficCar.prefab'")
source=source.replace('IntegrateRocketThiefTank.cs','AuthorTunnelFix.cs')
exec(compile(source,'stage_tunnel_fix','exec'))
for name in ['QualitySettings.asset']:
 shutil.copy2(ROOT/'ProjectSettings'/name,STAGE/'ProjectSettings'/name)
# Include local networking/plugin code and shader includes, which are not GUID dependencies.
for p in (ROOT/'Assets').rglob('*'):
 if not p.is_file() or p.suffix not in ('.cs','.dll','.asmdef','.rsp','.shader','.hlsl','.cginc'):continue
 rel=p.relative_to(ROOT).as_posix()
 if '/_Project/Scripts/Editor/' in rel or '/_Project/Tests/' in rel:continue
 copy(p)
shutil.copy2(ROOT/'ProjectSettings/ProjectSettings.asset',STAGE/'ProjectSettings/ProjectSettings.asset')
# Explicitly copy authoring files needed by this batch only.
for name in ['TunnelAuthoring.cs']:
 shutil.copy2(ROOT/'Assets/_Project/Scripts/Editor'/name,STAGE/'Assets/Editor'/name)
print('Tunnel fix ready:',STAGE)
