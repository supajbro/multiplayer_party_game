using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class JetpackAxisProbe {
 public static void Validate(){
  var lines=new System.Collections.Generic.List<string>();
  foreach(var name in new[]{"BakedNegativeZ","BakedPositiveZ","NativeZUp"}){
   var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Jetpack/"+name+".fbx");var obj=Object.Instantiate(asset);
   var rends=obj.GetComponentsInChildren<Renderer>();var b=rends[0].bounds;foreach(var r in rends)b.Encapsulate(r.bounds);
   lines.Add(name+" bounds="+b.min.ToString("F4")+" / "+b.max.ToString("F4"));
   foreach(var t in obj.GetComponentsInChildren<Transform>())lines.Add(t.name+" pos="+t.position.ToString("F4")+" rot="+t.eulerAngles.ToString("F2")+" forward="+t.forward.ToString("F2"));
   Object.DestroyImmediate(obj);
  }
  File.WriteAllLines(System.Environment.GetEnvironmentVariable("JETPACK_PROBE_OUTPUT")+"/Axis_Probe.txt",lines);
 }
}
