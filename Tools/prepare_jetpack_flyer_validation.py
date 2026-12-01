"""Isolated offline authoring/validation. Does not open or modify the live Unity project."""
from pathlib import Path
import shutil,uuid
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'.utmp/jetpack-flyer-unity'
STAGE.mkdir(parents=True,exist_ok=True)
def copy(p):
    dest=STAGE/p.relative_to(ROOT);dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,dest)
if not (STAGE/'Assets').exists():
    shutil.copytree(ROOT/'.utmp/balloon-gameplay-unity/Assets',STAGE/'Assets',ignore=shutil.ignore_patterns('Editor','Tests','*.blend','*.blend1'))
    shutil.copytree(ROOT/'.utmp/balloon-gameplay-unity/Packages',STAGE/'Packages')
    shutil.copytree(ROOT/'ProjectSettings',STAGE/'ProjectSettings')
for p in (ROOT/'Assets/_Project/Scripts').rglob('*'):
    if p.is_file() and p.suffix in ('.cs','.meta','.asmdef') and not any(x in ('Editor','Tests') for x in p.relative_to(ROOT/'Assets/_Project/Scripts').parts):copy(p)
for name in ('JetpackFlyerSettings','JetpackFlyerController','JetpackFlyerSpawner'):
    p=ROOT/f'Assets/_Project/Scripts/Gameplay/Enemies/{name}.cs'
    meta=Path(str(p)+'.meta')
    if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,'CouchGuys/'+name).hex+'\n')
    copy(p);copy(meta)
files=['Assets/_Project/Resources/Equipment/Jetpack.asset',
 'Assets/_Project/Prefabs/Equipment/Jetpack/JetpackCube.prefab',
 'Assets/_Project/Prefabs/Equipment/Jetpack/JetpackPickup.prefab',
 'Assets/_Project/Prefabs/Equipment/Jetpack/JetpackFlightAudio.prefab',
 'Assets/_Project/Audio/Misc/sfxmint-jetpack-04.wav',
 'Assets/_Project/Models/Jetpack/CouchGuys_Jetpack.fbx',
 'Assets/_Project/Resources/SoloNetworkBootstrap.prefab',
 'Assets/_Project/Settings/NetworkSpawnablePrefabs.asset']
files += ['Assets/_Project/Prefabs/Players/'+n+'.prefab' for n in ('Player','WheeliePlayer','HoverDeliveryPlayer')]
files+=['Assets/_Project/Prefabs/Player.prefab']
for name in files:
    for p in (ROOT/name,ROOT/(name+'.meta')):
        if p.exists():copy(p)
(STAGE/'Assets/Editor').mkdir(parents=True,exist_ok=True)
for name in ('AuthorJetpackFlyer.cs','ValidateJetpackFlyer.cs','ValidateJetpackAudio.cs'):
    p=ROOT/'Tools/Unity'/name
    if p.exists():shutil.copy2(p,STAGE/'Assets/Editor'/name)
print(STAGE)
