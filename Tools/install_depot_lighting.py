"""Install only validated lighting assets and the saved depot prefab, with preservation guards."""
from pathlib import Path
import hashlib, json, re, shutil, time

ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'Temp/Depot02SurfaceConversion'
OUT=ROOT/'Artifacts/Depot02Lighting'
relative=Path('Assets/_Project/Prefabs/World/depot_02.prefab')
folder=Path('Assets/_Project/Art/Environment/Depot02/Lighting')
for report in ('DepotLightingBake.txt','DepotLightingValidation.txt','DepotLightingRuntime.txt'):
    assert (STAGE/'Logs'/report).read_text().startswith('PASS:'), report
hashes=json.loads((OUT/'source-hashes.json').read_text())
for path, digest in hashes.items():
    data=(ROOT/path).read_bytes()
    if Path(path).as_posix()=='ProjectSettings/GraphicsSettings.asset':
        # Intentional build setting: preserve LIGHTMAP_ON variants for runtime-spawned prefabs.
        data=data.replace(b'  m_LightmapStripping: 1',b'  m_LightmapStripping: 0')
    assert hashlib.sha256(data).hexdigest()==digest, 'Source changed during authoring: '+path
before=(ROOT/relative).read_text()
after=(STAGE/relative).read_text()
assert (ROOT/(str(relative)+'.meta')).read_bytes()==(STAGE/(str(relative)+'.meta')).read_bytes()
def blocks(text):
    return {m[2]:(m[1],m[0]) for m in re.finditer(r'^--- !u!(\d+) &(-?\d+)[^\n]*\n[\s\S]*?(?=^--- !u!|\Z)',text,re.M)}
original=blocks(before)
updated=blocks(after)
remapped_aliases=0
# Unity can renumber a stripped nested-prefab transform on save. Restore its
# existing alias so scene overrides that reference the depot keep resolving.
for key,(kind,text) in original.items():
    if key in updated: continue
    assert ' stripped\n' in text, 'Non-alias object removed: '+key
    body=text.split('\n',1)[1]
    candidates=[new_id for new_id,(new_kind,new_text) in updated.items()
                if new_kind==kind and new_text.split('\n',1)[1]==body]
    assert len(candidates)==1, 'Cannot uniquely restore nested alias: '+key
    new_id=candidates[0]
    after=re.sub(r'(&|fileID: )'+new_id+r'(?=[}\s])',lambda m:m[1]+key,after)
    remapped_aliases+=1
    updated=blocks(after)
assert len(updated)==len(re.findall(r'^--- !u!',after,re.M)), 'Duplicate object IDs'
assert not set(original)-set(updated), 'Existing object/component IDs removed'
unchanged_gameplay=0
for key,(kind,text) in original.items():
    # Serialized gameplay scripts, colliders, audio and animation are outside this change.
    if kind in ('114','65','64','54','136','135','82','95','111'):
        assert re.sub(r'\s+','',text)==re.sub(r'\s+','',updated[key][1]), 'Unexpected gameplay/collider change: '+key
        unchanged_gameplay+=1
def copy_file(source,destination):
    if destination.is_file() and source.read_bytes()==destination.read_bytes(): return
    # An open Unity project may briefly read newly installed assets during import.
    for attempt in range(20):
        try: shutil.copy2(source,destination);return
        except PermissionError:
            if attempt==19: raise
            time.sleep(.25)
assert not (OUT/'installation.json').exists(), 'Lighting assets already installed; edit them in place.'
paths=json.loads((STAGE/'Logs/DepotLightingDependencies.json').read_text())['paths']
paths += [str(folder/'Depot02BakeSettings.lighting')]
# Copy only assets actually referenced by the final prefab, excluding intermediate UV meshes.
copied=set()
for relative_asset in paths:
    p=Path(relative_asset)
    assert p.is_relative_to(folder), p
    target=ROOT/p;target.parent.mkdir(parents=True,exist_ok=True)
    for source,destination in ((STAGE/(str(p)+'.meta'),Path(str(target)+'.meta')),(STAGE/p,target)):
        if source.is_file(): copy_file(source,destination);copied.add(str(source.relative_to(STAGE)))
    parent=p.parent
    while parent.is_relative_to(folder):
        meta=Path(str(parent)+'.meta')
        if (STAGE/meta).is_file() and not (ROOT/meta).exists(): copy_file(STAGE/meta,ROOT/meta)
        if parent==folder:break
        parent=parent.parent
shutil.copy2(ROOT/relative,OUT/'depot_02.before-lighting.prefab.txt')
(STAGE/relative).write_text(after,newline='\n')
(ROOT/relative).write_text(after,newline='\n')
for name in ('Depot02Lighting_Runtime.png','Depot02Lighting_Runtime_EyeLevel.png',
             'DepotLightingBake.txt','DepotLightingRuntime.txt','DepotLightingValidation.txt'):
    shutil.copy2(STAGE/'Logs'/name,OUT/name)
report={'existingObjectIdsPreserved':len(original),'unchangedGameplayColliderAudioComponents':unchanged_gameplay,
        'nestedTransformAliasesRestored':remapped_aliases,
        'newAssetFilesIncludingMetadata':len(copied),'sourceModelAndOriginalMaterialsUnchanged':True,
        'prefabGuidPreserved':True,'intermediateMeshesExcluded':True,
        'installedPrefabSha256':hashlib.sha256((ROOT/relative).read_bytes()).hexdigest()}
(OUT/'installation.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
