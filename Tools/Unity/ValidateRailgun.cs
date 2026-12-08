using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Linq;
using System.Text;
public static class ValidateRailgun {
 public static void Run() {
  var log=new StringBuilder();int errors=0;
  Action<bool,string> check=(ok,msg)=>{log.AppendLine((ok?"PASS ":"FAIL ")+msg);if(!ok)errors++;};
  const string folder="Assets/_Project/Models/Weapons/Railgun/";
  var model=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"GnomeRailgun.fbx");
  check(model!=null,"FBX imports");
  if(model!=null) {
   var instance=UnityEngine.Object.Instantiate(model);instance.name="GnomeRailgun";
   var renderers=instance.GetComponentsInChildren<MeshRenderer>(true);
   check(renderers.Length>0,"Mesh renderers present");
   foreach(var r in renderers)foreach(var m in r.sharedMaterials)check(m!=null&&m.shader.name=="Universal Render Pipeline/Lit","URP material "+(m?m.name:"NULL"));
   var meshes=instance.GetComponentsInChildren<MeshFilter>().Select(m=>m.sharedMesh).ToArray();
   check(meshes.All(m=>m.uv.Length==m.vertexCount),"UV0 on every mesh");
   check(meshes.All(m=>m.normals.Length==m.vertexCount),"Normals on every mesh");
   int tris=meshes.Sum(m=>m.triangles.Length/3);check(tris<30000,"Triangle budget < 30000: "+tris);
   var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
   check(bounds.size.z>.60f&&bounds.size.z<.85f,"Metre scale and +Z longitudinal axis, bounds="+bounds);
   foreach(var name in new[]{"GripSocket","RightHandSocket","LeftHandSocket","MuzzleSocket"})check(instance.GetComponentsInChildren<Transform>().Any(t=>t.name==name),"Attachment "+name);
   var grip=instance.GetComponentsInChildren<Transform>().First(t=>t.name=="GripSocket");
   var muzzle=instance.GetComponentsInChildren<Transform>().First(t=>t.name=="MuzzleSocket");
   check(grip.position.magnitude<.001f,"Grip pivot at origin");
   check(muzzle.position.z>.45f&&muzzle.position.y>.10f,"Muzzle points +Z: "+muzzle.position);
   check(Vector3.Dot(muzzle.forward,Vector3.forward)>.99f,"Muzzle VFX forward axis +Z");
   foreach(var name in new[]{"EnergyCore","EnergyRings"}) {
    var e=instance.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r=>r.name==name);
    check(e!=null,name+" separate renderer");
    if(e)check(e.sharedMaterial.IsKeywordEnabled("_EMISSION")&&e.sharedMaterial.GetColor("_EmissionColor").maxColorComponent>1,name+" HDR emission editable");
   }
   check(instance.GetComponentsInChildren<MonoBehaviour>(true).Length==0,"Model only; no gameplay scripts");
   const string prefabs="Assets/_Project/Prefabs/Weapons/Railgun";
   Directory.CreateDirectory(prefabs);AssetDatabase.Refresh();
   PrefabUtility.SaveAsPrefabAsset(instance,prefabs+"/GnomeRailgun.prefab");
   check(AssetDatabase.LoadAssetAtPath<GameObject>(prefabs+"/GnomeRailgun.prefab")!=null,"Saved editable visual prefab");
   UnityEngine.Object.DestroyImmediate(instance);
  }
  AssetDatabase.SaveAssets();File.WriteAllText("Logs/RailgunValidation.txt",log.ToString());Debug.Log(log.ToString());EditorApplication.Exit(errors==0?0:1);
 }
}
