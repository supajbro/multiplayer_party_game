from pathlib import Path
import shutil, re, uuid, sys
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Temp/MediumCouchesAuthoring'
if '--promote' in sys.argv:
    folder=Path('Assets/_Project/Prefabs/VFX/Healing')
    for p in (STAGE/folder).rglob('*'):
        if p.is_file():
            dst=ROOT/p.relative_to(STAGE);dst.parent.mkdir(parents=True,exist_ok=True)
            # Only this task's explicitly authored folder is promoted, never player prefabs.
            shutil.copy2(p,dst)
    shutil.copy2(STAGE/Path(str(folder)+'.meta'),ROOT/Path(str(folder)+'.meta'))
    for p in (ROOT/'Assets/_Project/Settings/Healing').glob('*.asset'):
        before=p.read_text();staged=(STAGE/p.relative_to(ROOT)).read_text()
        if '  m_useEffectPrefab:' not in before:continue
        for field in ('m_useEffectPrefab','m_healEffectPrefab'):
            value=re.search(r'^  '+field+r': (.+)$',staged,re.M).group(1)
            before=re.sub(r'^  '+field+r': .+$',lambda _: '  '+field+': '+value,before,flags=re.M)
        p.write_text(before)
    print('Promoted two saved glow prefabs and four materials; updated only healing effect references.')
    sys.exit(0)
def copy(p):
    dst=STAGE/p.relative_to(ROOT);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,dst)
    meta=Path(str(p)+'.meta')
    if meta.exists():shutil.copy2(meta,Path(str(dst)+'.meta'))
for p in (ROOT/'Assets/_Project/Scripts').rglob('*.cs'):
    if 'Editor' not in p.relative_to(ROOT).parts:
        if not Path(str(p)+'.meta').exists():Path(str(p)+'.meta').write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n')
        copy(p)
index={}
for p in (ROOT/'Assets').rglob('*.meta'):
    match=re.search(r'^guid: (\w+)',p.read_text(errors='replace'),re.M)
    if match:index[match[1]]=Path(str(p)[:-5])
pending=[ROOT/'Assets/_Project/Prefabs/Players/Player.prefab']+list((ROOT/'Assets/_Project/Settings/Healing').glob('*.asset'))
seen=set()
while pending:
    p=pending.pop()
    if p in seen or not p.is_file():continue
    seen.add(p);copy(p)
    if p.suffix in ('.prefab','.asset','.mat','.controller','.anim','.overrideController'):
        for guid in re.findall(r'guid: ([a-f0-9]{32})',p.read_text(errors='replace')):
            if guid in index:pending.append(index[guid])
shader=ROOT/'Assets/_Project/Shaders/HealingGlow.shader'
if not Path(str(shader)+'.meta').exists():Path(str(shader)+'.meta').write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n')
copy(shader)
shutil.copy2(ROOT/'Tools/HealingGlowAuthoring.cs',STAGE/'Assets/Editor/HealingGlowAuthoring.cs')
print('Staged current runtime sources and',len(seen),'referenced assets')
