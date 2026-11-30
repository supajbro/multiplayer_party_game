"""Add actual runtime scripts and locally cached packages to the isolated visual project."""
from pathlib import Path
import json, shutil
root=Path(__file__).resolve().parents[1]
project=root/'Temp/BatSwingAuthoring'
for src in (root/'Assets').rglob('*'):
    if not src.is_file() or src.suffix not in ('.cs','.asmdef','.dll','.rsp'): continue
    relative=src.relative_to(root).as_posix()
    if '/Editor/' in relative or '/Tests/' in relative: continue
    dest=project/relative
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(src,dest)
    meta=Path(str(src)+'.meta')
    if meta.exists(): shutil.copy2(meta,str(dest)+'.meta')
cache={}
for src in list((root/'Library/PackageCache').glob('*/package.json'))+list((root/'Packages').glob('*/package.json')):
    data=json.loads(src.read_text(encoding='utf-8'));cache[data['name']]=(src.parent,data)
dependencies={}
def package(name,version):
    if name in dependencies:return
    if name in cache:
        path,data=cache[name];dependencies[name]='file:'+path.as_posix()
        for child,v in data.get('dependencies',{}).items():package(child,v)
    else:dependencies[name]=version
for name,version in json.loads((root/'Packages/manifest.json').read_text())['dependencies'].items():
    if name in ('com.unity.collab-proxy','com.unity.ide.rider','com.unity.ide.visualstudio','com.unity.multiplayer.center'):continue
    package(name,version)
(project/'Packages/manifest.json').write_text(json.dumps({'dependencies':dependencies},indent=2))
shutil.copy2(root/'Tools/Unity/ValidateBatSwingRuntime.cs',project/'Assets/Editor/ValidateBatSwingRuntime.cs')
print(project)
