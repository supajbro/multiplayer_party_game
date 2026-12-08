"""Stable URP import metadata and isolated headless Unity validation staging."""
from pathlib import Path
import uuid,re,json,shutil
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Assets/_Project/Models/Weapons/Railgun'
def guid(p):return uuid.uuid5(uuid.NAMESPACE_URL,'CouchGuys/Railgun/'+p.relative_to(ROOT).as_posix()).hex
def meta(p,body='DefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'):
    target=Path(str(p)+'.meta')
    if not target.exists():target.write_text('fileFormatVersion: 2\nguid: '+guid(p)+'\n'+body)
tex_template=(ROOT/'Assets/_Project/Models/Couch/Medium/Textures/MC_Atlas_BaseColor.png.meta').read_text()
for p in (OUT/'Textures').glob('*.png'):
    text=re.sub(r'guid: \w+',f'guid: {guid(p)}',tex_template,count=1)
    if 'BaseColor' not in p.name:text=text.replace('sRGBTexture: 1','sRGBTexture: 0')
    if 'Normal' in p.name:text=text.replace('textureType: 0','textureType: 1')
    text=text.replace('alphaIsTransparency: 1','alphaIsTransparency: 0')
    text=re.sub(r'maxTextureSize: \d+','maxTextureSize: 2048',text)
    Path(str(p)+'.meta').write_text(text)
names=['GR_SurfaceAtlas','GR_EnergyCore','GR_EnergyRings','GR_NoseCeramic']
for name in names:
    p=OUT/'Materials'/(name+'.mat');em='Energy' in name;nose=name.endswith('NoseCeramic');solid=em or nose
    keywords=['_EMISSION'] if em else ([] if nose else ['_METALLICSPECGLOSSMAP','_NORMALMAP'])
    txs=''
    for prop,txname in [('_BaseMap','GR_Atlas_BaseColor'),('_MetallicGlossMap','GR_Atlas_MetallicSmoothness'),('_BumpMap','GR_Atlas_Normal')]:
        ref='{fileID: 0}' if solid else '{fileID: 2800000, guid: '+guid(OUT/'Textures'/(txname+'.png'))+', type: 3}'
        txs+=f'    - {prop}:\n        m_Texture: {ref}\n        m_Scale: {{x: 1, y: 1}}\n        m_Offset: {{x: 0, y: 0}}\n'
    color=(1,.16,.001) if name.endswith('Core') else (1,.55,.002)
    if nose:color=(.70,.36,.16)
    intensity=1.6 if name.endswith('Core') else 4
    emission=tuple(c*intensity for c in color) if em else (0,0,0)
    r,g,b=emission
    p.write_text(f'''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: 933532a4fcc9baf4fa0491de14d08ed7, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords:{' []' if not keywords else ''}
{''.join('  - '+k+chr(10) for k in keywords)}  m_InvalidKeywords: []
  m_LightmapFlags: {2 if em else 4}
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap: {{}}
  disabledShaderPasses: []
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
{txs}    m_Ints: []
    m_Floats:
    - _WorkflowMode: 1
    - _Surface: 0
    - _Blend: 0
    - _Cull: 2
    - _AlphaClip: 0
    - _SrcBlend: 1
    - _DstBlend: 0
    - _ZWrite: 1
    - _Metallic: {0 if solid else 1}
    - _Smoothness: {.76 if nose else (.3 if em else 1)}
    - _SmoothnessTextureChannel: 0
    - _BumpScale: 0.55
    - _SpecularHighlights: 1
    - _EnvironmentReflections: 1
    m_Colors:
    - _BaseColor: {{r: {color[0] if solid else 1}, g: {color[1] if solid else 1}, b: {color[2] if solid else 1}, a: 1}}
    - _EmissionColor: {{r: {r}, g: {g}, b: {b}, a: 1}}
  m_BuildTextureStacks: []
''');meta(p)
p=OUT/'GnomeRailgun.fbx'
template=(ROOT/'Assets/_Project/Models/Weapons/BalloonGun/BalloonGun.fbx.meta').read_text()
text=re.sub(r'guid: \w+',f'guid: {guid(p)}',template,count=1)
external='  externalObjects:\n'
for name in names:
    external+=f'  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: {name}\n    second: {{fileID: 2100000, guid: {guid(OUT/"Materials"/(name+".mat"))}, type: 2}}\n'
text=re.sub(r'  externalObjects:.*?(?=  materials:)',lambda _:external,text,flags=re.S)
text=text.replace('importAnimation: 1','importAnimation: 0').replace('isReadable: 1','isReadable: 0').replace('importVisibility: 1','importVisibility: 0')
Path(str(p)+'.meta').write_text(text)
for d in [OUT,OUT/'Materials',OUT/'Textures']:meta(d,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
STAGE=ROOT/'Temp/RailgunValidation'
for d in ['Assets/Editor','Packages','ProjectSettings','Logs']:(STAGE/d).mkdir(parents=True,exist_ok=True)
packages={}
for p in (ROOT/'Library/PackageCache').glob('*/package.json'):
    data=json.loads(p.read_text(encoding='utf-8-sig'));packages[data['name']]=(p.parent,data)
pending=['com.unity.render-pipelines.universal'];deps={}
while pending:
    name=pending.pop()
    if name in deps:continue
    if name in packages:
        path,data=packages[name];deps[name]='file:'+path.as_posix();pending.extend(data.get('dependencies',{}))
    else:deps[name]='1.0.0'
(STAGE/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
shutil.copy2(ROOT/'ProjectSettings/ProjectVersion.txt',STAGE/'ProjectSettings/ProjectVersion.txt')
dest=STAGE/'Assets/_Project/Models/Weapons/Railgun';dest.mkdir(parents=True,exist_ok=True)
for p in OUT.rglob('*'):
    if p.is_file() and not any(x.endswith('~') for x in p.relative_to(OUT).parts):
        target=dest/p.relative_to(OUT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,target)
shutil.copy2(ROOT/'Tools/Unity/ValidateRailgun.cs',STAGE/'Assets/Editor/ValidateRailgun.cs')
print(STAGE)
