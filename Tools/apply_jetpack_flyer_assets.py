"""Apply explicitly authored assets, preserving unrelated player prefab edits."""
from pathlib import Path
import re,shutil
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'.utmp/jetpack-flyer-unity'
def copy(relative,new=False):
    src=STAGE/relative;dst=ROOT/relative;dst.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(src,dst)
    if new:shutil.copy2(Path(str(src)+'.meta'),Path(str(dst)+'.meta'))
cube='Assets/_Project/Prefabs/Equipment/Jetpack/JetpackCube.prefab'
assert '--- !u!1 &100000' in (STAGE/cube).read_text()
assert '--- !u!4 &400000' in (STAGE/cube).read_text()
copy(cube)
copy('Assets/_Project/Prefabs/AI/JetpackFlyer.prefab',True)
copy('Assets/_Project/Resources/Equipment/JetpackFlyers.asset',True)
cube_guid='5d508c5ff5f7446fa9ba09a1585fa812'
for relative in ['Assets/_Project/Prefabs/Players/'+n+'.prefab' for n in ('Player','WheeliePlayer','HoverDeliveryPlayer')]+['Assets/_Project/Prefabs/Player.prefab']:
    src=(STAGE/relative).read_text();dst=(ROOT/relative).read_text()
    for block in re.findall(r'^--- !u!1001 &\d+\n.*?(?=^--- |\Z)',src,re.M|re.S):
        if f'm_SourcePrefab: {{fileID: 100100000, guid: {cube_guid}, type: 3}}' not in block:continue
        header=block.splitlines()[0]
        pattern=re.escape(header)+r'\n.*?(?=^--- |\Z)'
        matches=list(re.finditer(pattern,dst,re.M|re.S));assert len(matches)==1,(relative,header)
        old=matches[0].group()
        assert cube_guid in old
        dst=dst[:matches[0].start()]+block+dst[matches[0].end():]
    (ROOT/relative).write_text(dst)
relative='Assets/_Project/Prefabs/Equipment/Jetpack/JetpackPickup.prefab'
source=(STAGE/relative).read_text();dest=(ROOT/relative).read_text()
pattern=r'^--- !u!65 &\d+\n.*?(?=^--- |\Z)'
new=re.search(pattern,source,re.M|re.S)[0];old=re.search(pattern,dest,re.M|re.S)[0]
for key in ('m_Size','m_Center'):
    value=re.search(r'^  '+key+r': .+$',new,re.M)[0]
    old=re.sub(r'^  '+key+r': .+$',value,old,flags=re.M)
dest=re.sub(pattern,lambda _:old,dest,count=1,flags=re.M|re.S);(ROOT/relative).write_text(dest)
entry=(STAGE/'JetpackFlyerNetworkEntry.txt').read_text().strip()
guid=re.search(r'guid: (\w+)',entry)[1]
for relative in ('Assets/_Project/Settings/NetworkSpawnablePrefabs.asset','Assets/DefaultPrefabObjects.asset'):
    path=ROOT/relative;content=path.read_text()
    if guid not in content:path.write_text(content.rstrip()+'\n  '+entry+'\n')
print('Applied reviewed prefabs, targeted mount overrides, pickup bounds and network registration.')
