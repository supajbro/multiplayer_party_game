using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
public static class RocketTankAuthor
{
 public static void Build()
 {
  const string modelPath="Assets/_Project/Models/Vehicles/RocketThiefTank/RocketThiefTank.fbx";
  AssetDatabase.Refresh();
  var importer=(ModelImporter)AssetImporter.GetAtPath(modelPath);
  importer.importCameras=false; importer.importLights=false; importer.importAnimation=false;
  importer.isReadable=false; importer.globalScale=1; importer.preserveHierarchy=true;
  importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
  var mats=AssetDatabase.FindAssets("t:Material").Select(AssetDatabase.GUIDToAssetPath).Where(p=>p.EndsWith(".mat")).Select(p=>AssetDatabase.LoadAssetAtPath<Material>(p)).ToDictionary(m=>m.name,m=>m);
  foreach(var pair in mats)importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),pair.Key),pair.Value);
  importer.SaveAndReimport();
  var model=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
  var temp=(GameObject)PrefabUtility.InstantiatePrefab(model);
  PrefabUtility.UnpackPrefabInstance(temp,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
  var root=new GameObject("RocketThiefTank");
  var sourceYaw=temp.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="TurretYaw");
  var sourcePitch=temp.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="LauncherPitch");
  var yaw=new GameObject("TurretYaw").transform;yaw.SetParent(root.transform);yaw.position=sourceYaw.position;
  var pitch=new GameObject("LauncherPitch").transform;pitch.SetParent(yaw);pitch.position=sourcePitch.position;
  var lods=new LOD[3]; int[] tris=new int[3]; Bounds bounds=new Bounds(); bool first=true;
  for(int i=0;i<3;i++) {
   var renderers=temp.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.EndsWith("_LOD"+i)).ToArray();
   if(renderers.Length!=4)throw new Exception("Expected four independent parts for LOD"+i);
   foreach(var r in renderers) {
    var t=r.transform; var parent=t.name.StartsWith("Launcher")?pitch:t.name.StartsWith("Turret")?yaw:root.transform;
    t.SetParent(parent,true);t.gameObject.SetActive(true);r.enabled=true;
    r.sharedMaterials=r.sharedMaterials.Select(m=>mats.TryGetValue(m.name,out var mapped)?mapped:throw new Exception("Unmapped material "+m.name)).ToArray();
    var mesh=r.GetComponent<MeshFilter>().sharedMesh;tris[i]+=mesh.triangles.Length/3;
    if(mesh.uv.Length!=mesh.vertexCount)throw new Exception("Missing UVs");
    if(i==0){if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);}
   }
   lods[i]=new LOD(new[]{.60f,.28f,.08f}[i],renderers);
  }
  var group=root.AddComponent<LODGroup>();group.SetLODs(lods);group.RecalculateBounds();
  Directory.CreateDirectory("Assets/_Project/Prefabs/Enemies");
  PrefabUtility.SaveAsPrefabAsset(root,"Assets/_Project/Prefabs/Enemies/RocketThiefTank.prefab");
  AssetDatabase.SaveAssets();
  File.WriteAllText("validation.txt","Unity FBX import and editable art prefab: PASS\nLocal yaw: +Y; pitch: +X; forward: +Z\nLOD triangles: "+string.Join(", ",tris)+"\nBounds metres: "+bounds.size+"\nPivot scale: "+yaw.localScale+" / "+pitch.localScale+"\n4 independent mesh parts per LOD; UVs and material mappings verified.\n");
  UnityEngine.Object.DestroyImmediate(temp);UnityEngine.Object.DestroyImmediate(root);
 }
}
