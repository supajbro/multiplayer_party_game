"""Install explicitly authored suburbs assets, preserving current project work and prefab IDs."""
from pathlib import Path
import json, hashlib, re, shutil, time
ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Temp/Depot02SurfaceConversion'
OUT=ROOT/'Artifacts/SuburbsConceptImplementation'
manifest=json.loads((STAGE/'Logs/SuburbsConceptAssets.json').read_text())
hashes=json.loads((OUT/'source-hashes.json').read_text())
assert (STAGE/'Logs/SuburbsConceptBuild.txt').read_text().startswith('PASS:')
assert (STAGE/'Logs/SuburbsExteriorRuntime.txt').read_text().startswith('PASS:')
assert (STAGE/'Logs/SuburbsConceptValidation.txt').read_text().startswith('PASS:')
assert (STAGE/'Logs/Suburbs_OutsideDepot_Runtime.png').stat().st_mtime > (STAGE/manifest['artFolder']/'AfternoonCloudPanorama.exr').stat().st_mtime,'Capture predates the final sky'
def copy(src,dst):
    dst.parent.mkdir(parents=True,exist_ok=True)
    if dst.is_file() and src.read_bytes()==dst.read_bytes():return
    for attempt in range(20):
        try:shutil.copy2(src,dst);return
        except PermissionError:
            if attempt==19:raise
            time.sleep(.25)
def blocks(text):
    return {m[2]:(m[1],m[0]) for m in re.finditer(r'^--- !u!(\d+) &(-?\d+)[^\n]*\n[\s\S]*?(?=^--- !u!|\Z)',text,re.M)}
protected=0
for name in manifest['modified']:
    p=Path(name)
    digest=hashes.get(str(p))
    assert digest and hashlib.sha256((ROOT/p).read_bytes()).hexdigest()==digest,'Source changed: '+name
    assert (ROOT/(name+'.meta')).read_bytes()==(STAGE/(name+'.meta')).read_bytes(),'GUID changed: '+name
    if p.suffix=='.prefab':
        original=blocks((ROOT/p).read_text());updated=blocks((STAGE/p).read_text())
        assert not set(original)-set(updated),'Removed prefab object IDs: '+name
        for key,(kind,body) in original.items():
            if kind in ('114','65','64','54','136','135','82','95','111','4'):
                assert re.sub(r'\s+','',body)==re.sub(r'\s+','',updated[key][1]),'Gameplay/hierarchy change: '+name+' '+key
                protected+=1
    if name=='Assets/_Project/Settings/Regions/Region_Suburbs.asset':
        remove_environment=lambda text:re.sub(r'(?ms)^  m_environment:\n.*?(?=^  m_[A-Za-z]|\Z)','',text)
        before=re.sub(r'\s+','',remove_environment((ROOT/p).read_text()))
        after=re.sub(r'\s+','',remove_environment((STAGE/p).read_text()))
        assert before==after,'Unexpected region layout/gameplay settings change'
# Asset files and their GUIDs arrive together; metadata is written first during live import.
count=0
for name in (manifest['artFolder'],manifest['prefabFolder']):
    folder=Path(name)
    assert not (ROOT/folder).exists(),'Already installed: '+name
    files=[p for p in (STAGE/folder).rglob('*') if p.is_file()]
    for src in sorted(files,key=lambda p:(p.suffix!='.meta',str(p))):
        copy(src,ROOT/src.relative_to(STAGE));count+=1
    if (STAGE/(name+'.meta')).is_file() and not (ROOT/(name+'.meta')).exists():copy(STAGE/(name+'.meta'),ROOT/(name+'.meta'))
for name in manifest['modified']:
    p=Path(name);copy(ROOT/p,OUT/'Before'/p);copy(STAGE/p,ROOT/p)
for name in ('SuburbsConceptBuild.txt','SuburbsConceptValidation.txt','SuburbsExteriorRuntime.txt'):
    copy(STAGE/'Logs'/name,OUT/name)
for source,target in (('Suburbs_OutsideDepot_Runtime.png','Implemented_Runtime.png'),
                      ('Suburbs_OutsideDepot_Angle_Runtime.png','Implemented_Runtime_Alternate.png'),
                      ('Suburbs_DepotFront_Runtime.png','Implemented_Runtime_DepotFront.png')):
    copy(STAGE/'Logs'/source,OUT/target)
report={'modifiedAssets':manifest['modified'],'newAssetFilesIncludingMetadata':count,
        'protectedPrefabGameplayAndTransformBlocksUnchanged':protected,
        'roadLayoutAndBuildingPlacementsUnchanged':True,'runtimeCaptureSeed':95123,
        'cameraLocalPosition':[-4.5,2.4,14],'cameraLocalTarget':[12,2,65],
        'imageSize':[1920,1080],'runtimeCloudSimulation':False}
(OUT/'installation.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
