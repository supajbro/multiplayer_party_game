"""Write import metadata for the new model assets only; no prefabs or Editor use."""
from pathlib import Path
import re, uuid

ROOT=Path(__file__).resolve().parents[1]
MODEL=ROOT/'Assets/_Project/Models/Couch/Medium'
MATS=ROOT/'Assets/_Project/Materials/Couch/Medium'
MATS.mkdir(parents=True,exist_ok=True)

def guid_for(path):
    meta=Path(str(path)+'.meta')
    if meta.exists():return re.search(r'^guid: (\w+)',meta.read_text(encoding='utf-8-sig'),re.M)[1]
    return uuid.uuid5(uuid.NAMESPACE_URL,'CouchGuys/'+path.relative_to(ROOT).as_posix()).hex

def write_meta(path,content):
    meta=Path(str(path)+'.meta')
    if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+guid_for(path)+'\n'+content,encoding='utf-8')

for path in [MODEL,MODEL/'Textures',MATS]:
    write_meta(path,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n')
texture_template=(ROOT/'Assets/_Project/Models/Couch/Easy/Textures/EC_02_CreamStripes.png.meta').read_text()
texture_template=texture_template[texture_template.index('TextureImporter:'):]
for path in (MODEL/'Textures').glob('*.png'):
    text=texture_template
    if 'BaseColor' not in path.name:text=text.replace('sRGBTexture: 1','sRGBTexture: 0')
    # Clamp prevents edge texels from wrapping across the atlas boundary.
    text=text.replace('wrapU: 0','wrapU: 1').replace('wrapV: 0','wrapV: 1')
    write_meta(path,text)

material_path=MATS/'MC_SharedUpholsteryAtlas.mat'
mat=(ROOT/'Assets/_Project/Materials/Couch/Easy/EC_01_Coral.mat').read_text()
mat=mat.replace('EC_01_Coral','MC_SharedUpholsteryAtlas')
mat=mat.replace('m_Texture: {fileID: 0}', 'm_Texture: {fileID: 2800000, guid: '+guid_for(MODEL/'Textures/MC_Atlas_BaseColor.png')+', type: 3}',1)
mat=re.sub(r'_BaseColor: \{[^\n]+', '_BaseColor: {r: 1, g: 1, b: 1, a: 1}',mat)
if not material_path.exists():material_path.write_text(mat)
write_meta(material_path,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n')

model_template=(ROOT/'Assets/_Project/Models/Couch/Easy/easy_couch_01.fbx.meta').read_text()
model_template=model_template[model_template.index('ModelImporter:'):]
external='''  externalObjects:
  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: MC_SharedUpholsteryAtlas
    second: {fileID: 2100000, guid: MATERIAL_GUID, type: 2}
'''.replace('MATERIAL_GUID',guid_for(material_path))
model_template=re.sub(r'  externalObjects:.*?(?=  materials:)',external,model_template,flags=re.S)
model_template=model_template.replace('importCameras: 1','importCameras: 0').replace('importLights: 1','importLights: 0').replace('animationType: 2','animationType: 0')
for path in MODEL.glob('*.fbx'):write_meta(path,model_template)
print('Prepared three FBX importers, four textures and shared Couch Guys toon material; no prefab assets.')
