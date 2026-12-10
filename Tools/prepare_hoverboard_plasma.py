"""Install serialized plasma assets and prepare an isolated batch render project."""
from pathlib import Path
import os, json, shutil, uuid

root = Path(__file__).resolve().parents[1]
fx = root/'Assets/ThirdParty/Univeral FX Shader'
shader = fx/'Shader/MagneticHoverboardPlasma.shader'
def meta(path):
    target = Path(str(path)+'.meta')
    if not target.exists():
        target.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n')
    return target.read_text().split('guid: ')[1].splitlines()[0]
shader_guid = meta(shader)
for name, halo in [('MagneticHoverboardPlasma',0), ('MagneticHoverboardHalo',1)]:
    path = fx/f'Material/FX/{name}.mat'
    if not path.exists():
        path.write_text('''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_Name: '''+name+'''
  m_Shader: {fileID: 4800000, guid: '''+shader_guid+''', type: 3}
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_CustomRenderQueue: '''+str(3001 if halo else 3000)+'''
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs: []
    m_Ints: []
    m_Floats:
    - _PatternScale: 4.5
    - _Speed: 0.45
    - _VeinWidth: 0.09
    - _Intensity: 1
    - _PreviewTime: -1
    - _HaloMode: '''+str(halo)+'''
    m_Colors:
    - _CoreColor: {r: 0.015, g: 0.16, b: 0.28, a: 1}
    - _VeinColor: {r: 0.4, g: 2.3, b: 3.2, a: 1}
    - _RimColor: {r: 0.08, g: 1.2, b: 1.8, a: 1}
''')
    meta(path)
prefab = root/'Assets/_Project/Prefabs/VFX/HoverboardBlastSphere.prefab'
source = prefab.read_text()
core_guid = meta(fx/'Material/FX/MagneticHoverboardPlasma.mat')
halo_guid = meta(fx/'Material/FX/MagneticHoverboardHalo.mat')
if 'Plasma Halo' not in source:
    updated = source.replace('431a2e81d6cfee844a8ccb263a407889',core_guid).replace('m_Children: []','m_Children:\n  - {fileID: 400001}')
    child = source.replace('&100000','&100001').replace('fileID: 100000','fileID: 100001').replace('&400000','&400001').replace('fileID: 400000','fileID: 400001').replace('&3300000','&3300001').replace('fileID: 3300000','fileID: 3300001').replace('&2300000','&2300001').replace('fileID: 2300000','fileID: 2300001')
    child = child[child.index('--- !u!1'):].replace('HoverboardBlastSphere','Plasma Halo').replace('m_Father: {fileID: 0}','m_Father: {fileID: 400000}').replace('m_LocalScale: {x: 1, y: 1, z: 1}','m_LocalScale: {x: 1.9, y: 1.9, z: 1.9}').replace('fileID: 10207','fileID: 10210').replace('431a2e81d6cfee844a8ccb263a407889',halo_guid)
    prefab.write_text(updated+child)
project = Path(os.environ['TEMP'])/'CouchGuysHoverboardPlasmaValidation'
for folder in ['Assets/Editor','Packages','ProjectSettings']:
    (project/folder).mkdir(parents=True,exist_ok=True)
for file in [shader, fx/'Material/FX/MagneticHoverboardPlasma.mat', fx/'Material/FX/MagneticHoverboardHalo.mat', prefab]:
    dest=project/file.relative_to(root); dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(file,dest); shutil.copy2(str(file)+'.meta',str(dest)+'.meta')
shutil.copy2(root/'Tools/Unity/ValidateHoverboardPlasma.cs',project/'Assets/Editor/ValidateHoverboardPlasma.cs')
shutil.copy2(root/'ProjectSettings/ProjectVersion.txt',project/'ProjectSettings/ProjectVersion.txt')
cache={}
for path in (root/'Library/PackageCache').glob('*/package.json'):
    data=json.loads(path.read_text(encoding='utf-8')); cache[data['name']]=(path.parent,data)
deps={}
def add(name,version):
    if name in deps: return
    if name in cache:
        path,data=cache[name]; deps[name]='file:'+path.as_posix()
        for child,ver in data.get('dependencies',{}).items(): add(child,ver)
    else: deps[name]=version
add('com.unity.render-pipelines.universal','17.3.0')
for name in ['physics','imageconversion','particlesystem']:
    deps['com.unity.modules.'+name]='1.0.0'
(project/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
(project/'output-path.txt').write_text(str(root/'Artifacts/HoverboardPlasma'))
print(project)
