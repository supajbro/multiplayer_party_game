from pathlib import Path
import shutil,uuid,json
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'Assets/_Project/Models/Weapons/Railgun';REV=ROOT/'Artifacts/Railgun'
STAGE=ROOT/'Temp/RailgunValidation'
DEST=ROOT/'Assets/_Project/Prefabs/Weapons/Railgun';DEST.mkdir(parents=True,exist_ok=True)
for name in ['GnomeRailgun.prefab','GnomeRailgun.prefab.meta']:
    shutil.copy2(STAGE/'Assets/_Project/Prefabs/Weapons/Railgun'/name,DEST/name)
foldermeta=Path(str(DEST)+'.meta')
if not foldermeta.exists():foldermeta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,'CouchGuys/Railgun/PrefabFolder').hex+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
shutil.copy2(STAGE/'Logs/RailgunValidation.txt',REV/'UnityValidation.txt')
# Remove only intermediate assets created by this task; the final atlas replaces them.
for name in ['RedGlaze','CrackedIvory','CobaltEnamel','Brass','Graphite','BeardPorcelain','Moss','MuzzleSteel']:
    for suffix in ['.mat','.mat.meta']:
        p=OUT/'Materials'/('GR_'+name+suffix)
        if p.exists():p.unlink()
for p in (OUT/'Sources~').glob('*.blend1'):p.unlink()
for p in ROOT.glob('Artifacts_railgun_pass*.log'):
    n=p.stem.split('pass')[-1];dest=REV/f'Pass{int(n):02d}'/'Blender.log';shutil.move(str(p),str(dest))
p=OUT/'README.txt';meta=Path(str(p)+'.meta')
if not meta.exists():meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,'CouchGuys/Railgun/Readme').hex+'\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
report=json.loads((REV/'GeometryReport.json').read_text());report.pop('vertices',None)
(REV/'GeometryReport.json').write_text(json.dumps(report,indent=2))
print('Saved validated prefab:',DEST/'GnomeRailgun.prefab')
