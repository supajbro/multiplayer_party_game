"""Replace three structure mesh references only; preserve all Inspector customizations."""
from pathlib import Path
import json,re,shutil
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Temp/Depot02SurfaceConversion'
report=json.loads((STAGE/'Logs/RibbonCleanup.json').read_text())
prefab=ROOT/'Assets/_Project/Prefabs/World/depot_02.prefab'
original=prefab.read_text();result=original
assert len(report['replacements'])==3
for r in report['replacements']:
    matches=re.findall(r"m_Mesh: \{fileID: "+str(r['oldId'])+r", guid: "+r['oldGuid']+r", type: [23]\}",result)
    assert len(matches)==1,'Expected exactly one MeshFilter reference'
    old=matches[0]
    new=f"m_Mesh: {{fileID: {r['newId']}, guid: {r['newGuid']}, type: 2}}"
    assert result.count(old)==1,'Expected exactly one MeshFilter reference'
    result=result.replace(old,new)
before=original.splitlines();after=result.splitlines()
assert len(before)==len(after)
changes=[(a,b) for a,b in zip(before,after) if a!=b]
assert len(changes)==3 and all(a.strip().startswith('m_Mesh:') for a,b in changes)
relative=Path('Assets/_Project/Generated/Depot02/RibbonCleanup')
assert not (ROOT/relative).exists(),'Refuse to overwrite saved mesh assets'
shutil.copytree(STAGE/relative,ROOT/relative)
shutil.copy2(str(STAGE/relative)+'.meta',str(ROOT/relative)+'.meta')
prefab.write_text(result,newline='\n');shutil.copy2(prefab,STAGE/prefab.relative_to(ROOT))
report['preservation']='PASS: exactly three MeshFilter references changed; all other serialized lines, including disabled objects, unchanged.'
(ROOT/'ArtSource/Depot02/SurfacePass/RibbonCleanup.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
