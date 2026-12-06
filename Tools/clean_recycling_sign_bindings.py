"""Remove only stale sign overrides/bindings left by replacing the requested signage."""
from pathlib import Path
import re,json
ROOT=Path(__file__).resolve().parents[1];STAGE=ROOT/'Temp/Depot02SurfaceConversion'
prefab=STAGE/'Assets/_Project/Prefabs/World/depot_02.prefab'
sign=(STAGE/'Assets/_Project/Prefabs/World/Depot02Details/RecyclingGuidance.prefab').read_text()
valid=set(re.findall(r'^--- !u!\d+ &(-?\d+)',sign,re.M));guid='84adab1684f503f40bcdf508726d5325'
before=prefab.read_text();counts={'obsoleteOverrides':0,'obsoleteStrippedRenderers':0,'obsoleteLightmapBindings':0}
pattern=r'(?m)^    - target: \{fileID: (-?\d+), guid: '+guid+r', type: 3\}\n      propertyPath: .*\n      value:.*\n      objectReference: .*\n'
def override(m):
    if m[1] in valid:return m[0]
    counts['obsoleteOverrides']+=1;return ''
result=re.sub(pattern,override,before)
dead=[]
pattern=r'(?m)^--- !u!23 &(-?\d+) stripped\nMeshRenderer:\n  m_CorrespondingSourceObject: \{fileID: (-?\d+), guid: '+guid+r', type: 3\}\n  m_PrefabInstance: .*\n  m_PrefabAsset: .*\n'
def stripped(m):
    if m[2] in valid:return m[0]
    dead.append(m[1]);counts['obsoleteStrippedRenderers']+=1;return ''
result=re.sub(pattern,stripped,result)
for fileid in dead:
    result,n=re.subn(r'(?m)^  - Renderer: \{fileID: '+fileid+r'\}\n    TextureIndex: \d+\n    ScaleOffset: .*\n','',result)
    counts['obsoleteLightmapBindings']+=n
    assert not re.search(r'fileID: '+fileid+r'\b',result),f'Unexpected remaining reference to removed sign renderer {fileid}'
prefab.write_text(result,newline='\n')
(ROOT/'Artifacts/RecyclingGuidance/Crafted/SignBindingCleanup.json').write_text(json.dumps(counts,indent=2))
print(counts)
