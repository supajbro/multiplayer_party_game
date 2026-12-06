from pathlib import Path
import runpy,sys,json,hashlib,shutil
ROOT=Path(__file__).resolve().parents[1]
sys.argv=['prepare_depot_lighting.py','--capture-sync']
context=runpy.run_path(str(ROOT/'Tools/prepare_depot_lighting.py'));STAGE=context['STAGE']
out=ROOT/'Artifacts/House02Concept';out.mkdir(parents=True,exist_ok=True)
for name in ['Assets/_Project/Prefabs/Houses/House_02.prefab','Assets/_Project/Models/Houses/SmallHouses/small_house_01.fbx','Assets/_Project/Models/Houses/SmallHouses/small_house_01.blend']:
    p=ROOT/name
    shutil.copy2(p,out/(p.name+'.before'))
(out/'source-hashes.json').write_text(json.dumps({str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for p in context['seen'] if p.suffix in ('.asset','.mat','.prefab')},indent=2))
source=ROOT/'ArtSource/Houses/House02Concept'
model=STAGE/'Assets/_Project/Models/Houses/SmallHouses/House02Concept';model.mkdir(parents=True,exist_ok=True)
art=STAGE/'Assets/_Project/Art/Houses/House02Concept';art.mkdir(parents=True,exist_ok=True)
shutil.copy2(source/'House02_Concept.fbx',model/'House02_Concept.fbx')
for p in source.glob('*.png'):shutil.copy2(p,art/p.name)
report=json.loads((source/'House02_Concept.json').read_text())
(STAGE/'house02-palette.json').write_text(json.dumps({'materials':[{'name':n,'spec':s} for n,s in report['materialSpecifications'].items()]}))
shutil.copy2(ROOT/'Tools/Unity/AuthorHouse02Concept.cs',STAGE/'Assets/Editor/AuthorHouse02Concept.cs')
print('Current project, Blender FBX and material textures staged.')
