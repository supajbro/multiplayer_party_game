"""Refresh only this task's disposable authoring outputs before initial installation."""
from pathlib import Path
import os
import shutil

ROOT=Path(__file__).resolve().parents[1]
STAGE=(Path(os.environ['TEMP'])/'CouchGuysCatapultGameplay').resolve()
assert STAGE != ROOT and STAGE.parent == Path(os.environ['TEMP']).resolve()
assert not (ROOT/'Assets/_Project/Settings/Environment/SuburbsSidewalkSettings.asset').exists()
for rel in ['Assets/_Project/Art/Environment/Sidewalks',
            'Assets/_Project/Prefabs/Environment/Sidewalks',
            'Assets/_Project/Settings/Environment/SuburbsSidewalkSettings.asset']:
    target=(STAGE/rel).resolve()
    assert target.is_relative_to(STAGE/'Assets/_Project')
    if target.is_dir():shutil.rmtree(target)
    elif target.exists():target.unlink()
    meta=Path(str(target)+'.meta')
    if meta.exists():meta.unlink()
for rel in ['Assets/_Project/Scripts/ProceduralGeneration/NeighbourhoodGenerator.cs',
            'Assets/_Project/Scripts/ProceduralGeneration/NeighbourhoodGenerator.Driveways.cs',
            'Assets/_Project/Scripts/ProceduralGeneration/NeighbourhoodGenerator.SidewalkDetail.cs']:
    shutil.copy2(ROOT/rel,STAGE/rel)
for name in ['AuthorSidewalkAppearance.cs','ValidateSidewalkAppearance.cs']:
    shutil.copy2(ROOT/'Tools/Unity'/name,STAGE/'Assets/Editor'/name)
print('Refreshed isolated sidewalk authoring stage.')
