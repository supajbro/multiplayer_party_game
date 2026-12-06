from pathlib import Path
import runpy, sys, shutil, hashlib, json
ROOT=Path(__file__).resolve().parents[1]
sys.argv=['prepare_depot_lighting.py','--capture-sync']
stage=runpy.run_path(str(ROOT/'Tools/prepare_depot_lighting.py'))['STAGE']
out=ROOT/'Artifacts/QueenslanderConcept';out.mkdir(parents=True,exist_ok=True)
prefab=ROOT/'Assets/_Project/Prefabs/Houses/small_house_02.prefab'
backup=out/'small_house_02.prefab.before'
if not backup.exists():shutil.copy2(prefab,backup)
assert prefab.read_bytes()==backup.read_bytes(),'Prefab has changed; preserve existing work'
source=ROOT/'ArtSource/Houses/QueenslanderConcept'
model=stage/'Assets/_Project/Models/Houses/SmallHouses/QueenslanderConcept';model.mkdir(parents=True,exist_ok=True)
art=stage/'Assets/_Project/Art/Houses/QueenslanderConcept';art.mkdir(parents=True,exist_ok=True)
shutil.copy2(source/'QueenslanderConcept_Concept.fbx',model/'QueenslanderConcept_Concept.fbx')
shutil.copy2(source/'QLC_Atlas.png',art/'QLC_Atlas.png')
shutil.copy2(ROOT/'Tools/Unity/AuthorQueenslanderConcept.cs',stage/'Assets/Editor/AuthorQueenslanderConcept.cs')
print('Queenslander model and current project staged for explicit authoring.')
