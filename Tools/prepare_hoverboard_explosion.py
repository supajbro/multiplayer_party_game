"""Explicit serialized authoring: reuse WarFX's smoke emitter with the existing URP smoke material."""
from pathlib import Path
import re
import uuid

root = Path(__file__).resolve().parents[1]
target = root/'Assets/_Project/Prefabs/VFX/HoverboardExplosionSmoke.prefab'
def guid(path):
    meta = Path(str(path)+'.meta')
    if not meta.exists():
        meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n')
    return re.search(r'^guid: (\w+)',meta.read_text(),re.M)[1]

if not target.exists():
    source = (root/'Assets/ThirdParty/JMO Assets/WarFX/_Effects/Explosions/WFX_ExplosiveSmoke Small.prefab').read_text()
    blocks = re.split(r'(?=^--- !u!)',source,flags=re.M)
    smoke = blocks[0]+''.join(b for b in blocks[1:] if re.match(r'--- !u!\d+ &(100002|400002|19800002|19900002)\n',b))
    assert len(re.findall(r'^--- !u!',smoke,re.M)) == 4
    smoke = smoke.replace('m_Name: Smoke','m_Name: HoverboardExplosionSmoke').replace('m_Father: {fileID: 400006}','m_Father: {fileID: 0}')
    smoke = smoke.replace('lengthInSec: 1.5','lengthInSec: 0.9').replace('cullingMode: 1','cullingMode: 3')
    smoke = smoke.replace('guid: c4934188b933304409ce48e07d589342','guid: a4ec2fe944dae6548a6401523ec0f388')
    def scalar(text, prop, maximum, minimum=None):
        pattern = r'(^    '+prop+r':\n.*?^      scalar: )[^\n]+'
        text,count = re.subn(pattern,lambda m:m[1]+str(maximum),text,count=1,flags=re.M|re.S)
        assert count == 1, prop
        if minimum is not None:
            pattern = r'(^    '+prop+r':\n.*?^      minScalar: )[^\n]+'
            text,count = re.subn(pattern,lambda m:m[1]+str(minimum),text,count=1,flags=re.M|re.S)
            assert count == 1
        return text
    smoke = scalar(smoke,'startLifetime',3.2,2.3)
    smoke = scalar(smoke,'startSpeed',1.3)
    smoke = scalar(smoke,'startSize',2.7,1.5)
    smoke = scalar(smoke,'rateOverTime',30)
    smoke = smoke.replace('maxColor: {r: 0.7254902, g: 0.7254902, b: 0.7254902, a: 0.69411767}',
                          'maxColor: {r: 0.3, g: 0.43, b: 0.5, a: 0.5}')
    target.write_text(smoke)
smoke_guid = guid(target)
settings = root/'Assets/Settings/Vehicles/ArmedMagneticHoverboardSettings.asset'
text = settings.read_text()
text = re.sub(r'  BlastVisualDuration: [^\n]+','  BlastVisualDuration: 1.8',text)
if '  BlastGrowthDuration:' not in text:
    fields = f'''  BlastGrowthDuration: 0.9
  BlastSmokePrefab: {{fileID: 100002, guid: {smoke_guid}, type: 3}}
  BlastSmokeLifetime: 6
  ShotVoicePrefab: {{fileID: 8200000, guid: 8d6f218ffe3af513b0e594741f024229, type: 3}}
  ShotClips:
'''
    for clip in sorted((root/'Assets/_Project/Audio/Hoverboard/Gun').glob('*.ogg')):
        fields += f'  - {{fileID: 8300000, guid: {guid(clip)}, type: 3}}\n'
    fields += '  ShotVolume: 0.8\n'
    text = text.replace('  BlastKnockback:',fields+'  BlastKnockback:')
settings.write_text(text)
print('Saved explosion smoke prefab and armed hoverboard explosion/audio settings.')
