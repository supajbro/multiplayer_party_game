"""Check the HUD addition against the committed prefab without changing any assets."""
from pathlib import Path
import re
import subprocess

root=Path(__file__).resolve().parents[1]
rel='Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab'
old=subprocess.check_output(['git','show','HEAD:'+rel],cwd=root).decode('utf-8')
new=(root/rel).read_text(encoding='utf-8')
def blocks(s):
    entries=list(re.finditer(r'--- !u!(\d+) &(\d+)(?: stripped)?\n(.*?)(?=--- !u!|\Z)',s,re.S))
    result={m[2]:m[3] for m in entries}
    assert len(result)==len(entries), 'Duplicate file IDs'
    return result
a,b=blocks(old),blocks(new)
changed={i for i in a if a[i]!=b.get(i)}
assert changed=={'2106893226077155088','2354872804314929613'},changed
assert a['2106893226077155088']==b['2106893226077155088'].replace('  - {fileID: 8867100001}\n','')
view=b['2354872804314929613']
view=re.sub(r'  m_truckHealthPanel:.*?(?=  m_hideInVehicle:)', '',view,flags=re.S)
assert view==a['2354872804314929613'], 'Unexpected existing HUD binding change'
for match in re.finditer(r'\{fileID: (\d+)\}',new):
    assert match[1]=='0' or match[1] in b, 'Missing local reference '+match[1]
assert 'm_Name: TruckHealthPanel\n' in new
print('PASS: All existing HUD objects, positions, visibility, ammo bindings and minimap serialized blocks are unchanged.')
print('PASS: Only root child list and additive view bindings changed; no duplicate IDs or missing local references.')
