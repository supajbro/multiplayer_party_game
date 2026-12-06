// Explicit headless mesh edit; never rebuilds or saves the existing prefab hierarchy.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class RemoveDepot02Ribbons
{
    [Serializable] public class Replacement { public string oldGuid,newGuid;public long oldId,newId;public int removedTriangles; }
    [Serializable] public class Report { public Replacement[] replacements; }
    public static void Run()
    {
        try
        {
            const string folder="Assets/_Project/Generated/Depot02/RibbonCleanup";
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/depot_02.prefab"));
            var module=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="D02_Module_Structure");
            var results=new List<Replacement>();
            foreach(var filter in module.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=filter.sharedMesh;var v=mesh.vertices;var parent=Enumerable.Range(0,v.Length).ToArray();
                int Find(int a){while(parent[a]!=a){parent[a]=parent[parent[a]];a=parent[a];}return a;}
                void Join(int a,int b){parent[Find(a)]=Find(b);}
                var positions=new Dictionary<Vector3Int,int>();
                for(int i=0;i<v.Length;i++)
                {
                    var p=root.transform.InverseTransformPoint(filter.transform.TransformPoint(v[i]));
                    var key=new Vector3Int(Mathf.RoundToInt(p.x*10000),Mathf.RoundToInt(p.y*10000),Mathf.RoundToInt(p.z*10000));
                    if(positions.TryGetValue(key,out int other))Join(i,other);else positions[key]=i;
                }
                for(int sm=0;sm<mesh.subMeshCount;sm++)
                {
                    var t=mesh.GetTriangles(sm);for(int i=0;i<t.Length;i+=3){Join(t[i],t[i+1]);Join(t[i],t[i+2]);}
                }
                var bounds=new Dictionary<int,Bounds>();
                for(int i=0;i<v.Length;i++)
                {
                    int component=Find(i);var p=root.transform.InverseTransformPoint(filter.transform.TransformPoint(v[i]));
                    if(bounds.TryGetValue(component,out var b)){b.Encapsulate(p);bounds[component]=b;}else bounds[component]=new Bounds(p,Vector3.zero);
                }
                var activeRoots=new HashSet<int>(mesh.triangles.Select(Find));
                var ribbons=new HashSet<int>(bounds.Where(pair=>{
                    var b=pair.Value;return activeRoots.Contains(pair.Key)&&b.min.x> -3.25f&&b.max.x<4.25f&&b.min.y>3.5f&&b.max.y<5.75f&&b.min.z>9.4f&&b.max.z<10.1f;
                }).Select(pair=>pair.Key));
                if(filter.transform==module&&ribbons.Count!=2)throw new Exception($"Expected two ribbon islands in highest-detail mesh, found {ribbons.Count}");
                var cleaned=Object.Instantiate(mesh);cleaned.name=mesh.name+"_NoRibbons";int removed=0;
                for(int sm=0;sm<mesh.subMeshCount;sm++)
                {
                    var tris=mesh.GetTriangles(sm);var kept=new List<int>();
                    for(int i=0;i<tris.Length;i+=3)
                        if(ribbons.Contains(Find(tris[i])))removed++;else {kept.Add(tris[i]);kept.Add(tris[i+1]);kept.Add(tris[i+2]);}
                    cleaned.SetTriangles(kept,sm,false);
                }
                Debug.Log($"Ribbon cleanup: {mesh.name}: {removed} triangles removed");
                string path=folder+"/"+cleaned.name+".asset";
                if(File.Exists(path))
                {
                    var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(!existing.triangles.SequenceEqual(cleaned.triangles))throw new Exception("Existing staged mesh differs: "+path);
                    Object.DestroyImmediate(cleaned);cleaned=existing;
                }
                else AssetDatabase.CreateAsset(cleaned,path);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh,out string oldGuid,out long oldId);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(cleaned,out string newGuid,out long newId);
                results.Add(new Replacement{oldGuid=oldGuid,oldId=oldId,newGuid=newGuid,newId=newId,removedTriangles=removed});
            }
            if(results.Count!=3)throw new Exception("Expected all three structure LOD meshes");
            AssetDatabase.SaveAssets();File.WriteAllText("Logs/RibbonCleanup.json",JsonUtility.ToJson(new Report{replacements=results.ToArray()},true));
            Object.DestroyImmediate(root);EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
