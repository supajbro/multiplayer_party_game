"""Explicit serialized prefab repair; no Unity import/runtime hooks."""
from pathlib import Path
import re
import math
import sys

ROOT = Path(__file__).resolve().parents[1]
VISUAL = ROOT / 'Assets/_Project/Prefabs/Enemies/GrappleThiefVisual.prefab'
ENEMY = ROOT / 'Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab'
PIVOT = 900000000000000101
GO = 900000000000000100
HAND = 5419186088680639420
GUN = 8241161630082163814
INSTANCE = 8241161630082164214
GUID = '20e58c28bd3444a9841eea921ba60e64'
HANDLE = (0, -.0334, -.0663)

def cross(a, b):
    return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])

def rotate(q, v):
    uv = cross(q[:3], v)
    uuv = cross(q[:3], uv)
    return tuple(v[i] + 2*(q[3]*uv[i]+uuv[i]) for i in range(3))

def vector(v):
    return '{' + ', '.join(f'{k}: {x:.10g}' for k, x in zip('xyzw', v)) + '}'

def repair():
    visual = VISUAL.read_text()
    enemy = ENEMY.read_text()
    assert 'm_Name: WeaponGrip' not in visual, 'Already repaired; use Unity Check to validate.'
    head, instance = visual.split(f'--- !u!1001 &{INSTANCE}\n', 1)
    def read(prop):
        return float(re.search(r'propertyPath: '+re.escape(prop)+r'\n      value: ([^\n]+)', instance)[1])
    position = tuple(read('m_LocalPosition.'+a) for a in 'xyz')
    scale = tuple(read('m_LocalScale.'+a) for a in 'xyz')
    rotation = tuple(read('m_LocalRotation.'+a) for a in 'xyzw')
    offset = tuple(s*h for s,h in zip(scale,HANDLE))
    delta = rotate(rotation, offset)
    palm = tuple(p+d for p,d in zip(position,delta))
    instance = instance.replace(f'm_TransformParent: {{fileID: {HAND}}}', f'm_TransformParent: {{fileID: {PIVOT}}}', 1)
    for kind, values in [('Position', tuple(-x for x in offset)), ('Rotation', (0,0,0,1))]:
        for a,x in zip('xyzw', values):
            instance, count = re.subn(r'(propertyPath: m_Local'+kind+r'\.'+a+r'\n      value: )[^\n]+', lambda m: m[1]+f'{x:.10g}', instance)
            assert count == 1
    hand_header = f'--- !u!4 &{HAND}\n'
    before, hand = head.split(hand_header, 1)
    hand_block, after = hand.split('--- !u!', 1)
    assert f'- {{fileID: {GUN}}}' in hand_block
    hand_block = hand_block.replace(f'- {{fileID: {GUN}}}', f'- {{fileID: {PIVOT}}}')
    head = before + hand_header + hand_block + '--- !u!' + after
    pivot = f'''--- !u!1 &{GO}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {PIVOT}}}
  m_Layer: 0
  m_Name: WeaponGrip
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{PIVOT}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {GO}}}
  serializedVersion: 2
  m_LocalRotation: {vector(rotation)}
  m_LocalPosition: {vector(palm)}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children:
  - {{fileID: {GUN}}}
  m_Father: {{fileID: {HAND}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
'''
    muzzle = f'''--- !u!4 &8241161630082163815 stripped
Transform:
  m_CorrespondingSourceObject: {{fileID: 401, guid: {GUID}, type: 3}}
  m_PrefabInstance: {{fileID: {INSTANCE}}}
  m_PrefabAsset: {{fileID: 0}}
'''
    visual = head + pivot + f'--- !u!1001 &{INSTANCE}\n' + instance + muzzle
    old = f'm_CorrespondingSourceObject: {{fileID: {GUN}, guid: 0ebcf848d2c524847af4583de904d6a4, type: 3}}'
    assert enemy.count(old) == 1
    enemy = enemy.replace(old, f'm_CorrespondingSourceObject: {{fileID: {PIVOT}, guid: 0ebcf848d2c524847af4583de904d6a4, type: 3}}')
    # Prove the split preserves the original rest pose and centers the handle.
    corrected = rotate(rotation, tuple(-x for x in offset))
    assert max(abs(palm[i]+corrected[i]-position[i]) for i in range(3)) < 1e-8
    assert '--- !u!4 &8241161630082163815 stripped' in visual
    ids = re.findall(r'^--- !u!\d+ &(\d+)', visual, re.M)
    assert len(ids) == len(set(ids)), 'Duplicate serialized object IDs'
    VISUAL.write_text(visual, newline='\n')
    ENEMY.write_text(enemy, newline='\n')
    print('Repaired saved grip and muzzle references. Rest pose preserved; handle is centered on aiming pivot.')

def check():
    visual, enemy = VISUAL.read_text(), ENEMY.read_text()
    weapon = (ROOT / 'Assets/_Project/Prefabs/Weapons/GrappleGun.prefab').read_text()
    def block(text, uid):
        return re.search(r'^--- !u!\d+ &' + str(uid) + r'(?: stripped)?\n(.*?)(?=^--- !u!|\Z)', text, re.M | re.S)[1]
    def xyz(text, key):
        return tuple(float(x) for x in re.search(re.escape(key)+r': \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}', text).groups())
    for text in (visual, enemy, weapon):
        ids = re.findall(r'^--- !u!\d+ &(\d+)', text, re.M)
        assert len(ids) == len(set(ids)), 'Duplicate object IDs'
    assert f'- {{fileID: {PIVOT}}}' in block(visual, HAND)
    assert f'm_Father: {{fileID: {HAND}}}' in block(visual, PIVOT)
    instance = block(visual, INSTANCE)
    assert f'm_TransformParent: {{fileID: {PIVOT}}}' in instance
    assert f'fileID: {PIVOT}, guid: 0ebcf848d2c524847af4583de904d6a4' in block(enemy, 5311601948896358613)
    assert 'fileID: 8241161630082163815, guid: 0ebcf848d2c524847af4583de904d6a4' in block(enemy, 5311601948896358612)
    assert f'fileID: 401, guid: {GUID}' in block(visual, 8241161630082163815)
    assert 'm_Father: {fileID: 400}' in block(weapon, 401)
    assert (ROOT / 'Assets/_Project/Prefabs/Weapons/GrappleGun.prefab.meta').read_text().find('guid: '+GUID) >= 0
    def prop(kind, axis):
        return float(re.search(r'propertyPath: m_Local'+kind+r'\.'+axis+r'\n      value: ([^\n]+)', instance)[1])
    position = tuple(prop('Position', a) for a in 'xyz')
    scale = tuple(prop('Scale', a) for a in 'xyz')
    assert tuple(prop('Rotation', a) for a in 'xyzw') == (0, 0, 0, 1)
    muzzle = xyz(block(weapon, 401), 'm_LocalPosition')
    # All aim rotations must preserve the handle point; barrel socket remains close to it.
    maximum = 0
    for yaw in range(0, 360, 5):
        for pitch in (-80, -40, 0, 40, 80):
            y, p = math.radians(yaw)/2, math.radians(pitch)/2
            q = (math.cos(y)*math.sin(p), math.sin(y)*math.cos(p), -math.sin(y)*math.sin(p), math.cos(y)*math.cos(p))
            handle = rotate(q, tuple(position[i]+scale[i]*HANDLE[i] for i in range(3)))
            maximum = max(maximum, math.sqrt(sum(x*x for x in handle)))
            shot = rotate(q, tuple(position[i]+scale[i]*muzzle[i] for i in range(3)))
            # Robot rig is imported at 91.5, visual fit is .783899.
            distance = math.sqrt(sum(x*x for x in shot))*91.5*.783899
            assert distance < .7, 'Muzzle too far from hand'
    assert maximum < 1e-10, 'Handle drifts from pivot'
    report = f'PASS: serialized hand/grip/gun/muzzle reference chain; unique IDs; 360 aiming rotations; maximum local handle error {maximum:.3g}; muzzle distance from grip {distance:.3f} world units.\nUnity animation/runtime validation blocked by licensing initialization.\n'
    destination = ROOT / 'Artifacts/GrappleThief/GripRepair/StaticValidation.txt'
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text(report)
    print(report)

if __name__ == '__main__':
    if '--check' not in sys.argv:
        repair()
    check()
