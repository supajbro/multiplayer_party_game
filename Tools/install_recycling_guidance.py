"""Install the headless-authored guidance; preserve every existing depot object."""
from pathlib import Path
import re
import shutil

root = Path(__file__).resolve().parents[1]
stage = root / 'Temp/Depot02SurfaceConversion'
report = (stage / 'Logs/RecyclingGuidance.txt').read_text().splitlines()
assert report[0].startswith('PASS:')
guid, transform_id = report[1:3]
for relative in ['Assets/_Project/Generated/Depot02/RecyclingGuidance',
                 'Assets/_Project/Prefabs/World/Depot02Details/RecyclingGuidance.prefab']:
    source = stage / relative
    destination = root / relative
    assert not destination.exists(), f'Refusing to overwrite {destination}'
    if source.is_dir():
        shutil.copytree(source, destination)
    else:
        shutil.copy2(source, destination)
    shutil.copy2(str(source) + '.meta', str(destination) + '.meta')

prefab = root / 'Assets/_Project/Prefabs/World/depot_02.prefab'
original = prefab.read_text()
parent = '7458685624488558582'
instance, stripped = '7362298805417000101', '7362298805417000102'
assert instance not in original and stripped not in original
match = re.search(r'(?ms)^--- !u!4 &' + parent + r'\n.*?(?=^--- !u!)', original)
assert match
old = match.group()
new = old.replace('  m_Children:\n', '  m_Children:\n  - {fileID: ' + stripped + '}\n', 1)
addition = f'''--- !u!1001 &{instance}
PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {{fileID: {parent}}}
    m_Modifications:
'''
for property_path, value in [('m_LocalPosition.x', '.55205363'), ('m_LocalPosition.y', '0'),
                              ('m_LocalPosition.z', '7.6787977'), ('m_LocalRotation.w', '1'),
                              ('m_LocalRotation.x', '0'), ('m_LocalRotation.y', '0'), ('m_LocalRotation.z', '0')]:
    addition += f'''    - target: {{fileID: {transform_id}, guid: {guid}, type: 3}}
      propertyPath: {property_path}
      value: {value}
      objectReference: {{fileID: 0}}
'''
addition += f'''    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {{fileID: 100100000, guid: {guid}, type: 3}}
--- !u!4 &{stripped} stripped
Transform:
  m_CorrespondingSourceObject: {{fileID: {transform_id}, guid: {guid}, type: 3}}
  m_PrefabInstance: {{fileID: {instance}}}
  m_PrefabAsset: {{fileID: 0}}
'''
result = original.replace(old, new, 1) + addition
assert result.removesuffix(addition).replace(new, old, 1) == original
prefab.write_text(result, newline='\n')
shutil.copy2(prefab, stage / prefab.relative_to(root))
print(report[0])
print('Installed nested guidance prefab; all pre-existing depot serialized data preserved.')
