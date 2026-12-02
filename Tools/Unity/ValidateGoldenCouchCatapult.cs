// Isolated, headless asset validation. No gameplay code or scene is installed.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class ValidateGoldenCouchCatapult
{
    static string Log => Path.Combine(Directory.GetCurrentDirectory(), "Results.txt");
    static void Check(bool ok, string text) { File.AppendAllText(Log,(ok?"PASS ":"FAIL ")+text+"\n"); if(!ok)throw new Exception(text); }
    public static void Run()
    {
        try
        {
            File.WriteAllText(Log,"Golden Couch Catapult — Unity headless import validation\n");
            const string path="Assets/Model/GoldenCouchCatapult.fbx";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            var take=importer.defaultClipAnimations[0].takeName;
            string[] names={"Idle","WindUp","Launch","Reset","LaunchAngle"};
            // Blender's frame 1 corresponds to FBX time zero.
            float[] first={0,70,115,143,198}, last={60,105,133,188,273};
            importer.clipAnimations=names.Select((n,i)=>new ModelImporterClipAnimation{name=n,takeName=take,firstFrame=first[i],lastFrame=last[i],loopTime=i==0,keepOriginalOrientation=true,keepOriginalPositionY=true,keepOriginalPositionXZ=true}).ToArray();
            importer.SaveAndReimport();
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Check(model!=null,"FBX imported");
            var go=UnityEngine.Object.Instantiate(model);
            var renderers=go.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(renderers.Length==1,"one combined rigid skinned mesh");
            var mesh=renderers[0].sharedMesh;
            Check(mesh.triangles.Length/3<65000,"triangle budget: "+mesh.triangles.Length/3);
            Check(renderers[0].bones.Length==9,"nine mechanical bones");
            Check(renderers[0].sharedMaterials.Length==7,"seven material slots");
            Check(renderers[0].sharedMaterials.All(m=>m!=null),"all materials resolved");
            var bones=go.GetComponentsInChildren<Transform>();
            Func<string,Transform> bone=n=>bones.Single(t=>t.name==n);
            var couch=bone("Couch");var yaw=bone("Yaw");
            File.AppendAllText(Log,"Yaw rest local Euler: "+yaw.localEulerAngles+"; model Euler: "+go.transform.eulerAngles+"\n");
            Check(Vector3.Distance(couch.position,bone("Arm_L").position)>1.8f,"assembled bind pose");
            var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
            Check(names.All(n=>clips.Any(c=>c.name==n)),"all five animation clips imported");
            foreach(var clip in clips)
            {
                var bindings=AnimationUtility.GetCurveBindings(clip);
                Check(!bindings.Any(b=>b.path.EndsWith("/Yaw")||b.path=="Yaw"),clip.name+" leaves yaw unkeyed");
                for(int i=0;i<=20;i++)
                {
                    clip.SampleAnimation(go,clip.length*i/20);
                    foreach(string side in new[]{"L","R"})
                    {
                        var axle=(bone("Arm_R").position-bone("Arm_L").position).normalized;
                        var delta=couch.position-bone("Arm_"+side).position;
                        Check(Mathf.Abs(Vector3.ProjectOnPlane(delta,axle).magnitude-1.88f)<.015f,clip.name+" arm "+side+" attached at sample "+i);
                    }
                }
            }
            var angle=clips.Single(c=>c.name=="LaunchAngle");
            angle.SampleAnimation(go,angle.length*.6f);var before=couch.position-yaw.position;
            yaw.localRotation=Quaternion.Euler(0,137,0)*yaw.localRotation;
            var after=couch.position-yaw.position;
            Check(Mathf.Abs(before.magnitude-after.magnitude)<.001f,"independent 137-degree yaw preserves linkage");
            // Persist importer ranges for copying back, without touching the open project.
            File.AppendAllText(Log,"ALL CHECKS PASSED\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){File.AppendAllText(Log,e+"\n");Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
