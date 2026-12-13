"""Explicitly install the saved, stationary Flame Couch shop prefab."""
from pathlib import Path
import re,shutil,uuid
ROOT=Path(__file__).resolve().parents[1]
QA=Path('C:/Users/Jaden/AppData/Local/Temp/FlameCouch_QA')
rel=Path('Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab')
text=(QA/rel).read_text()
blocks=re.split(r'(?=--- !u!)',text)
network=next(b for b in blocks if '<PrefabId>k__BackingField:' in b)
network_id=re.search(r'--- !u!114 &(\d+)',network)[1]
script_guid=re.search(r'guid: (\w+)',(ROOT/'Packages/com.firstgeargames.fishnet/Runtime/Object/NetworkObject/NetworkObject.cs.meta').read_text())[1]
fixed=re.sub(r'm_Script: \{[^\n]+\}',f'm_Script: {{fileID: 11500000, guid: {script_guid}, type: 3}}',network)
text=text.replace(network,fixed)
text=text.replace('FishNet.Runtime.dll::FishNet.Object.NetworkObject','FishNet.Runtime::FishNet.Object.NetworkObject')
assert text.count('!u!114 ')==1,'Only NetworkObject belongs on this stationary prefab'
assert 'm_IsKinematic: 1' in text and 'm_UseGravity: 0' in text
(ROOT/rel).write_text(text)
shutil.copy2(QA/Path(str(rel)+'.meta'),ROOT/Path(str(rel)+'.meta'))
new_guid=re.search(r'guid: (\w+)',(ROOT/Path(str(rel)+'.meta')).read_text())[1]
old='{fileID: 5873252375396000528, guid: c81583f4afe8d854ea83fb3ab1808783, type: 3}'
new=f'{{fileID: {network_id}, guid: {new_guid}, type: 3}}'
for name in ['Assets/_Project/Settings/Shop/flamecouch_purchase.asset','Assets/_Project/Settings/NetworkSpawnablePrefabs.asset','Assets/DefaultPrefabObjects.asset']:
 p=ROOT/name;data=p.read_text();assert data.count(old)==1,name
 data=data.replace(old,new)
 if name.endswith('flamecouch_purchase.asset'):
  data=re.sub(r'm_spawnClearanceSize:.*', 'm_spawnClearanceSize: {x: 7.8, y: 3.3, z: 3.2}',data)
  data+='  m_allowStationaryPrefab: 1\n'
 p.write_text(data)
icon=ROOT/'Assets/_Project/Art/UI/VehicleShop/FlameCouch.png';icon.parent.mkdir(parents=True,exist_ok=True)
shutil.copy2(ROOT/'Assets/_Project/Models/FlameCouch/Review/Pass05_Perspective.png',icon)
icon_guid=uuid.uuid5(uuid.NAMESPACE_URL,'couchguys/flame-couch-shop-icon').hex
Path(str(icon)+'.meta').write_text(f'''fileFormatVersion: 2
guid: {icon_guid}
TextureImporter:
  serializedVersion: 13
  internalIDToNameTable: []
  externalObjects: {{}}
  mipmaps:
    enableMipMap: 0
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  maxTextureSize: 512
  textureFormat: 1
  isReadable: 0
  spriteMode: 1
  spritePixelsToUnits: 100
  spriteMeshType: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: {uuid.uuid5(uuid.NAMESPACE_URL,'couchguys/flame-couch-shop-sprite').hex}
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
''')
p=ROOT/'Assets/_Project/Settings/Shop/flamecouch.asset';data=p.read_text().replace('m_displayName: Flamecouch','m_displayName: Flame Couch')
data=re.sub(r'  m_description:.*?  m_price:', '  m_description: Four-seat red leather flame couch with rear exhausts and cyan hover discs.\n  m_price:',data,flags=re.S)
data=re.sub(r'  m_icon:.*',f'  m_icon: {{fileID: 21300000, guid: {icon_guid}, type: 3}}',data);p.write_text(data)
p=ROOT/'Assets/_Project/Prefabs/UI/VehicleShop/VehicleShopUI.prefab';data=p.read_text().replace('Title: Flamecouch','Title: Flame Couch').replace('4 seats \\xB7 Supercharged speed','4 seats \\xB7 Flame finish');p.write_text(data)
# Keep existing tests for the retired driving prefab; update the shop-specific assertion.
p=ROOT/'Assets/_Project/Tests/Editor/FlamecouchVehicleTests.cs';data=p.read_text()
data=data.replace('Is.EqualTo(PrefabPath));','Is.EqualTo("Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab"));',1)
data=data.replace('Assert.That(purchase.VehiclePrefab.GetComponent<TruckController>(), Is.Not.Null);','Assert.That(purchase.VehiclePrefab.GetComponent<TruckController>(), Is.Null);\n            Assert.That(purchase.VehiclePrefab.GetComponent<Rigidbody>().isKinematic, Is.True);\n            Assert.That(new SerializedObject(purchase).FindProperty("m_allowStationaryPrefab").boolValue, Is.True);',1)
p.write_text(data)
shutil.copy2(QA/'PrefabResults.txt',ROOT/'Artifacts/FlameCouch/PrefabResults.txt')
print('Installed',rel,'NetworkObject',network_id,'GUID',new_guid)
