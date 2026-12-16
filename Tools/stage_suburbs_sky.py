"""Isolated offline Unity project; read current region assets without saving scene changes."""
from pathlib import Path
import shutil
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Artifacts/SuburbsSkybox/BatchProject'
# Reuse only the dependency-copy implementation, with a dedicated project and entry point.
source=(ROOT/'Tools/stage_tree_capture.py').read_text()
source=source.replace("ROOT=Path(__file__).resolve().parents[1]",'ROOT=Path('+repr(str(ROOT))+')')
source=source.replace("STAGE=Path(os.environ['TEMP'])/'CouchGuysCatapultGameplay'",'STAGE=Path('+repr(str(STAGE))+')')
source=source.replace("['CaptureSuburbTrees.cs','AuthorWoodlandVerge.cs']","['ValidateSuburbsSky.cs']")
exec(compile(source,'stage_suburbs_sky','exec'))
dependency(ROOT/'Assets/_Project/Materials/Environment/SunnyDay_Skybox.mat')
for rel in ['Assets/_Project/Art/Environment/SuburbsSky','Assets/_Project/Materials/Environment/SuburbsCartoonSky.mat','Assets/_Project/Materials/Environment/SuburbsSoftCumulusSky.mat']:
    path=ROOT/rel
    if path.is_dir():
        for item in path.iterdir():
            if item.is_file():
                target=STAGE/item.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(item,target)
    elif path.exists():
        target=STAGE/rel;target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,target)
        shutil.copy2(str(path)+'.meta',str(target)+'.meta')
print('Skybox stage ready:',STAGE)
