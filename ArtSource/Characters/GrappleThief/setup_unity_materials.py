from pathlib import Path
import uuid,re
R=Path.cwd(); D=R/'Assets/_Project/Models/Thieves/GrappleThief'; M=D/'Materials';M.mkdir(exist_ok=True)
t=(R/'Assets/_Project/Prefabs/Weapons/Materials/CG_Grapple_Yellow.mat').read_text()
colors={'GT_Porcelain':(.94,.925,.91),'GT_SafetyYellow':(1,.71,.015),'GT_Charcoal':(.24,.25,.29),'GT_BlankScreen':(.025,.045,.06),'GT_Gunmetal':(.38,.42,.48),'GT_HoverCyan':(0,.9,1)}
remaps=[]
for name,c in colors.items():
 p=M/(name+'.mat');g=uuid.uuid4().hex
 s=t.replace('m_Name: CG_Grapple_Yellow','m_Name: '+name);s=re.sub(r'- _BaseColor: .*', '- _BaseColor: {r: %s, g: %s, b: %s, a: 1}'%c,s)
 if name=='GT_HoverCyan':s=s.replace('- _EmissionColor: {r: 0, g: 0, b: 0, a: 1}','- _EmissionColor: {r: 0, g: 2.5, b: 3, a: 1}')
 p.write_text(s);Path(str(p)+'.meta').write_text('fileFormatVersion: 2\nguid: '+g+'\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
 remaps.append('  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: '+name+'\n    second: {fileID: 2100000, guid: '+g+', type: 2}')
t=(R/'Assets/_Project/Models/Weapons/GrappleGun/CG_GrappleGun.fbx.meta').read_text()
for lod in range(3):
 s=re.sub(r'guid: [0-9a-f]+','guid: '+uuid.uuid4().hex,t,count=1).replace('  externalObjects: {}','  externalObjects:\n'+'\n'.join(remaps)).replace('    optimizeBones: 1','    optimizeBones: 0').replace('    normalImportMode: 0','    normalImportMode: 0').replace('    importCameras: 1','    importCameras: 0').replace('    importLights: 1','    importLights: 0').replace('  avatarSetup: 0','  avatarSetup: 1')
 (D/('GrappleThief_LOD%d.fbx.meta'%lod)).write_text(s)
for p in [D,M]:
 Path(str(p)+'.meta').write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
