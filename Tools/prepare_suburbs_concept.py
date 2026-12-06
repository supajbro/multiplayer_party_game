"""Reuse the isolated batch project, retaining an audit of source assets before explicit edits."""
from pathlib import Path
import runpy, sys, hashlib, json, shutil
ROOT=Path(__file__).resolve().parents[1]
sys.argv=['prepare_depot_lighting.py','--capture-sync']
context=runpy.run_path(str(ROOT/'Tools/prepare_depot_lighting.py'))
STAGE=context['STAGE']
out=ROOT/'Artifacts/SuburbsConceptImplementation';out.mkdir(parents=True,exist_ok=True)
hashes={str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest()
        for p in context['seen'] if p.suffix in ('.asset','.mat','.prefab')}
(out/'source-hashes.json').write_text(json.dumps(hashes,indent=2))
shutil.copy2(ROOT/'Tools/Unity/AuthorSuburbsConcept.cs',STAGE/'Assets/Editor/AuthorSuburbsConcept.cs')
shutil.copy2(ROOT/'Tools/Unity/SuburbsCloudBake.shader',STAGE/'Assets/Editor/SuburbsCloudBake.shader')
print('Suburbs concept authoring staged.')
