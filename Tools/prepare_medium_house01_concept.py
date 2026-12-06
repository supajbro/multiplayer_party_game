from pathlib import Path
import runpy, sys, shutil, hashlib, json
ROOT=Path(__file__).resolve().parents[1]
sys.argv=['prepare_depot_lighting.py','--capture-sync']
stage=runpy.run_path(str(ROOT/'Tools/prepare_depot_lighting.py'))['STAGE']
out=ROOT/'Artifacts/MediumHouse01Concept';out.mkdir(parents=True,exist_ok=True)
prefab=ROOT/'Assets/_Project/Prefabs/Houses/House_01.prefab'
backup=out/'House_01.prefab.before'
if not backup.exists():shutil.copy2(prefab,backup)
assert prefab.read_bytes()==backup.read_bytes(),'Prefab has changed; preserve existing work'
source=ROOT/'ArtSource/Houses/MediumHouse01Concept'
model=stage/'Assets/_Project/Models/Houses/MediumHouses/MediumHouse01Concept';model.mkdir(parents=True,exist_ok=True)
art=stage/'Assets/_Project/Art/Houses/MediumHouse01Concept';art.mkdir(parents=True,exist_ok=True)
shutil.copy2(source/'MediumHouse01Concept_Concept.fbx',model/'MediumHouse01Concept_Concept.fbx')
shutil.copy2(source/'MH1C_Atlas.png',art/'MH1C_Atlas.png')
shutil.copy2(source/'MH1C_Emission.png',art/'MH1C_Emission.png')
shutil.copy2(ROOT/'Tools/Unity/AuthorMediumHouse01Concept.cs',stage/'Assets/Editor/AuthorMediumHouse01Concept.cs')
print('Queenslander model and current project staged for explicit authoring.')
