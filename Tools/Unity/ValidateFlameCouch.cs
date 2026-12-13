using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
public static class ValidateFlameCouch
{
 static string Log => Path.Combine(Directory.GetCurrentDirectory(), "Results.txt");
 static void Check(bool ok,string text) { File.AppendAllText(Log,(ok?"PASS ":"FAIL ")+text+"\n");if(!ok)throw new Exception(text); }
 public static void Run()
 {
  try {
   File.WriteAllText(Log,"Flame Couch headless Unity FBX import validation\n");
   int first=0;
   for(int l=0;l<4;l++) {
    var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Model/FlameCouch_LOD"+l+".fbx");
    Check(asset!=null,"LOD"+l+" imported");var go=UnityEngine.Object.Instantiate(asset);
    var ts=go.GetComponentsInChildren<Transform>();var ms=go.GetComponentsInChildren<MeshFilter>();
    int count=ms.Sum(m=>m.sharedMesh.triangles.Length/3);if(l==0)first=count;
    File.AppendAllText(Log,"Mesh count="+ms.Length+"; names="+string.Join(",",ms.Select(m=>m.name))+"\n");
    Check(ms.Length==18,"LOD"+l+" retains independent housings, discs and emissive meshes");
    Check(ms.All(m=>m.sharedMesh.uv.Length==m.sharedMesh.vertexCount),"LOD"+l+" UVs present");
    var rs=go.GetComponentsInChildren<MeshRenderer>();
    Check(rs.SelectMany(r=>r.sharedMaterials).All(m=>m!=null&&m.shader.name=="Universal Render Pipeline/Lit"),"LOD"+l+" all materials resolve to URP/Lit");
    for(int i=1;i<=4;i++) {
     Check(ts.Count(t=>t.name=="Seat_0"+i)==1,"Seat_0"+i+" retained");
     Check(ts.Count(t=>t.name=="Exhaust_0"+i)==1,"Exhaust_0"+i+" retained");
    }
    Check(count>0,"LOD"+l+" triangles="+count+", ratio="+((float)count/first).ToString("F3"));
    if(l>0)Check(Math.Abs((float)count/first-new[]{1f,.65f,.30f,.10f}[l])<.025f,"LOD target ratio");
    var seats=ts.Where(t=>t.name.StartsWith("Seat_0")).OrderBy(t=>t.name).ToArray();
    File.AppendAllText(Log,"Seat position="+seats[0].position+", forward="+seats[0].forward+", up="+seats[0].up+"\n");
    foreach(var t in ts.Where(t=>t.name.StartsWith("Exhaust_0")&&t.name.Length==10))File.AppendAllText(Log,t.name+" forward="+t.forward+", up="+t.up+"\n");
    Check(Math.Abs(seats[0].position.y-1.15f)<.005f,"metre scale and Unity Y-up seat height");
    Check(seats[0].position.z>0,"seats face Unity +Z");
    Check(seats.All(t=>t.forward.z>.99f&&t.up.y>.99f),"seat markers face forward with Y up");
    for(int i=0;i<3;i++)Check(Math.Abs(Vector3.Distance(seats[i].position,seats[i+1].position)-1.3054f)<.005f,"seat spacing preserved");
    foreach(var t in ts.Where(t=>t.name.StartsWith("Exhaust_0")&&t.name.Length==10))Check(t.forward.y>.8f,"exhaust +Z points out of nozzle");
    UnityEngine.Object.DestroyImmediate(go);
   }
   File.AppendAllText(Log,"ALL CHECKS PASSED\n");EditorApplication.Exit(0);
  } catch(Exception e) { File.AppendAllText(Log,e.ToString());EditorApplication.Exit(1); }
 }
}
