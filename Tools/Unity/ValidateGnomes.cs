using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Linq;
using System.Text;
public static class ValidateGnomes {
 public static void Run() {
  var log=new StringBuilder();int errors=0;
  Action<bool,string> check=(ok,msg)=>{log.AppendLine((ok?"PASS ":"FAIL ")+msg);if(!ok)errors++;};
  const string folder="Assets/_Project/Models/Gnomes/";
  foreach(var name in new[]{"NormalGnome","AngryGnome","NormalGnome_Fractured"}) {
   var path=folder+name+".fbx";var go=AssetDatabase.LoadAssetAtPath<GameObject>(path);
   check(go!=null,name+" imports");if(go==null)continue;
   var renderers=go.GetComponentsInChildren<Renderer>(true);
   check(renderers.Length>0,name+" has renderers");
   if(name!="NormalGnome_Fractured") {
    var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
    // Imported skinned renderer bounds include the complete animation envelope.
    // Measure the rest mesh instead when checking the ornament's ground contact.
    if(name=="AngryGnome") {
     var rest=UnityEngine.Object.Instantiate(go);var idle=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c=>c.name.Contains("Idle")&&!c.name.StartsWith("__"));idle.SampleAnimation(rest,0);
     var s=rest.GetComponentInChildren<SkinnedMeshRenderer>();var m=s.sharedMesh;var vs=m.vertices;var weights=m.boneWeights;var bind=m.bindposes;
     log.AppendLine("Skin scale="+s.transform.lossyScale+" mesh bounds="+m.bounds+" bone0="+s.bones[0].position);
     for(int i=0;i<vs.Length;i++)vs[i]=(s.bones[weights[i].boneIndex0].localToWorldMatrix*bind[weights[i].boneIndex0]).MultiplyPoint3x4(vs[i]);
     bounds=new Bounds(vs[0],Vector3.zero);foreach(var v in vs)bounds.Encapsulate(v);UnityEngine.Object.DestroyImmediate(rest);
    }
    check(bounds.size.y>1f&&bounds.size.y<1.2f,name+" metre scale, idle height="+bounds.size.y);check(Mathf.Abs(bounds.min.y)<.03f,name+" idle ground contact, min="+bounds.min.y);
   }
   foreach(var r in renderers)foreach(var m in r.sharedMaterials)check(m!=null&&m.shader.name=="Universal Render Pipeline/Lit",name+" URP material "+(m?m.name:"NULL"));
   var meshes=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
   check(meshes.All(m=>m.uv.Length==m.vertexCount),name+" all meshes have UV0");
   log.AppendLine(name+" meshes="+meshes.Length+" triangles="+meshes.Sum(m=>m.triangles.Length/3));
   if(name=="NormalGnome")check(renderers.Length==1,"Normal is batched into one renderer");
   if(name=="AngryGnome") {
    var importer=(ModelImporter)AssetImporter.GetAtPath(path);var defs=importer.defaultClipAnimations;
    foreach(var d in defs){d.loopTime=d.name.Contains("Idle")||d.name.Contains("AngryCharge_Run");d.lockRootPositionXZ=true;}
    importer.clipAnimations=defs;importer.SaveAndReimport();go=AssetDatabase.LoadAssetAtPath<GameObject>(path);
    var skin=go.GetComponentInChildren<SkinnedMeshRenderer>();check(skin!=null&&skin.bones.Length>=11,"Angry skeleton and skin");
    check(skin.sharedMesh.boneWeights.All(w=>w.weight0>.999f),"Rigid ceramic weights cover every vertex");
    var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
    foreach(var wanted in new[]{"Idle","AngryCharge_Run","MeleeAttack","HitReaction","Death"})check(clips.Any(c=>c.name.Contains(wanted)&&c.length>.2f),"Animation "+wanted);
    foreach(var c in clips){if(c.name.Contains("Idle")||c.name.Contains("AngryCharge_Run")){var settings=AnimationUtility.GetAnimationClipSettings(c);settings.loopTime=true;AnimationUtility.SetAnimationClipSettings(c,settings);}log.AppendLine(c.name+" "+c.length+"s");}
    var instance=UnityEngine.Object.Instantiate(go);var sk=instance.GetComponentInChildren<SkinnedMeshRenderer>();var baked=new Mesh();
    foreach(var c in clips){c.SampleAnimation(instance,c.length*.4f);sk.BakeMesh(baked);check(baked.vertices.All(v=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)),"Finite skin pose "+c.name);}
    UnityEngine.Object.DestroyImmediate(instance);UnityEngine.Object.DestroyImmediate(baked);
   }
   if(name.EndsWith("Fractured"))check(meshes.Length>=25,"Separate fracture shards");
  }
  File.WriteAllText("Logs/GnomeValidation.txt",log.ToString());Debug.Log(log.ToString());EditorApplication.Exit(errors==0?0:1);
 }
}
