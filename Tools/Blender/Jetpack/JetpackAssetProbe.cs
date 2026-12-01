// Copied into a disposable Unity project for a headless model import check.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class JetpackAssetProbe
{
    public static void Validate()
    {
        var path="Assets/Jetpack/CouchGuys_Jetpack.fbx";
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(!asset)throw new Exception("FBX did not import");
        var obj=UnityEngine.Object.Instantiate(asset);
        var filters=obj.GetComponentsInChildren<MeshFilter>();
        if(filters.Length!=3)throw new Exception("Expected 3 meshes; got "+filters.Length);
        var bounds=new Bounds();bool first=true;int triangles=0;
        foreach(var filter in filters)
        {
            var renderer=filter.GetComponent<Renderer>();
            if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);
            triangles+=filter.sharedMesh.triangles.Length/3;
            if(filter.sharedMesh.uv.Length==0)throw new Exception("Missing UVs");
            if(renderer.sharedMaterials.Any(m=>m==null))throw new Exception("Missing remapped material");
        }
        if(Vector3.Distance(bounds.size,new Vector3(.86f,.7235f,.373f))>.0001f)
            throw new Exception("Wrong Unity metre bounds: "+bounds.size.ToString("F6"));
        var all=obj.GetComponentsInChildren<Transform>();
        foreach(var name in new[]{"Jetpack_Mount","Thruster_L","Thruster_R","Attachment_Origin","Exhaust_Origin_L","Exhaust_Origin_R"})
            if(!all.Any(t=>t.name==name))throw new Exception("Missing origin "+name);
        var indicator=all.FirstOrDefault(t=>t.name=="Jetpack_Body");
        var lines=new System.Collections.Generic.List<string>();
        lines.Add("Unity 6000.3.11f1 batch import; 3 meshes; "+triangles+" triangles.");
        lines.Add("Metre bounds (Unity X,Y,Z): "+bounds.size.ToString("F6"));
        lines.Add("Bounds min: "+bounds.min.ToString("F6")+" max: "+bounds.max.ToString("F6"));
        foreach(var t in all)lines.Add(t.name+" position="+t.position.ToString("F6")+" rotation="+t.eulerAngles.ToString("F3")+" up="+t.up.ToString("F3")+" forward="+t.forward.ToString("F3"));
        foreach(var f in filters)lines.Add("Materials "+f.name+": "+string.Join(", ",f.GetComponent<Renderer>().sharedMaterials.Select(m=>m.name)));
        File.WriteAllLines(Path.Combine(Environment.GetEnvironmentVariable("JETPACK_PROBE_OUTPUT"),"Unity_Validation.txt"),lines);
        if(bounds.max.z>.006f||bounds.min.z>-.36f)throw new Exception("Wrong mounting orientation: "+bounds.min.ToString("F6")+" to "+bounds.max.ToString("F6"));
        foreach(var t in all.Where(t=>t.name.StartsWith("Exhaust_Origin")))
            if(Vector3.Dot(t.forward,Vector3.down)<.999f || Mathf.Abs(t.position.y+.369f)>.0001f || Mathf.Abs(t.position.z+.17f)>.0001f)throw new Exception("Incorrect exhaust marker "+t.name);
        if(all.First(t=>t.name=="Thruster_L").position.x>0)throw new Exception("Thruster side naming mismatch");
        File.AppendAllText(Path.Combine(Environment.GetEnvironmentVariable("JETPACK_PROBE_OUTPUT"),"Unity_Validation.txt"),"PASS: metre scale, mounting pivot, Unity orientation, downward exhaust origins, UVs and material remaps.\n");
        UnityEngine.Object.DestroyImmediate(obj);
        Debug.Log("JETPACK_IMPORT_VALIDATION_PASSED");
    }
}
