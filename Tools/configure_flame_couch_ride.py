"""Explicit serialized authoring; never runs on import or Play mode."""
from pathlib import Path
import re,uuid
ROOT=Path(__file__).resolve().parents[1]
def guid(key):return uuid.uuid5(uuid.NAMESPACE_URL,'couchguys/flame-couch-ride/'+key).hex
assert guid('FlameCouchController') not in (ROOT/'Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab').read_text(),'Already configured; preserve Inspector edits'
for name in ['FlameCouchSettings','FlameCouchController','FlameCouchRoute']:
 p=ROOT/f'Assets/_Project/Scripts/Gameplay/Vehicles/{name}.cs.meta'
 if not p.exists():p.write_text(f'fileFormatVersion: 2\nguid: {guid(name)}\n')
p=ROOT/'Assets/_Project/Scripts/Player/PlayerTruckInteractor.FlameCouch.cs.meta'
if not p.exists():p.write_text(f'fileFormatVersion: 2\nguid: {guid("player-partial")}\n')
asset=ROOT/'Assets/_Project/Settings/Vehicles/FlameCouchRideSettings.asset'
asset.write_text(f'''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {guid('FlameCouchSettings')}, type: 3}}
  m_Name: FlameCouchRideSettings
  m_EditorClassIdentifier: Assembly-CSharp::CouchGuys.Gameplay.Vehicles.FlameCouchSettings
  DepotSpeed: 2.5
  DepotAcceleration: 1.5
  Braking: 14
  MainRoadPause: 3
  MaximumSpeed: 65
  Acceleration: 9
  TurnDegreesPerSecond: 100
  HoverClearance: 0.12
  GarageInsideDistance: 5
  GarageOutsideDistance: 6
  RoadJoinDistance: 8
  TurnRadius: 5
  DepartureLocalWaypoints: []
  InteractionRange: 2.4
  InteractionCooldown: 0.3
  SeatedRootOffset: {{x: 0, y: 0, z: 0}}
  HopHeight: 0.75
  HopDuration: 0.7
  ExitClearance: 1.2
  CameraDistance: 8
  CameraHeight: 0.5
  LookSensitivity: 0.12
  MinimumPitch: -65
  MaximumPitch: 70
  CameraFollowSmoothing: 14
  CameraRotationSmoothing: 18
  CameraCollisionRadius: 0.25
''')
meta=Path(str(asset)+'.meta')
if not meta.exists():meta.write_text(f'fileFormatVersion: 2\nguid: {guid("settings-asset")}\nNativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
p=ROOT/'Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab';data=p.read_text()
assert guid('FlameCouchController') not in data,'Already configured; preserve Inspector edits'
blocks=re.split(r'(?=--- !u!)',data)
net=next(b for b in blocks if '<PrefabId>k__BackingField:' in b)
netid=re.search(r'--- !u!114 &(\d+)',net)[1];rootid=re.search(r'm_GameObject: \{fileID: (\d+)',net)[1]
go=next(b for b in blocks if b.startswith('--- !u!1 &'+rootid+'\n'))
roottrid=re.search(r'- component: \{fileID: (\d+)',go)[1]
roottr=next(b for b in blocks if b.startswith('--- !u!4 &'+roottrid+'\n'))
rb=next(b for b in blocks if b.startswith('--- !u!54') and f'm_GameObject: {{fileID: {rootid}}}' in b)
rbid=re.search(r'--- !u!54 &(\d+)',rb)[1]
seats=[]
for i in range(1,5):
 b=next(b for b in blocks if f'  m_Name: Seat_0{i}\n' in b)
 seats.append(re.search(r'- component: \{fileID: (\d+)',b)[1])
controller='90011001';nt='90011002';camera='90011101';entries=[str(90011201+i*10) for i in range(4)]
data=data.replace(go,go.replace('  m_Layer:',f'  - component: {{fileID: {nt}}}\n  - component: {{fileID: {controller}}}\n  m_Layer:',1))
root_updated=roottr.replace('  m_LocalScale: {x: 1, y: 1, z: 1}','  m_LocalScale: {x: 0.94, y: 0.94, z: 0.94}')
data=data.replace(roottr,root_updated.replace('  m_Father:', ''.join(f'  - {{fileID: {t}}}\n' for t in [camera]+entries)+'  m_Father:',1))
data=data.replace(net,net.replace('  NetworkBehaviours: []',f'  NetworkBehaviours:\n  - {{fileID: {nt}}}\n  - {{fileID: {controller}}}'))
old=(ROOT/'Assets/_Project/Prefabs/Vehicles/Flamecouch.prefab').read_text()
ntblock=next(b for b in re.split(r'(?=--- !u!)',old) if 'FishNet.Component.Transforming.NetworkTransform' in b)
ntblock=re.sub(r'--- !u!114 &\d+',f'--- !u!114 &{nt}',ntblock,1)
ntblock=re.sub(r'm_GameObject: \{fileID: \d+\}',f'm_GameObject: {{fileID: {rootid}}}',ntblock)
ntblock=re.sub(r'(?:_addedNetworkObject|_networkObjectCache): \{fileID: \d+\}',lambda m:m[0].split(':')[0]+f': {{fileID: {netid}}}',ntblock)
ntblock=ntblock.replace('_componentConfiguration: 2','_componentConfiguration: 0')
ntblock=ntblock.replace('  m_Name: \n','  m_Name:\n')
data+=ntblock
data+=f'''--- !u!114 &{controller}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {rootid}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {guid('FlameCouchController')}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: Assembly-CSharp::CouchGuys.Gameplay.Vehicles.FlameCouchController
  _componentIndexCache: 1
  _addedNetworkObject: {{fileID: {netid}}}
  _networkObjectCache: {{fileID: {netid}}}
  m_settings: {{fileID: 11400000, guid: {guid('settings-asset')}, type: 2}}
  m_body: {{fileID: {rbid}}}
  m_interpolateOnServer: 1
  m_seats:
'''+''.join(f'  - {{fileID: {t}}}\n' for t in seats)+'  m_entries:\n'+''.join(f'  - {{fileID: {t}}}\n' for t in entries)+f'  m_cameraTarget: {{fileID: {camera}}}\n'
def empty(name,trid,pos):
 goid=str(int(trid)+1)
 return f'''--- !u!1 &{goid}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {trid}}}
  m_Layer: 0
  m_Name: {name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{trid}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {goid}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: {pos[0]}, y: {pos[1]}, z: {pos[2]}}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: {roottrid}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
'''
data+=empty('CameraTarget',camera,(0,1.6,0))
for i,t in enumerate(entries):data+=empty(f'Entry_0{i+1}',t,((1.5-i)*1.3054,.1,2.5))
assert data.count('@@')==0
p.write_text(data)
p=ROOT/'Assets/_Project/Settings/Shop/flamecouch_purchase.asset';p.write_text(p.read_text().replace('m_allowStationaryPrefab: 1','m_allowStationaryPrefab: 0'))
p=ROOT/'Assets/_Project/Prefabs/World/UphillExitRestriction.prefab';p.write_text(p.read_text().replace('{fileID: 5873252375396000528, guid: c81583f4afe8d854ea83fb3ab1808783, type: 3}',f'{{fileID: {netid}, guid: 76d280ebece72d84f89f36677faa96ba, type: 3}}'))
print('Configured Flame Couch with four entry markers, settings, controller and server NetworkTransform.')
