using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class ValidateFlameCouchShopInstallation
{
 public static void Run()
 {
  const string root="C:/Users/Jaden/Documents/MyUnityProjects/multiplayer_party_game/";
  string log=root+"Artifacts/FlameCouch/ShopValidation.txt";
  try {
   var path="Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab";
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(prefab==null)throw new Exception("Prefab missing");
   var networkType=Type.GetType("FishNet.Object.NetworkObject, FishNet.Runtime",true);
   if(prefab.GetComponent(networkType)==null||prefab.GetComponentsInChildren<MonoBehaviour>(true).Length!=1)throw new Exception("Expected only NetworkObject");
   var clone=UnityEngine.Object.Instantiate(prefab);if(!clone.GetComponent<Rigidbody>().isKinematic||clone.GetComponent<Rigidbody>().useGravity)throw new Exception("Must remain stationary");
   var levels=clone.GetComponent<LODGroup>().GetLODs();if(levels.Length!=4)throw new Exception("LOD setup");
   var expected=new[]{42724,27940,13088,4386};
   for(int i=0;i<4;i++)if(levels[i].renderers.Sum(r=>r.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3)!=expected[i])throw new Exception("Wrong model or LOD triangles");
   foreach(var r in clone.GetComponentsInChildren<MeshRenderer>(true))if(r.sharedMaterials.Any(m=>m==null||m.shader.name!="Universal Render Pipeline/Lit"))throw new Exception("Material missing");
   if(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ShopIcons/FlameCouch.png")==null)throw new Exception("Shop thumbnail sprite missing");
   string guid;long id;AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab.GetComponent(networkType),out guid,out id);
   string reference="{fileID: "+id+", guid: "+guid+", type: 3}";
   foreach(var asset in new[]{"Assets/_Project/Settings/Shop/flamecouch_purchase.asset","Assets/_Project/Settings/NetworkSpawnablePrefabs.asset","Assets/DefaultPrefabObjects.asset"}) {
    string data=File.ReadAllText(root+asset);if(data.Split(new[]{reference},StringSplitOptions.None).Length!=2||data.Contains("c81583f4afe8d854ea83fb3ab1808783"))throw new Exception("Purchase/registration reference: "+asset);
   }
   var purchase=File.ReadAllText(root+"Assets/_Project/Settings/Shop/flamecouch_purchase.asset");if(!purchase.Contains("m_allowStationaryPrefab: 1"))throw new Exception("Stationary purchase flag");
   var installed=File.ReadAllText(root+path);if(!installed.Contains("guid: 26b716c41e9b56b4baafaf13a523ba2e"))throw new Exception("Project NetworkObject script reference");
   UnityEngine.Object.DestroyImmediate(clone);
   File.WriteAllText(log,"PASS new saved FishNet prefab instantiates; no movement components; kinematic physics; four LODs with expected model meshes and URP materials; shop thumbnail imports as sprite; purchase and both network registries reference the new prefab exactly once.\nLive multiplayer shop transaction was not playtested.\n");EditorApplication.Exit(0);
  }catch(Exception e){File.WriteAllText(log,e.ToString());EditorApplication.Exit(1);}
 }
}
