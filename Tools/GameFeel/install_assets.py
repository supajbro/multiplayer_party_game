from pathlib import Path
import re,shutil,uuid
ROOT=Path.cwd();STAGE=ROOT/'Temp/GameFeelAuthoring'
def guid(p):return re.search(r'^guid: (\w+)',Path(str(p)+'.meta').read_text(),re.M)[1]
def copy_tree(relative):
 source=STAGE/relative;target=ROOT/relative
 for p in source.rglob('*'):
  if p.is_file():
   q=target/p.relative_to(source);q.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,q)
for relative in ['Assets/_Project/Art/Feedback','Assets/_Project/Audio/GameFeel','Assets/_Project/Prefabs/Feedback']:copy_tree(relative)
source=STAGE/'Assets/_Project/Settings/Feedback/GameFeel.asset'
if not source.exists():source=STAGE/'Assets/_Project/Resources/Feedback/GameFeel.asset'
config=ROOT/'Assets/_Project/Resources/Feedback/GameFeel.asset';config.parent.mkdir(parents=True,exist_ok=True)
shutil.copy2(source,config);shutil.copy2(Path(str(source)+'.meta'),Path(str(config)+'.meta'))
ref='{fileID: 11400000, guid: '+guid(config)+', type: 2}'
feel_guid=guid(ROOT/'Assets/_Project/Scripts/Feedback/PlayerGameFeel.cs')
ownership_guid=guid(ROOT/'Assets/_Project/Scripts/Networking/NetworkPlayerOwnership.cs')
controller_guids=[guid(ROOT/('Assets/_Project/Scripts/Gameplay/Vehicles/'+n+'.cs')) for n in ['TruckController','MagneticHoverboardController']]
changed=[]
for path in (ROOT/'Assets/_Project/Prefabs').rglob('*.prefab'):
 s=path.read_text(encoding='utf-8-sig',errors='replace')
 if not s.startswith('%YAML'):continue
 chunks=re.split(r'(?=^--- !u!)',s,flags=re.M)
 blocks={int(re.match(r'--- !u!\d+ &(-?\d+)',x)[1]):x for x in chunks if x.startswith('--- !u!')}
 original=s
 ownership=next((x for x in blocks.values() if ownership_guid in x),None)
 if ownership and feel_guid not in s:
  root_id=int(re.search(r'm_GameObject: \{fileID: (\d+)',ownership)[1])
  camera_id=int(re.search(r'm_playerCamera: \{fileID: (\d+)',ownership)[1])
  camera_go=int(re.search(r'm_GameObject: \{fileID: (\d+)',blocks[camera_id])[1])
  transform_id=int(re.search(r'component: \{fileID: (\d+)',blocks[camera_go])[1])
  parent_id=int(re.search(r'm_Father: \{fileID: (\d+)',blocks[transform_id])[1])
  go_id=8891246700000000001;motion_id=go_id+1;feel_id=go_id+2
  assert all(i not in blocks for i in [go_id,motion_id,feel_id])
  s=s.replace(blocks[root_id],blocks[root_id].replace('  m_Layer:',f'  - component: {{fileID: {feel_id}}}\n  m_Layer:',1),1)
  s=s.replace(blocks[parent_id],blocks[parent_id].replace(f'  - {{fileID: {transform_id}}}',f'  - {{fileID: {motion_id}}}',1),1)
  s=s.replace(blocks[transform_id],blocks[transform_id].replace(f'm_Father: {{fileID: {parent_id}}}',f'm_Father: {{fileID: {motion_id}}}'),1)
  common='  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n'
  s+=f'''--- !u!1 &{go_id}
GameObject:
{common}  serializedVersion: 6
  m_Component:
  - component: {{fileID: {motion_id}}}
  m_Layer: 0
  m_Name: FeedbackMotion
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{motion_id}
Transform:
{common}  m_GameObject: {{fileID: {go_id}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children:
  - {{fileID: {transform_id}}}
  m_Father: {{fileID: {parent_id}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!114 &{feel_id}
MonoBehaviour:
{common}  m_GameObject: {{fileID: {root_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {feel_guid}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: Assembly-CSharp::CouchGuys.Feedback.PlayerGameFeel
  m_settings: {ref}
  m_cameraMotion: {{fileID: {motion_id}}}
  m_camera: {{fileID: {camera_id}}}
'''
 for block in blocks.values():
  if any(g in block for g in controller_guids) and 'm_gameFeel:' not in block:
   assert block in s
   s=s.replace(block,block.rstrip()+'\n  m_gameFeel: '+ref+'\n',1)
 if s!=original:path.write_text(s,encoding='utf-8');changed.append(str(path.relative_to(ROOT)))
# Unity folder assets are explicit too; never regenerate existing GUIDs.
for folder in ['Assets/_Project/Scripts/Feedback','Assets/_Project/Art/Feedback','Assets/_Project/Audio/GameFeel','Assets/_Project/Prefabs/Feedback','Assets/_Project/Resources/Feedback']:
 p=ROOT/folder;meta=Path(str(p)+'.meta')
 if not meta.exists():meta.write_text(f'fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n')
print('\n'.join(changed));print('Exported feedback assets and connected saved prefabs.')
