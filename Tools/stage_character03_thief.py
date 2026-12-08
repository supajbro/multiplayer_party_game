"""Isolate Character03 visual prefab authoring and import validation."""
from pathlib import Path
import json,re,shutil,hashlib
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Artifacts/Character03Thief/BatchProject'
for folder in ['Assets/Editor','Packages','ProjectSettings']:(STAGE/folder).mkdir(parents=True,exist_ok=True)
index={}
for meta in (ROOT/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: (\w+)',meta.read_text(errors='ignore'),re.M)
    if m:index[m[1]]=Path(str(meta)[:-5])
seen=set()
def copy(p):
    if p in seen or not p.is_file():return
    seen.add(p);target=STAGE/p.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,target)
    meta=Path(str(p)+'.meta');text=''
    if meta.exists():shutil.copy2(meta,str(target)+'.meta');text=meta.read_text(errors='ignore')
    if p.suffix in ['.mat','.asset','.controller','.overrideController','.prefab']:text+=p.read_text(errors='ignore')
    for g in re.findall(r'guid: ([a-f0-9]{32})',text):
        if g in index:copy(index[g])
for p in (ROOT/'Assets/_Project/Models/Thieves/Character03Thief').rglob('*'):
    if p.is_file() and p.suffix!='.meta':copy(p)
for p in (ROOT/'Assets/_Project/Animations/Thieves/Character01').glob('*.controller'):copy(p)
shutil.copy2(ROOT/'Tools/Unity/AuthorCharacter03Thief.cs',STAGE/'Assets/Editor/AuthorCharacter03Thief.cs')
shutil.copy2(ROOT/'ProjectSettings/ProjectVersion.txt',STAGE/'ProjectSettings/ProjectVersion.txt')
cache={}
for p in (ROOT/'Library/PackageCache').glob('*/package.json'):
    data=json.loads(p.read_text(encoding='utf-8'));cache[data['name']]=(p.parent,data)
deps={}
def package(n,v):
    if n in deps:return
    if n in cache:
        p,data=cache[n];deps[n]='file:'+p.as_posix()
        for child,version in data.get('dependencies',{}).items():package(child,version)
    else:deps[n]=v
package('com.unity.render-pipelines.universal','17.3.0')
for n in ['animation','imageconversion','physics','imgui']:package('com.unity.modules.'+n,'1.0.0')
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
existing={str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for folder in ['Assets/_Project/Prefabs/Enemies','Assets/_Project/Models/Thieves/Character01Thief','Assets/_Project/Models/Thieves/Character02Thief'] for p in (ROOT/folder).rglob('*') if p.is_file()}
(STAGE.parent/'ExistingAssets.json').write_text(json.dumps(existing,indent=2))
print('Staged',len(seen),'assets;',len(deps),'packages')
