"""Prepare a small isolated headless Unity project for the new visual prefab."""
from pathlib import Path
import os, json, shutil

ROOT=Path(__file__).resolve().parents[1]
PROJECT=Path(os.environ['TEMP'])/'CouchGuysArmedHoverboardAuthoring'
for name in ['Assets/Editor','Assets/Authoring','Packages','ProjectSettings']:
    (PROJECT/name).mkdir(parents=True,exist_ok=True)
for relative in ['Assets/_Project/Models/Vehicles/ArmedHoverboard/ArmedHoverboard.fbx','ProjectSettings/ProjectVersion.txt']:
    dest=PROJECT/relative
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(ROOT/relative,dest)
shutil.copy2(ROOT/'Tools/Unity/AuthorArmedHoverboard.cs',PROJECT/'Assets/Editor/AuthorArmedHoverboard.cs')
shutil.copy2(ROOT/'ArtSource/Vehicles/ArmedHoverboard/ModelReport.json',PROJECT/'Assets/Authoring/ModelReport.json')
cache={}
for path in (ROOT/'Library/PackageCache').glob('*/package.json'):
    data=json.loads(path.read_text(encoding='utf-8'))
    cache[data['name']]=(path.parent,data)
deps={}
def dependency(name,version):
    if name in deps:return
    if name in cache:
        path,data=cache[name]
        deps[name]='file:'+path.as_posix()
        for child,ver in data.get('dependencies',{}).items():dependency(child,ver)
    else:deps[name]=version
dependency('com.unity.render-pipelines.universal','17.3.0')
(PROJECT/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
print(PROJECT)
