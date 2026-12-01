from pathlib import Path
import shutil, re, json
ROOT=Path(__file__).resolve().parents[3];OUT=ROOT/'Assets/_Project/Models/Jetpack'
TEMP=Path('C:/tmp/CouchGuysJetpackImportProbe')
(TEMP/'Assets/Editor').mkdir(parents=True,exist_ok=True)
(TEMP/'Assets/Jetpack').mkdir(parents=True,exist_ok=True)
(TEMP/'Assets/Materials').mkdir(parents=True,exist_ok=True)
(TEMP/'ProjectSettings').mkdir(parents=True,exist_ok=True)
(TEMP/'Packages').mkdir(parents=True,exist_ok=True)
(TEMP/'Packages/manifest.json').write_text('{"dependencies":{}}')
shutil.copy2(ROOT/'ProjectSettings/ProjectVersion.txt',TEMP/'ProjectSettings/ProjectVersion.txt')
shutil.copy2(Path(__file__).with_name('JetpackAssetProbe.cs'),TEMP/'Assets/Editor/JetpackAssetProbe.cs')
for name in ('CouchGuys_Jetpack.fbx','CouchGuys_Jetpack.fbx.meta'):shutil.copy2(OUT/name,TEMP/'Assets/Jetpack'/name)
for p in [ROOT/'Assets/_Project/Materials/Toon/Generated/Props_WhiteBody_73579fa6_8237118932930581458.mat',ROOT/'Assets/_Project/Materials/Toon/Generated/Props_DarkJoints_73579fa6_6917627726341764577.mat',ROOT/'Assets/_Project/Models/Wheelie/Materials/Wheelie_Cyan.mat']:
    for src in (p,Path(str(p)+'.meta')):shutil.copy2(src,TEMP/'Assets/Materials'/src.name)
print(TEMP)
