from pathlib import Path
import re,shutil,json
ROOT=Path.cwd();STAGE=ROOT/'Temp/GameFeelAuthoring'
# Local package paths avoid fetching package revisions or changing the user's manifest.
packages={}
for p in list((ROOT/'Library/PackageCache').glob('*/package.json')) + list((ROOT/'Packages').glob('*/package.json')):
 info=json.loads(p.read_text(encoding='utf-8-sig'));packages[info['name']]=(p.parent,info)
deps={};pending=list(json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'])
while pending:
 name=pending.pop()
 if name in deps:continue
 if name in packages:
  folder,info=packages[name];deps[name]='file:'+folder.as_posix();pending.extend(info.get('dependencies',{}))
 else:deps[name]='1.0.0'
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
def copy(p):
 q=STAGE/p.relative_to(ROOT);q.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,q)
 m=Path(str(p)+'.meta')
 if m.exists():shutil.copy2(m,Path(str(q)+'.meta'))
for directory in ['Assets/_Project/Scripts','Assets/ThirdParty/FishySteamworks','Assets/CaptureAndPromote/Runtime']:
 for p in (ROOT/directory).rglob('*'):
  if p.is_file() and p.suffix in ['.cs','.asmdef','.dll'] and 'Editor' not in p.relative_to(ROOT).parts:copy(p)
# Remove only the obsolete scratch copy of the configuration (its GUID is now under Resources).
for name in ['GameFeel.asset','GameFeel.asset.meta']:
 p=STAGE/'Assets/_Project/Settings/Feedback'/name
 if p.exists():p.unlink()
index={}
for p in (ROOT/'Assets').rglob('*.meta'):
 m=re.search(r'^guid: (\w+)',p.read_text(errors='replace'),re.M)
 if m:index[m[1]]=Path(str(p)[:-5])
pending=[ROOT/'Assets/_Project/Resources/Feedback/GameFeel.asset']
pending += list((ROOT/'Assets/_Project/Prefabs/Players').glob('*.prefab'))
pending += [ROOT/'Assets/_Project/Prefabs/Player.prefab']
pending += [ROOT/('Assets/_Project/Prefabs/Vehicles/'+n+'.prefab') for n in ['Truck','Flamecouch','ThiefGetawayTruck','MagneticHoverboard','ArmedMagneticHoverboard']]
seen=set();size=0
while pending:
 p=pending.pop()
 if p in seen or not p.is_file():continue
 seen.add(p);size+=p.stat().st_size;copy(p)
 meta=Path(str(p)+'.meta');s=meta.read_text(errors='replace') if meta.exists() else ''
 if p.suffix in ['.prefab','.mat','.asset','.controller','.overrideController','.anim','.shadergraph','.shadersubgraph']:
  s+=p.read_text(errors='replace')
 for g in re.findall(r'guid: ([a-f0-9]{32})',s):
  if g in index:pending.append(index[g])
for p in (ROOT/'Assets/TextMesh Pro/Shaders').glob('*.cginc'):copy(p)
shutil.copy2(ROOT/'Tools/Unity/AuthorGameFeel.cs',STAGE/'Assets/Editor/AuthorGameFeel.cs')
shutil.copy2(ROOT/'Tools/Unity/ValidateGameFeel.cs',STAGE/'Assets/Editor/ValidateGameFeel.cs')
print('Staged',len(seen),'dependency assets,',round(size/1024/1024,1),'MiB, plus actual runtime sources for Unity compilation and FishNet weaving.')
