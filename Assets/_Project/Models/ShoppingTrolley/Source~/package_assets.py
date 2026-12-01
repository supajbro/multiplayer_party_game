from pathlib import Path
import hashlib,json,math
OUT=Path(__file__).resolve().parents[1]
def guid(s):return hashlib.md5(('CouchGuys_ShoppingTrolley_v1/'+s).encode()).hexdigest()
def srgb(x):return 12.92*x if x<=.0031308 else 1.055*x**(1/2.4)-.055
mats=[('Trolley_Silver',(.57,.62,.69),.86,.74),('Trolley_Rubber',(.018,.022,.028),0,.27),('Trolley_PinkGrip',(.60,.009,.22),0,.49),('Trolley_Hardware',(.10,.125,.16),.8,.66)]
(OUT/'Materials').mkdir(exist_ok=True)
for name,c,metal,smooth in mats:
 color=', '.join(f'{k}: {srgb(v):.6f}' for k,v in zip('rgb',c))+', a: 1'
 s=f'''%YAML 1.1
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
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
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
    - _AlphaClip: 0
    - _Blend: 0
    - _Cull: 2
    - _Metallic: {metal}
    - _Smoothness: {smooth}
    - _Surface: 0
    - _WorkflowMode: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{{color}}}
    - _Color: {{{color}}}
    - _EmissionColor: {{r: 0, g: 0, b: 0, a: 1}}
  m_BuildTextureStacks: []
'''
 (OUT/'Materials'/f'{name}.mat').write_text(s)
 (OUT/'Materials'/f'{name}.mat.meta').write_text(f'fileFormatVersion: 2\nguid: {guid(name)}\nNativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
remaps=''
for name,*_ in mats:
 remaps+=f'''  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: {name}
    second: {{fileID: 2100000, guid: {guid(name)}, type: 2}}
'''
for filename in ['ShoppingTrolley.fbx','ShoppingTrolley.blend']:
 s=f'''fileFormatVersion: 2
guid: {guid(filename)}
ModelImporter:
  serializedVersion: 24200
  internalIDToNameTable: []
  externalObjects:
{remaps}  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    optimizeGameObjects: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    isReadable: 0
    importBlendShapes: 0
    importVisibility: 0
    importCameras: 0
    importLights: 0
    preserveHierarchy: 1
    weldVertices: 0
    fileIdsGeneration: 2
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
  referencedClips: []
  importAnimation: 0
  animationType: 0
  userData: Couch Guys shopping trolley model only. Four independent casters and grip/seat attachment transforms.
  assetBundleName: 
  assetBundleVariant: 
'''
 (OUT/(filename+'.meta')).write_text(s)
print('Packaged 4 reusable URP materials and model remaps; no textures required.')
