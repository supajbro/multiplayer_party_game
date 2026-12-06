"""Install visually reviewed signage only; guard depot/bin state and preserve their geometry."""
from pathlib import Path
import hashlib,json,re,shutil
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'Temp/Depot02SurfaceConversion';OUT=ROOT/'Artifacts/RecyclingGuidance/Crafted'
for relative,expected in json.loads((OUT/'protected-hashes.json').read_text()).items():
    assert hashlib.sha256((ROOT/relative).read_bytes()).hexdigest()==expected,f'Concurrent change: {relative}'
runtime=(STAGE/'Logs/RecyclingCraft_Runtime.txt').read_text();assert runtime.startswith('PASS:') and 'runtime errors=0' in runtime
guidance=Path('Assets/_Project/Prefabs/World/Depot02Details/RecyclingGuidance.prefab')
assert (ROOT/(str(guidance)+'.meta')).read_bytes()==(STAGE/(str(guidance)+'.meta')).read_bytes()
assert re.search(r'^--- !u!4 &9203788433897596357$',(STAGE/guidance).read_text(),re.M)
for relative in [Path('Assets/_Project/Generated/Depot02/RecyclingGuidance/Crafted'),Path('Assets/_Project/Art/Environment/Depot02/RecyclingSign')]:
    source=STAGE/relative;target=ROOT/relative
    if target.exists():
        assert relative.name=='RecyclingSign','Do not overwrite an existing generated assembly'
        shutil.copytree(source,target,dirs_exist_ok=True)
    else:shutil.copytree(source,target)
    shutil.copy2(str(source)+'.meta',str(target)+'.meta')
shutil.copy2(STAGE/guidance,ROOT/guidance)
# The only depot edits remove obsolete sign overrides, stripped renderer records,
# and the corresponding baked-lightmap list entries. All other lines stay exact.
depot=Path('Assets/_Project/Prefabs/World/depot_02.prefab')
before=(ROOT/depot).read_text().splitlines();after=(STAGE/depot).read_text().splitlines()
import difflib
diff=list(difflib.SequenceMatcher(a=before,b=after,autojunk=False).get_opcodes())
assert all(kind in ['equal','delete'] for kind,*_ in diff),'Only stale sign records may be removed from depot'
shutil.copy2(STAGE/depot,ROOT/depot)
for name in ['RecyclingCraft_Final_InGame.png','RecyclingCraft_Final_Detail.png','RecyclingCraft_Runtime.txt']:
    shutil.copy2(STAGE/'Logs'/name,OUT/name)
report={'signTexture':[2048,2048],'floorTexture':[2048,2048],'font':'Barlow Semi Condensed ExtraBold','reviewPasses':3,
        'casingWidth':3.35,'casingHeight':3.55,'casingCenter':[0,4.05,1.45],'floorSize':[3.75,2.45],
        'guidanceRootGuid':'84adab1684f503f40bcdf508726d5325','guidanceRootFileID':9203788433897596357,
        'binPrefabUnchanged':True,'gameplayCodeChanges':0,'depotEdits':'Remove only obsolete sign overrides and lightmap bindings',
        'removedSerializedLines':sum(i2-i1 for kind,i1,i2,j1,j2 in diff if kind=='delete')}
(OUT/'Installation.json').write_text(json.dumps(report,indent=2));print(runtime);print(json.dumps(report,indent=2))
