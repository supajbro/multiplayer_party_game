"""Create saved URP materials/import remaps and an isolated batch import check."""
from pathlib import Path
import uuid,json,re,shutil,tempfile
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Assets/_Project/Models/FlameCouch'
def guid(k):return uuid.uuid5(uuid.NAMESPACE_URL,'couchguys/flame-couch-v2/'+k).hex
M=OUT/'Materials';M.mkdir(exist_ok=True);remaps=[]
for p in json.loads((OUT/'Materials.json').read_text()):
 name=p['name'];r,g,b=p['color'];em=p['emission'];metal=p['metal'];smooth=1-p['rough']
 text=f'''%YAML 1.1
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
  m_ValidKeywords: {'[_EMISSION]' if em else '[]'}
  m_InvalidKeywords: []
  m_LightmapFlags: {2 if em else 4}
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap: {{}}
  disabledShaderPasses: []
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs: []
    m_Ints: []
    m_Floats:
    - _Metallic: {metal}
    - _Smoothness: {smooth}
    - _Surface: 0
    - _Cull: 2
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: {r}, g: {g}, b: {b}, a: 1}}
    - _Color: {{r: {r}, g: {g}, b: {b}, a: 1}}
    - _EmissionColor: {{r: {r*em}, g: {g*em}, b: {b*em}, a: 1}}
  m_BuildTextureStacks: []
'''
 (M/(name+'.mat')).write_text(text)
 (M/(name+'.mat.meta')).write_text('fileFormatVersion: 2\nguid: '+guid(name)+'\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
 remaps.append(f'  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: {name}\n    second: {{fileID: 2100000, guid: {guid(name)}, type: 2}}\n')
template=(ROOT/'Assets/_Project/Models/Jetpack/CouchGuys_Jetpack.fbx.meta').read_text()
template=re.sub(r'  externalObjects:.*?  materials:','  externalObjects:\n'+''.join(remaps)+'  materials:',template,flags=re.S)
template=template.replace('  importAnimation: 1','  importAnimation: 0')
for f in list(OUT.glob('*.fbx'))+list(OUT.glob('*.blend')):
 meta=re.sub(r'guid: \w+','guid: '+guid(f.name),template,count=1)
 # Preserve original mesh axes and nodes; avoid discarding attachment transforms.
 meta=meta.replace('  optimizeGameObjects: 1','  optimizeGameObjects: 0')
 Path(str(f)+'.meta').write_text(meta)
stage=Path(tempfile.gettempdir())/'FlameCouch_QA';(stage/'Assets/Editor').mkdir(parents=True,exist_ok=True)
(stage/'Assets/Model/Materials').mkdir(parents=True,exist_ok=True);(stage/'ProjectSettings').mkdir(exist_ok=True);(stage/'Packages').mkdir(exist_ok=True)
manifest={'dependencies':{'com.unity.render-pipelines.universal':'17.3.0','com.unity.modules.jsonserialize':'1.0.0'}}
actual=json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies']
manifest['dependencies']['com.unity.render-pipelines.universal']=actual['com.unity.render-pipelines.universal']
(stage/'Packages/manifest.json').write_text(json.dumps(manifest))
shutil.copy2(ROOT/'ProjectSettings/ProjectVersion.txt',stage/'ProjectSettings/ProjectVersion.txt')
shutil.copy2(ROOT/'Tools/Unity/ValidateFlameCouch.cs',stage/'Assets/Editor/ValidateFlameCouch.cs')
for f in M.iterdir():shutil.copy2(f,stage/'Assets/Model/Materials'/f.name)
for f in OUT.glob('*.fbx*'):shutil.copy2(f,stage/'Assets/Model'/f.name)
for p in [OUT]+list(OUT.rglob('*')):
 if p.suffix in ['.meta','.blend1']:continue
 meta=Path(str(p)+'.meta')
 if not meta.exists():
  meta.write_text('fileFormatVersion: 2\nguid: '+guid(str(p.relative_to(OUT.parent)).replace('\\','/'))+'\n'+('folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' if p.is_dir() else ''))
print(stage)
