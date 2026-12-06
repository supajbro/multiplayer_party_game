"""Install only the explicitly authored catapult assets and reviewed screenshots."""
from pathlib import Path
import os,shutil,uuid
ROOT=Path(__file__).resolve().parents[1]
STAGE=Path(os.environ['TEMP'])/'CouchGuysCatapultGameplay'
for rel in ['Assets/_Project/Prefabs/Environment/GoldenCouchCatapult.prefab','Assets/_Project/Resources/GoldenCouchCatapultSettings.asset']:
    src=STAGE/rel;dst=ROOT/rel;dst.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(src,dst);shutil.copy2(str(src)+'.meta',str(dst)+'.meta')
collision=Path('Assets/_Project/Models/GoldenCouchCatapult/Collision')
(ROOT/collision).mkdir(exist_ok=True)
for src in (STAGE/collision).iterdir():shutil.copy2(src,ROOT/collision/src.name)
shutil.copy2(str(STAGE/collision)+'.meta',str(ROOT/collision)+'.meta')
review=ROOT/'Assets/_Project/Models/GoldenCouchCatapult/Review'
for name in ['Suburbs_Catapult.png','Suburbs_BlockOverview.png']:
    dst=review/name;shutil.copy2(STAGE/'Logs'/name,dst)
    meta=Path(str(dst)+'.meta')
    if not meta.exists():
        template=(review/'Front.png.meta').read_text()
        import re
        meta.write_text(re.sub(r'guid: \w+','guid: '+uuid.uuid4().hex,template,count=1))
report=(STAGE/'Logs/CatapultGameplayValidation.txt').read_text()
tail=report[report.rfind('ALIGNMENT'):]
if 'ALL CHECKS PASSED' not in tail or 'FAIL ' in tail:raise RuntimeError('Final physics validation must pass before delivery.')
sites=[]
for line in report.splitlines():
    if line.startswith('SITE ') and line not in sites:sites.append(line)
(ROOT/'Tools/CatapultGameplayValidation.txt').write_text('Golden Couch Catapult final validation\nUnity 6000.3.11f1, isolated batch project.\nThree deterministic terrain seeds: exactly one catapult, Easy/Medium zone, no other rendered objects in the reserved block.\n'+'\n'.join(sites)+'\n\n'+tail)
lowering=STAGE/'Logs/CatapultLoweringValidation.txt'
if lowering.exists():shutil.copy2(lowering,ROOT/'Tools/CatapultLoweringValidation.txt')
print('Installed saved prefab, settings, collision meshes and suburbs screenshots.')
