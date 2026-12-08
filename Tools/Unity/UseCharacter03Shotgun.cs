// Explicit one-prefab edit and validation. No automatic callbacks.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
public static class UseCharacter03Shotgun
{
    const string Prefab="Assets/_Project/Prefabs/Enemies/Thief_Shotgun.prefab";
    const string Old="Assets/_Project/Models/Thieves/Character01Thief/Armed/Character01_Thief_Shotgun.fbx";
    const string New="Assets/_Project/Models/Thieves/Character03Thief/Armed/Character03_Thief_Shotgun.fbx";
    const string Controller="Assets/_Project/Animations/Thieves/Character03/Character03_Thief_Shotgun.overrideController";
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
    public static void Run()
    {
        var args=Environment.GetCommandLineArgs();string output=args[Array.IndexOf(args,"-character03Report")+1];
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var oldModel=AssetDatabase.LoadAssetAtPath<GameObject>(Old);var newModel=AssetDatabase.LoadAssetAtPath<GameObject>(New);
            Require(oldModel&&newModel,"Missing shotgun source model");
            string Canonical(Transform t,Transform root)=>AnimationUtility.CalculateTransformPath(t,root).Replace("Character03","Character01");
            var targets=newModel.GetComponentsInChildren<Transform>(true).ToDictionary(t=>Canonical(t,newModel.transform));
            var map=new Dictionary<long,long>{{100100000,100100000}};
            void Pair(Object a,Object b){if(a&&b){AssetDatabase.TryGetGUIDAndLocalFileIdentifier(a,out string ag,out long ai);AssetDatabase.TryGetGUIDAndLocalFileIdentifier(b,out string bg,out long bi);map[ai]=bi;}}
            foreach(var old in oldModel.GetComponentsInChildren<Transform>(true))
            {
                Require(targets.TryGetValue(Canonical(old,oldModel.transform),out var target),"Missing corresponding source node: "+old.name);
                Pair(old.gameObject,target.gameObject);
                foreach(var c in old.GetComponents<Component>())
                {
                    var peers=target.GetComponents(c.GetType());if(peers.Length==0)continue;Pair(c,peers[0]);
                }
                var os=old.GetComponent<SkinnedMeshRenderer>();var ns=target.GetComponent<SkinnedMeshRenderer>();if(os&&ns)Pair(os.sharedMesh,ns.sharedMesh);
            }
            string oldGuid=AssetDatabase.AssetPathToGUID(Old),newGuid=AssetDatabase.AssetPathToGUID(New);
            string text=File.ReadAllText(Prefab);
            text=Regex.Replace(text,@"\{fileID:\s*(-?\d+), guid: "+oldGuid+@", type:\s*\d+\}",m=>{
                long id=long.Parse(m.Groups[1].Value);Require(map.ContainsKey(id),"Unmapped model reference: "+id);
                return "{fileID: "+map[id]+", guid: "+newGuid+", type: 3}";
            });
            File.WriteAllText(Prefab,text);AssetDatabase.ImportAsset(Prefab,ImportAssetOptions.ForceSynchronousImport);
            if(!AssetDatabase.IsValidFolder("Assets/_Project/Animations/Thieves/Character03"))AssetDatabase.CreateFolder("Assets/_Project/Animations/Thieves","Character03");
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var animator=root.GetComponentInChildren<Animator>(true);Require(animator&&animator.runtimeAnimatorController,"Missing current controller");
                var replacement=new AnimatorOverrideController(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Animations/Thieves/Character01/Character01_Thief_Shotgun.controller"));
                var clips=AssetDatabase.LoadAllAssetsAtPath(New).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToDictionary(c=>c.name.Split('|').Last());
                var overrides=new List<KeyValuePair<AnimationClip,AnimationClip>>();replacement.GetOverrides(overrides);
                for(int i=0;i<overrides.Count;i++){Require(clips.TryGetValue(overrides[i].Key.name.Split('|').Last(),out var clip),"Missing Character03 clip "+overrides[i].Key.name);overrides[i]=new KeyValuePair<AnimationClip,AnimationClip>(overrides[i].Key,clip);}
                replacement.ApplyOverrides(overrides);
                var existing=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(Controller);
                Require(existing,"Missing Character03 shotgun override controller");
                // Keep the already-saved controller and its GUID, replacing no assets.
                Object.DestroyImmediate(replacement);animator.runtimeAnimatorController=existing;animator.avatar=null;
                // Save the replacement skeleton in its mesh bind pose, before any
                // Animator sampling; inherited weapon-pose overrides must not win.
                var bodySkin=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(s=>s.sharedMesh.vertexCount).First();
                var bind=bodySkin.sharedMesh.bindposes;
                var rest=bodySkin.bones.Select((bone,i)=>new{bone,world=bodySkin.transform.localToWorldMatrix*bind[i].inverse}).OrderBy(v=>v.bone.GetComponentsInParent<Transform>(true).Length).ToArray();
                foreach(var item in rest){var local=item.bone.parent.worldToLocalMatrix*item.world;item.bone.SetLocalPositionAndRotation(local.GetColumn(3),local.rotation);item.bone.localScale=local.lossyScale;}
                var weapon=root.GetComponents<MonoBehaviour>().Single(c=>c.GetType().Name=="EnemyWeapon");
                var muzzle=(Transform)new SerializedObject(weapon).FindProperty("m_muzzle").objectReferenceValue;
                var socket=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="weapon_socket");
                muzzle.rotation=Quaternion.LookRotation(socket.up,root.transform.up);
                RequireTPose(root);PrefabUtility.SaveAsPrefabAsset(root,Prefab);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            var saved=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                Require(saved.GetComponentsInChildren<Component>(true).All(c=>c),"Missing component");RequireTPose(saved);
                var animator=saved.GetComponentInChildren<Animator>(true);var skins=saved.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Require(skins.All(s=>s.sharedMesh&&AssetDatabase.GetAssetPath(s.sharedMesh)==New&&s.bones.All(b=>b)&&s.sharedMaterials.All(m=>m&&m.shader)),"Incorrect mesh/material/bone reference");
                foreach(var component in saved.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    var so=new SerializedObject(component);
                    foreach(string field in new[]{"m_animator","m_ragdoll","m_muzzle"}){var p=so.FindProperty(field);if(p!=null&&p.propertyType==SerializedPropertyType.ObjectReference)Require(p.objectReferenceValue,"Missing "+field);}
                }
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.Rebind();animator.Update(0);
                var body=skins.OrderByDescending(s=>s.sharedMesh.vertexCount).First();var baked=new Mesh();Vector3[] firstWalk=null;float motion=0;
                foreach(string state in new[]{"Idle","Walk","Shoot","Death","Frustration"})foreach(float time in new[]{0f,.25f,.5f,.75f})
                {
                    animator.Play("Base Layer."+state,0,time);animator.Update(0);Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer."+state),"State did not play: "+state);
                    foreach(var skin in skins){skin.BakeMesh(baked,true);Require(baked.vertices.All(v=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)),"Invalid skinning");}
                    if(state=="Walk"){body.BakeMesh(baked,true);if(firstWalk==null)firstWalk=baked.vertices;else motion=Mathf.Max(motion,baked.vertices.Select((v,i)=>body.transform.TransformVector(v-firstWalk[i]).magnitude).Max());}
                }
                var walkClip=AssetDatabase.LoadAllAssetsAtPath(New).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__")&&c.name.EndsWith("Thief_Walk"));
                Require(motion>.003f,"Character03 clips did not deform the replacement mesh; motion="+motion+"; clip paths="+string.Join(",",AnimationUtility.GetCurveBindings(walkClip).Select(b=>b.path).Distinct().Take(6))+"; actual bones="+string.Join(",",body.bones.Take(6).Select(b=>AnimationUtility.CalculateTransformPath(b,animator.transform))));Object.DestroyImmediate(baked);
                ValidateGrips(saved,animator,output);
                animator.Play("Base Layer.Idle",0,.25f);animator.Update(0);
                Capture(saved,output,"Thief_Shotgun_Character03.png",false);
                Capture(saved,output,"Thief_Shotgun_Character03_Hands.png",true);
                File.WriteAllLines(Path.Combine(output,"UnityShotgunValidation.txt"),new[]{"PASS: saved Character03 shotgun model/prefab defaults to T-pose.","PASS: Character03 meshes, materials, bone references and existing gameplay/weapon links resolve.","PASS: matching Character03 clips run all five existing controller states; walk deformation="+motion.ToString("F4")+"; no nonfinite skinning."});
                var previousFailure=Path.Combine(output,"UnityShotgunFailure.txt");if(File.Exists(previousFailure))File.Delete(previousFailure);
            }
            finally{PrefabUtility.UnloadPrefabContents(saved);}
            EditorApplication.Exit(0);
        }
        catch(Exception e){File.WriteAllText(Path.Combine(output,"UnityShotgunFailure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void RequireTPose(GameObject root)
    {
        Transform Bone(string suffix)=>root.GetComponentsInChildren<Transform>(true).Single(t=>t.name.EndsWith(suffix,StringComparison.Ordinal));
        var left=Bone("LeftHand");var right=Bone("RightHand");
        Require(Mathf.Abs(left.position.y-Bone("LeftArm").position.y)<.09f&&Mathf.Abs(right.position.y-Bone("RightArm").position.y)<.09f&&Mathf.Abs(left.position.x-right.position.x)>.8f,"Default pose is not a T-pose: hands="+left.position+" / "+right.position+"; upper arms="+Bone("LeftArm").position+" / "+Bone("RightArm").position);
    }
    static void Capture(GameObject root,string output,string file,bool close)
    {
        // Render a normal instance of the saved prefab in the batch scene.
        root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
        var posedAnimator=root.GetComponentInChildren<Animator>(true);
        posedAnimator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        posedAnimator.Rebind();posedAnimator.Play("Base Layer.Idle",0,.25f);posedAnimator.Update(0);
        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline=null;
        QualitySettings.renderPipeline=null;
        var renderers=root.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&!(r is LineRenderer)&&!(r is ParticleSystemRenderer)).ToArray();
        foreach(var renderer in renderers)
        {
            renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>
            {
                var copy=new Material(Shader.Find("Standard"));
                copy.mainTexture=m.HasProperty("_BaseMap")?m.GetTexture("_BaseMap"):m.HasProperty("_MainTex")?m.GetTexture("_MainTex"):null;
                copy.color=m.HasProperty("_BaseColor")?m.GetColor("_BaseColor"):m.HasProperty("_Color")?m.GetColor("_Color"):Color.white;
                copy.SetFloat("_Glossiness",.12f);return copy;
            }).ToArray();
        }
        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline=null;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.48f,.48f,.48f);
        var key=new GameObject("Capture key").AddComponent<Light>();key.type=LightType.Directional;key.intensity=.85f;key.transform.rotation=Quaternion.Euler(35,-145,0);
        var fill=new GameObject("Capture fill").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.4f;fill.transform.rotation=Quaternion.Euler(20,35,0);
        var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
        var camera=new GameObject("Screenshot camera").AddComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.15f,.17f,.20f);
        var left=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="mixamorig:LeftHand");
        var right=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="mixamorig:RightHand");
        var target=close?(left.position+right.position)*.5f:bounds.center;
        camera.orthographicSize=close?.48f:bounds.extents.y*1.2f;
        var forward=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="weapon_socket").up;
        forward=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
        camera.transform.position=target+forward*5+Vector3.Cross(Vector3.up,forward)*3+Vector3.up*1.3f;camera.transform.LookAt(target);camera.nearClipPlane=.01f;camera.farClipPlane=100;
        Debug.Log("SCREENSHOT "+file+" target="+target+" bounds="+bounds+" forward="+forward);
        ShaderUtil.allowAsyncCompilation=false;var rt=new RenderTexture(1500,1500,24);camera.targetTexture=rt;
        for(int i=0;i<5;i++)camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(1500,1500,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1500,1500),0,0);image.Apply();File.WriteAllBytes(Path.Combine(output,file),image.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(key.gameObject);Object.DestroyImmediate(fill.gameObject);
        Object.DestroyImmediate(root);
    }
    [Serializable] class GripData {public GripSample[] grip_samples;}
    [Serializable] class GripSample {public string state;public int frame;public float[] left,right;public float leftAngle,rightAngle;}
    static void ValidateGrips(GameObject root,Animator animator,string output)
    {
        var data=JsonUtility.FromJson<GripData>(File.ReadAllText("GripReference.json"));
        var bones=root.GetComponentsInChildren<Transform>(true);
        var left=bones.Single(t=>t.name=="mixamorig:LeftHand");var right=bones.Single(t=>t.name=="mixamorig:RightHand");var socket=bones.Single(t=>t.name=="weapon_socket");
        var weapon=root.GetComponents<MonoBehaviour>().Single(c=>c.GetType().Name=="EnemyWeapon");
        var muzzle=(Transform)new SerializedObject(weapon).FindProperty("m_muzzle").objectReferenceValue;
        float error=0,angleError=0,minMuzzleDot=1;
        Vector3 V(float[] a)=>new Vector3(a[0],a[1],a[2]);
        foreach(var group in data.grip_samples.GroupBy(s=>s.state))
        {
            int end=group.Max(s=>s.frame);
            foreach(var sample in group)
            {
                animator.Play("Base Layer."+sample.state,0,(sample.frame-1f)/(end-1f));animator.Update(0);
                // FBX imports may carry a unit conversion scale on the armature.
                // Compare metres in the visual root, independent of bone scale.
                var a=Quaternion.Inverse(socket.rotation)*(left.position-socket.position)/animator.transform.lossyScale.x;
                var b=Quaternion.Inverse(socket.rotation)*(right.position-socket.position)/animator.transform.lossyScale.x;
                error=Mathf.Max(error,Mathf.Abs(a.magnitude-V(sample.left).magnitude),Mathf.Abs(b.magnitude-V(sample.right).magnitude),Mathf.Abs((a-b).magnitude-(V(sample.left)-V(sample.right)).magnitude));
                angleError=Mathf.Max(angleError,Mathf.Abs(Mathf.Abs((Quaternion.Inverse(socket.rotation)*left.rotation).w)-sample.leftAngle),Mathf.Abs(Mathf.Abs((Quaternion.Inverse(socket.rotation)*right.rotation).w)-sample.rightAngle));
                minMuzzleDot=Mathf.Min(minMuzzleDot,Vector3.Dot(muzzle.forward,socket.up));
            }
        }
        File.WriteAllText(Path.Combine(output,"GripValidation.txt"),"Imported animation grip samples="+data.grip_samples.Length+"; maximum wrist/weapon distance error="+error+"; relative rotation quaternion error="+angleError+"; minimum muzzle/barrel direction dot="+minMuzzleDot);
        Require(error<.003f,"Imported hands drift from authored shotgun grips: "+error);
        Require(angleError<.003f,"Imported wrist rotations differ from authored shotgun poses: "+angleError);
        Require(minMuzzleDot>.995f,"Muzzle does not follow shotgun barrel");
    }
}

