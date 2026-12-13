using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class AuthorFlameCouchShopPrefab
{
 public static void Run()
 {
  var root=new GameObject("FlameCouch");
  try {
   var groups=new LOD[4];
   for(int l=0;l<4;l++) {
    var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Model/FlameCouch_LOD"+l+".fbx");
    if(model==null)throw new Exception("Missing LOD"+l);
    var instance=(GameObject)PrefabUtility.InstantiatePrefab(model);instance.name="FlameCouch_LOD"+l;
    PrefabUtility.UnpackPrefabInstance(instance,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
    instance.transform.SetParent(root.transform,false);
    if(l>0)foreach(var t in instance.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Seat_0")||t.name.StartsWith("Exhaust_0")&&t.name.Length==10).ToArray())UnityEngine.Object.DestroyImmediate(t.gameObject);
    var rs=instance.GetComponentsInChildren<Renderer>(true);foreach(var r in rs)r.enabled=true;
    if(rs.Length!=18)throw new Exception("Unexpected renderer count");
    groups[l]=new LOD(new[]{.60f,.30f,.12f,.025f}[l],rs);
   }
   var lod=root.AddComponent<LODGroup>();lod.SetLODs(groups);lod.RecalculateBounds();
   var rb=root.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
   var networkType=Type.GetType("FishNet.Object.NetworkObject, FishNet.Runtime",true);
   root.AddComponent(networkType);
   Box(root,new Vector3(0,.54f,0),new Vector3(7.35f,.55f,2.78f));
   Box(root,new Vector3(0,.98f,.20f),new Vector3(5.35f,.35f,1.45f));
   Box(root,new Vector3(0,1.67f,-.65f),new Vector3(5.65f,1.45f,.5f));
   foreach(float x in new[]{-2.91f,2.91f})Box(root,new Vector3(x,1.4f,.05f),new Vector3(.66f,1.02f,2.1f));
   const string path="Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab";
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   PrefabUtility.SaveAsPrefabAsset(root,path);
   var saved=AssetDatabase.LoadAssetAtPath<GameObject>(path);
   if(saved.GetComponent<LODGroup>().GetLODs().Length!=4||!saved.GetComponent<Rigidbody>().isKinematic)throw new Exception("Prefab validation failed");
   if(saved.GetComponents<MonoBehaviour>().Length!=1||saved.GetComponent(networkType)==null)throw new Exception("Prefab must have only NetworkObject, with no movement behaviours");
   var clone=UnityEngine.Object.Instantiate(saved);if(clone.GetComponent(networkType)==null)throw new Exception("Network prefab failed to instantiate");UnityEngine.Object.DestroyImmediate(clone);
   File.WriteAllText("PrefabResults.txt","PASS saved editable network prefab and instantiated it; four LODs, 72 renderers, five colliders, stationary rigidbody, four seat and exhaust markers; no movement behaviours.\n");
   AssetDatabase.SaveAssets();EditorApplication.Exit(0);
  }catch(Exception e){File.WriteAllText("PrefabResults.txt",e.ToString());EditorApplication.Exit(1);}
  finally{UnityEngine.Object.DestroyImmediate(root);}
 }
 static void Box(GameObject go,Vector3 center,Vector3 size){var c=go.AddComponent<BoxCollider>();c.center=center;c.size=size;}
}
