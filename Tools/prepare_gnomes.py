"""Assign deterministic URP material/import metadata and stage isolated batch checks."""
from pathlib import Path
import uuid,re,json,shutil
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Assets/_Project/Models/Gnomes'
def guid(p):return uuid.uuid5(uuid.NAMESPACE_URL,'CouchGuys/Gnomes/'+str(p.relative_to(OUT))).hex
def meta(p,body='DefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'):
 target=Path(str(p)+'.meta')
 if target.exists():return
 target.write_text('fileFormatVersion: 2\nguid: '+guid(p)+'\n'+body)
tex_template=(ROOT/'Assets/_Project/Models/Couch/Medium/Textures/MC_Atlas_BaseColor.png.meta').read_text()
for p in (OUT/'Textures').glob('*.png'):
 text=re.sub(r'guid: \w+',f'guid: {guid(p)}',tex_template,count=1)
 if 'BaseColor' not in p.name:text=text.replace('sRGBTexture: 1','sRGBTexture: 0')
 text=text.replace('alphaIsTransparency: 1','alphaIsTransparency: 0')
 Path(str(p)+'.meta').write_text(text)
base=OUT/'Textures/Gnome_Shared_BaseColor.png';packed=OUT/'Textures/Gnome_Shared_MetallicSmoothness.png'
def material(name,color,emission=(0,0,0),texture=False,metal=False,rough=.3):
 p=OUT/(name+'.mat');r,g,b=color;er,eg,eb=emission
 keywords=('  - _METALLICSPECGLOSSMAP\n' if metal else '')+('  - _EMISSION\n' if sum(emission)>0 else '')
 textures=''
 for prop,tx in [('_BaseMap',base if texture else None),('_MetallicGlossMap',packed if metal else None)]:
  ref='{fileID: 2800000, guid: '+guid(tx)+', type: 3}' if tx else '{fileID: 0}'
  textures+=f'    - {prop}:\n        m_Texture: {ref}\n        m_Scale: {{x: 1, y: 1}}\n        m_Offset: {{x: 0, y: 0}}\n'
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
  m_ValidKeywords:{'' if keywords else ' []'}
{keywords}  m_InvalidKeywords: []
  m_LightmapFlags: {2 if sum(emission)>0 else 4}
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap: {{}}
  disabledShaderPasses: []
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
{textures}    m_Ints: []
    m_Floats:
    - _WorkflowMode: 1
    - _Surface: 0
    - _Blend: 0
    - _Cull: 2
    - _AlphaClip: 0
    - _SrcBlend: 1
    - _DstBlend: 0
    - _ZWrite: 1
    - _Metallic: {1 if metal else 0}
    - _Smoothness: {1 if metal else 1-rough}
    - _SmoothnessTextureChannel: 0
    - _SpecularHighlights: 1
    - _EnvironmentReflections: 1
    m_Colors:
    - _BaseColor: {{r: {r}, g: {g}, b: {b}, a: 1}}
    - _EmissionColor: {{r: {er}, g: {eg}, b: {eb}, a: 1}}
  m_BuildTextureStacks: []
''');meta(p);return p
mats=[material('Gnome_PaintedCeramic',(1,1,1),texture=True,metal=True),material('Gnome_EyeGlow',(1,.48,.006),(2.5,.9,.005)),material('Gnome_UnglazedInterior',(.58,.38,.22),rough=.92)]
model_template=(ROOT/'Assets/_Project/Models/Couch/Medium/medium_couch_01_chesterfield.fbx.meta').read_text()
for p in OUT.glob('*.fbx'):
 text=re.sub(r'guid: \w+',f'guid: {guid(p)}',model_template,count=1)
 external='  externalObjects:\n'
 for m in mats:
  external+=f'  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: {m.stem}\n    second: {{fileID: 2100000, guid: {guid(m)}, type: 2}}\n'
 text=re.sub(r'  externalObjects:.*?(?=  materials:)',lambda _:external,text,flags=re.S)
 if p.stem=='AngryGnome':text=text.replace('importAnimation: 0','importAnimation: 1').replace('animationType: 0','animationType: 2').replace('avatarSetup: 0','avatarSetup: 1')
 text=text.replace('importVisibility: 1','importVisibility: 0')
 Path(str(p)+'.meta').write_text(text)
# Ignore authoring and review assets in Unity while keeping all deliverables together.
for old,new in [('Reviews','Reviews~')]:
 if (OUT/old).exists():
  (OUT/new).mkdir(exist_ok=True)
  for p in (OUT/old).iterdir():shutil.move(str(p),str(OUT/new/p.name))
  (OUT/old).rmdir()
(OUT/'Sources~').mkdir(exist_ok=True)
if (OUT/'GardenGnomes.blend').exists():shutil.move(str(OUT/'GardenGnomes.blend'),str(OUT/'Sources~/GardenGnomes.blend'))
for d in [OUT,OUT/'Textures']:
 target=Path(str(d)+'.meta')
 if not target.exists():target.write_text(f'fileFormatVersion: 2\nguid: {guid(d)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n')
# Minimal project, same installed Unity and local URP packages; no gameplay scripts.
STAGE=ROOT/'Temp/GnomeValidation'
for p in ['Assets/Editor','Packages','ProjectSettings','Logs']:(STAGE/p).mkdir(parents=True,exist_ok=True)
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
dest=STAGE/'Assets/_Project/Models/Gnomes';dest.mkdir(parents=True,exist_ok=True)
for p in OUT.rglob('*'):
 if p.is_file() and not any(x.endswith('~') for x in p.relative_to(OUT).parts):
  target=dest/p.relative_to(OUT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,target)
shutil.copy2(ROOT/'Tools/Unity/ValidateGnomes.cs',STAGE/'Assets/Editor/ValidateGnomes.cs')
print(STAGE)
