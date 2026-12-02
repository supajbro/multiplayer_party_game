"""Write deterministic Unity material/import metadata and an isolated QA project."""
from pathlib import Path
import re, uuid, json, shutil, tempfile
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Assets/_Project/Models/GoldenCouchCatapult'
def guid(key):return uuid.uuid5(uuid.NAMESPACE_URL,'couchguys/golden-catapult/'+key).hex
palette=[('PolishedGold',(.83,.43,.045),.82,.77),('GoldUpholstery',(.92,.49,.055),.52,.74),('ChampagneTrim',(.98,.73,.26),.8,.78),('CeramicAlloy',(.47,.53,.61),.55,.70),('Graphite',(.025,.039,.061),.6,.68),('PistonChrome',(.57,.7,.79),.9,.82),('CyanEmission',(.008,.72,.95),.3,.78)]
M=OUT/'Materials';M.mkdir(exist_ok=True)
remaps=[]
for name,color,metal,smooth in palette:
    name='GCC_'+name;r,g,b=color;em=(r*3,g*3,b*3) if name.endswith('Emission') else (0,0,0)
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
  m_ValidKeywords: {'[_EMISSION]' if name.endswith('Emission') else '[]'}
  m_InvalidKeywords: []
  m_LightmapFlags: {2 if name.endswith('Emission') else 4}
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
    - _EmissionColor: {{r: {em[0]}, g: {em[1]}, b: {em[2]}, a: 1}}
  m_BuildTextureStacks: []
'''
    (M/(name+'.mat')).write_text(text)
    (M/(name+'.mat.meta')).write_text('fileFormatVersion: 2\nguid: '+guid(name)+'\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    remaps.append(f'  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: {name}\n    second: {{fileID: 2100000, guid: {guid(name)}, type: 2}}\n')
template=(ROOT/'Assets/_Project/Models/Jetpack/CouchGuys_Jetpack.fbx.meta').read_text()
template=re.sub(r'guid: \w+', 'guid: '+guid('fbx'),template,count=1)
template=re.sub(r'  externalObjects:.*?  materials:', '  externalObjects:\n'+''.join(remaps)+'  materials:',template,flags=re.S)
template=template.replace('  importAnimation: 0','  importAnimation: 1').replace('  animationType: 0','  animationType: 2')
template=template.replace('  animationCompression: 1','  animationCompression: 0')
(OUT/'GoldenCouchCatapult.fbx.meta').write_text(template)
# Blender is source-only: a native Blender installation may import it separately.
(OUT/'GoldenCouchCatapult.blend.meta').write_text(template.replace(guid('fbx'),guid('blend')).replace('  importAnimation: 1','  importAnimation: 0'))
stage=Path(tempfile.gettempdir())/'GoldenCouchCatapult_QA'
(stage/'Assets/Editor').mkdir(parents=True,exist_ok=True)
(stage/'Assets/Model/Materials').mkdir(parents=True,exist_ok=True)
(stage/'ProjectSettings').mkdir(exist_ok=True);(stage/'Packages').mkdir(exist_ok=True)
(stage/'Packages/manifest.json').write_text(json.dumps({'dependencies':{'com.unity.modules.animation':'1.0.0','com.unity.modules.jsonserialize':'1.0.0'}}))
shutil.copy2(ROOT/'ProjectSettings/ProjectVersion.txt',stage/'ProjectSettings/ProjectVersion.txt')
shutil.copy2(ROOT/'Tools/Unity/ValidateGoldenCouchCatapult.cs',stage/'Assets/Editor/ValidateGoldenCouchCatapult.cs')
for p in M.iterdir():shutil.copy2(p,stage/'Assets/Model/Materials'/p.name)
for suffix in ['.fbx','.fbx.meta']:shutil.copy2(OUT/('GoldenCouchCatapult'+suffix),stage/'Assets/Model'/('GoldenCouchCatapult'+suffix))
print(stage)
