using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Explicit batch command only. Creates saved visual assets; no runtime builder.
public static class AuthorCharacter03Thief
{
    const string Models="Assets/_Project/Models/Thieves/Character03Thief/";
    const string Prefabs="Assets/_Project/Prefabs/Enemies/Character03/";
    const string Controllers="Assets/_Project/Animations/Thieves/Character03/";
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Folder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;
        var parent=Path.GetDirectoryName(path).Replace('\\','/');Folder(parent);
        AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
    }
    public static void Run()
    {
        var report=new List<string>();
        try
        {
            Folder(Prefabs.TrimEnd('/'));Folder(Controllers.TrimEnd('/'));
            foreach(string variant in new[]{"","Pistol","AssaultRifle","Shotgun"})
            {
                string name="Character03_Thief"+(variant==""?"":"_"+variant);
                string modelPath=Models+(variant==""?"":"Armed/")+name+".fbx";
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);Require(model,"Missing model: "+modelPath);
                string original="Assets/_Project/Animations/Thieves/Character01/Character01_Thief_"+(variant==""?"Pistol":variant)+".controller";
                var baseController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(original);Require(baseController,"Missing matching controller");
                var replacement=new AnimatorOverrideController(baseController);
                var clips=AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToDictionary(c=>c.name.Split('|').Last());
                var overrides=new List<KeyValuePair<AnimationClip,AnimationClip>>();replacement.GetOverrides(overrides);
                for(int i=0;i<overrides.Count;i++)
                {
                    string action=overrides[i].Key.name.Split('|').Last();Require(clips.TryGetValue(action,out var clip),"Missing clip "+action);
                    overrides[i]=new KeyValuePair<AnimationClip,AnimationClip>(overrides[i].Key,clip);
                }
                replacement.ApplyOverrides(overrides);
                var existing=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(Controllers+name+".overrideController");
                if(existing){EditorUtility.CopySerialized(replacement,existing);Object.DestroyImmediate(replacement);replacement=existing;}
                else AssetDatabase.CreateAsset(replacement,Controllers+name+".overrideController");
                var root=(GameObject)PrefabUtility.InstantiatePrefab(model);root.name=name;
                var animator=root.GetComponentInChildren<Animator>(true);
                if(!animator)animator=root.AddComponent<Animator>();
                animator.avatar=null;animator.runtimeAnimatorController=replacement;animator.applyRootMotion=false;
                var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);Require(skins.Length>0,"Missing skins");
                // Save the source bind pose, with animations available through Inspector.
                var body=skins.OrderByDescending(s=>s.sharedMesh.vertexCount).First();var bind=body.sharedMesh.bindposes;
                var rest=body.bones.Select((b,i)=>new{bone=b,world=body.transform.localToWorldMatrix*bind[i].inverse}).OrderBy(v=>v.bone.GetComponentsInParent<Transform>(true).Length);
                foreach(var item in rest){var local=item.bone.parent.worldToLocalMatrix*item.world;item.bone.SetLocalPositionAndRotation(local.GetColumn(3),local.rotation);item.bone.localScale=local.lossyScale;}
                var bones=root.GetComponentsInChildren<Transform>(true);
                var left=bones.Single(t=>t.name.EndsWith(":LeftHand"));var right=bones.Single(t=>t.name.EndsWith(":RightHand"));
                Require(Mathf.Abs(left.position.y-right.position.y)<.04f&&Mathf.Abs(left.position.x-right.position.x)>1f,"Not in T-pose");
                PrefabUtility.SaveAsPrefabAsset(root,Prefabs+name+".prefab");Object.DestroyImmediate(root);
                root=PrefabUtility.LoadPrefabContents(Prefabs+name+".prefab");
                try
                {
                    Require(root.GetComponentsInChildren<Component>(true).All(c=>c),"Missing component");
                    animator=root.GetComponentInChildren<Animator>(true);skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    Require(skins.All(s=>s.sharedMesh&&s.bones.All(b=>b)&&s.sharedMaterials.All(m=>m&&m.shader&&m.shader.name!="Hidden/InternalErrorShader")),"Missing mesh, bone or material");
                    body=skins.OrderByDescending(s=>s.sharedMesh.vertexCount).First();
                    animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.Rebind();animator.Update(0);
                    var baked=new Mesh();Vector3[] first=null;float motion=0;
                    foreach(string state in new[]{"Idle","Walk","Shoot","Death","Frustration"})foreach(float time in new[]{0f,.25f,.5f,.75f,.99f})
                    {
                        animator.Play("Base Layer."+state,0,time);animator.Update(0);Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer."+state),"Failed state "+state);
                        foreach(var skin in skins){skin.BakeMesh(baked,true);Require(baked.vertexCount>0&&baked.vertices.All(v=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)),"Invalid skinning");}
                        if(state=="Walk"){body.BakeMesh(baked,true);if(first==null)first=baked.vertices;else motion=Mathf.Max(motion,baked.vertices.Select((v,i)=>body.transform.TransformVector(v-first[i]).magnitude).Max());}
                    }
                    Require(motion>.003f,"Walk does not deform character");Object.DestroyImmediate(baked);
                    report.Add("PASS: "+name+"; saved T-pose; matching materials, meshes and bones; five states sampled at five times; walk deformation="+motion.ToString("F4"));
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();File.WriteAllLines("../UnityValidation.txt",report);
            if(File.Exists("../UnityFailure.txt"))File.Delete("../UnityFailure.txt");
            EditorApplication.Exit(0);
        }
        catch(Exception e){File.WriteAllText("../UnityFailure.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
