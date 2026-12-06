"""Validate saved feedback references and audio without opening Unity."""
from pathlib import Path
import re, wave, struct
ROOT=Path(__file__).resolve().parents[2]
checks=[]
def check(condition,message):
 assert condition,message
 checks.append('PASS: '+message)
def read(p):return p.read_text(encoding='utf-8-sig')
def guid(p):return re.search(r'^guid: (\w+)',read(Path(str(p)+'.meta')),re.M)[1]
config=ROOT/'Assets/_Project/Resources/Feedback/GameFeel.asset'
settings_guid=guid(config)
player_script=guid(ROOT/'Assets/_Project/Scripts/Feedback/PlayerGameFeel.cs')
for relative in ['Assets/_Project/Prefabs/Player.prefab','Assets/_Project/Prefabs/Players/Player.prefab','Assets/_Project/Prefabs/Players/WheeliePlayer.prefab']:
 p=ROOT/relative;s=read(p)
 chunks=re.split(r'(?=^--- !u!)',s,flags=re.M)
 blocks={int(re.match(r'--- !u!\d+ &(-?\d+)',x)[1]):x for x in chunks if x.startswith('--- !u!')}
 check(len(blocks)==len(chunks)-1,relative+' has unique serialized file IDs')
 feel=next(b for b in blocks.values() if player_script in b)
 motion=int(re.search(r'm_cameraMotion: \{fileID: (\d+)',feel)[1])
 camera=int(re.search(r'm_camera: \{fileID: (\d+)',feel)[1])
 camera_go=int(re.search(r'm_GameObject: \{fileID: (\d+)',blocks[camera])[1])
 camera_transform=int(re.search(r'component: \{fileID: (\d+)',blocks[camera_go])[1])
 parent=int(re.search(r'm_Father: \{fileID: (\d+)',blocks[motion])[1])
 check(settings_guid in feel and f'm_Father: {{fileID: {motion}}}' in blocks[camera_transform] and
  f'- {{fileID: {camera_transform}}}' in blocks[motion] and f'- {{fileID: {motion}}}' in blocks[parent],
  relative+' has reciprocal camera hierarchy links and the saved configuration')
for name in ['Truck','Flamecouch','ThiefGetawayTruck','MagneticHoverboard','ArmedMagneticHoverboard']:
 s=read(ROOT/('Assets/_Project/Prefabs/Vehicles/'+name+'.prefab'))
 check(re.search(r'm_gameFeel: \{fileID: 11400000, guid: '+settings_guid,s) is not None,name+' references saved feedback settings')
for folder in ['Scripts/Feedback','Prefabs/Feedback','Audio/GameFeel','Art/Feedback','Resources/Feedback']:
 for p in (ROOT/'Assets/_Project'/folder).rglob('*'):
  if p.is_file() and p.suffix!='.meta':check(Path(str(p)+'.meta').exists(),str(p.relative_to(ROOT))+' preserves a GUID')
for p in (ROOT/'Assets/_Project/Audio/GameFeel').glob('*.wav'):
 with wave.open(str(p),'rb') as w:
  frames=w.readframes(w.getnframes()); samples=struct.unpack('<'+'h'*(len(frames)//2),frames)
  check(w.getnchannels()==1 and w.getframerate()==44100 and max(abs(x) for x in samples)<32767,p.stem+' is valid unclipped mono PCM')
  if p.stem=='DrivingWind':check(abs(samples[0]-samples[-1])<10,'Wind loop has a quiet continuous seam')
out=ROOT/'Artifacts/GameFeel';out.mkdir(parents=True,exist_ok=True)
(out/'SerializationValidation.txt').write_text('\n'.join(checks)+'\n')
print(f'{len(checks)} serialization/audio checks passed.')
