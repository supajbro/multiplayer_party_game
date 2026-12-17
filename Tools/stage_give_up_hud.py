"""Stage or install only the saved downed subtree; preserve all unrelated HUD objects."""
from pathlib import Path
import re,shutil,sys
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'.utmp/death-text-capture/Unity'
(STAGE/'Assets/Editor').mkdir(parents=True,exist_ok=True)
HUD=ROOT/'Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab'
CANVAS={'4075741000614359947','2106893226077155088','4021513223666509025','2334529977793865814'}
def blocks(path):
    return {re.match(r'--- !u!\d+ &(-?\d+)',b)[1]:b for b in re.split(r'(?=--- !u!)',path.read_text(encoding='utf-8-sig'))[1:]}
def subtree(data):
    selected=set();pending=['6422882894487145743']
    while pending:
        ident=pending.pop()
        if ident in selected or ident not in data:continue
        selected.add(ident)
        pending.extend(re.findall(r'\{fileID: (-?\d+)\}',re.sub(r'  m_Father:.*\n','',data[ident])))
    return selected
if '--install' in sys.argv:
    data=blocks(HUD);old=subtree(data);authored=blocks(STAGE/'Assets/InstalledDownedHud.prefab')
    # Existing IDs stay stable. The isolated canvas is never copied back.
    merged={i:authored[i] if i in old else b for i,b in data.items()}
    merged.update({i:b for i,b in authored.items() if i not in CANVAS and i not in data})
    assert all(i not in merged or i in old or i in CANVAS for i in authored if i in data)
    HUD.write_text('%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+''.join(merged.values()),encoding='utf-8')
    print('Installed editable downed panel; preserved unrelated HUD objects.')
    sys.exit()
data=blocks(HUD);selected=subtree(data)
for i in CANVAS:
    b=data[i]
    if i=='4075741000614359947':b=re.sub(r'  - component: \{fileID: (1594946457030477779|2354872804314929613)\}\n','',b)
    if i=='2106893226077155088':b=re.sub(r'  m_Children:.*?  m_Father:','  m_Children:\n  - {fileID: 6422882894487145743}\n  m_Father:',b,flags=re.S)
    data[i]=b;selected.add(i)
preview=STAGE/'Assets/InstalledDownedHud.prefab'
preview.write_text('%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+''.join(b for i,b in data.items() if i in selected),encoding='utf-8')
index={}
for meta in (ROOT/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: (\w+)',meta.read_text(errors='ignore'),re.M)
    if m:index[m[1]]=Path(str(meta)[:-5])
# Reuse existing isolated GUIDs instead of making duplicate imports.
existing={}
for meta in (STAGE/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: (\w+)',meta.read_text(errors='ignore'),re.M)
    if m:existing[m[1]]=Path(str(meta)[:-5])
pending=[ROOT/'Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset']
pending.extend(index[g] for g in re.findall(r'guid: ([a-f0-9]{32})',preview.read_text()) if g in index)
seen=set()
while pending:
    src=pending.pop()
    if src in seen or not src.is_file():continue
    seen.add(src);meta=Path(str(src)+'.meta');content=meta.read_text()
    guid=re.search(r'^guid: (\w+)',content,re.M)[1]
    dst=existing.get(guid,STAGE/src.relative_to(ROOT));dst.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(src,dst);shutil.copy2(meta,str(dst)+'.meta')
    if src.suffix in ('.asset','.mat','.shader'):content+=src.read_text(errors='ignore')
    pending.extend(index[g] for g in re.findall(r'guid: ([a-f0-9]{32})',content) if g in index)
# Shader includes and TMP Resources are implicit dependencies.
shutil.copytree(ROOT/'Assets/TextMesh Pro/Shaders',STAGE/'Assets/TextMesh Pro/Shaders',dirs_exist_ok=True)
shutil.copytree(ROOT/'Assets/TextMesh Pro/Resources',STAGE/'Assets/TextMesh Pro/Resources',dirs_exist_ok=True)
for script in ('GiveUpHudCapture',):
    shutil.copy2(ROOT/f'Tools/Unity/{script}.cs',STAGE/f'Assets/Editor/{script}.cs')
print('Staged',len(seen),'current dependencies')
