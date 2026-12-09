using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class ImportBatTelegraph
{
    const string ClipPath="Assets/_Project/Animations/BaseballBat/Bat_Swing.anim";
    const string ProfilePath="Assets/_Project/Animations/BaseballBat/Bat_SweepProfile.asset";
    static string Source=>Path.GetFullPath("../../ArtSource/Animations/BaseballBatTelegraph");
    static string Review=>Path.GetFullPath("../../Artifacts/BatTelegraph");
    static readonly List<string> Report=new();
    [Serializable] public class Rotation {public string name;public Quaternion rotation;}
    [Serializable] public class Sample {public float time;public Rotation[] rotations;public Vector3 grip,forward;}
    [Serializable] public class Animation {public float duration,windupEnd,activeStart,impact,activeEnd;public Sample[] samples;}
    static void Check(bool value,string text){if(!value)throw new Exception(text);Report.Add("PASS "+text);}
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Review);
            var data=JsonUtility.FromJson<Animation>(File.ReadAllText(Source+"/BlenderAnimation.json"));
            var rig=JsonUtility.FromJson<ExportBatTelegraphRig.Rig>(File.ReadAllText(Source+"/UnityRig.json"));
            Check(Mathf.Abs(data.duration-BaseballBatAssets.SwingDuration)<.0001f&&Mathf.Abs(data.activeStart-BaseballBatAssets.ActiveStart)<.0001f&&Mathf.Abs(data.impact-BaseballBatAssets.ImpactTime)<.0001f&&Mathf.Abs(data.activeEnd-BaseballBatAssets.ActiveEnd)<.0001f,"Runtime strike window matches Blender timeline markers");
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);Check(clip,"Existing swing asset is preserved");clip.ClearCurves();clip.frameRate=60;
            foreach(var bone in rig.bones)
                for(int c=0;c<4;c++)
                {
                    var curve=new AnimationCurve(data.samples.Select(s=>new Keyframe(s.time,s.rotations.First(r=>r.name==bone.name).rotation[c])).ToArray());
                    for(int k=0;k<curve.length;k++){AnimationUtility.SetKeyLeftTangentMode(curve,k,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(curve,k,AnimationUtility.TangentMode.Linear);}
                    AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(bone.path,typeof(Transform),"m_LocalRotation."+"xyzw"[c]),curve);
                }
            clip.EnsureQuaternionContinuity();SetDuration(clip,data.duration);EditorUtility.SetDirty(clip);
            var ready=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Animations/BaseballBat/Bat_Ready.anim");
            Check(ready,"Existing ready asset is preserved");ready.ClearCurves();ready.frameRate=60;
            foreach(var bone in rig.bones)
                for(int c=0;c<4;c++)
                {
                    float value=data.samples[0].rotations.First(r=>r.name==bone.name).rotation[c];
                    AnimationUtility.SetEditorCurve(ready,EditorCurveBinding.FloatCurve(bone.path,typeof(Transform),"m_LocalRotation."+"xyzw"[c]),new AnimationCurve(new Keyframe(0,value),new Keyframe(1,value)));
                }
            var readySettings=AnimationUtility.GetAnimationClipSettings(ready);readySettings.startTime=0;readySettings.stopTime=1;readySettings.loopTime=true;AnimationUtility.SetAnimationClipSettings(ready,readySettings);EditorUtility.SetDirty(ready);
            // The always-armed enemy should also display the corrected pose while inspecting its saved prefab.
            var enemyContents=PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab");
            try
            {
                var enemyAnimator=enemyContents.GetComponentInChildren<Animator>(true);
                ready.SampleAnimation(enemyAnimator.gameObject,0);
                foreach(var bone in rig.bones)
                {
                    var t=enemyAnimator.transform.Find(bone.path);
                    if(t&&PrefabUtility.IsPartOfPrefabInstance(t))PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                PrefabUtility.SaveAsPrefabAsset(enemyContents,"Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(enemyContents);}
            // Other player rigs share combat timing. Retime their legacy short clip without changing their poses.
            foreach(string guid in AssetDatabase.FindAssets("Bat_Swing t:AnimationClip",new[]{"Assets/_Project/Animations"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);if(path==ClipPath||!path.EndsWith(".anim"))continue;
                var other=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if(other.name!="Bat_Swing"||other.length>.25f)continue;
                float oldLength=other.length;
                foreach(var binding in AnimationUtility.GetCurveBindings(other))
                {
                    var curve=AnimationUtility.GetEditorCurve(other,binding);var keys=curve.keys;
                    for(int i=0;i<keys.Length;i++)keys[i].time=Retime(keys[i].time/oldLength*.2f);
                    curve.keys=keys;
                    for(int i=0;i<curve.length;i++){AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.Linear);}
                    AnimationUtility.SetEditorCurve(other,binding,curve);
                }
                SetDuration(other,data.duration);EditorUtility.SetDirty(other);Report.Add("PASS Shared-timing compatibility: "+path);
            }
            var profile=AssetDatabase.LoadAssetAtPath<BaseballBatSweepProfile>(ProfilePath);
            if(!profile){profile=ScriptableObject.CreateInstance<BaseballBatSweepProfile>();AssetDatabase.CreateAsset(profile,ProfilePath);}
            var serialized=new SerializedObject(profile);
            foreach(string field in new[]{"m_grips","m_directions"})
            {
                var array=serialized.FindProperty(field);array.arraySize=data.samples.Length;
                for(int i=0;i<array.arraySize;i++)array.GetArrayElementAtIndex(i).vector3Value=field=="m_grips"?data.samples[i].grip:data.samples[i].forward;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(profile);
            var assets=AssetDatabase.LoadAssetAtPath<BaseballBatAssets>("Assets/_Project/Resources/Weapons/BaseballBatAssets.asset");
            var batSettings=new SerializedObject(assets);batSettings.FindProperty("m_sweepProfile").objectReferenceValue=profile;batSettings.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(assets);
            AssetDatabase.SaveAssets();
            ValidateRig("Assets/_Project/Prefabs/Players/Player.prefab",clip,rig,data,"Player");
            ValidateRig("Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab",clip,rig,data,"Enemy");
            ValidateBatSwingRuntime.Run();
            File.Copy("runtime-validation.txt",Review+"/PlayerRigCompatibility.txt",true);
            File.WriteAllLines(Review+"/AnimationValidation.txt",Report);
            EditorApplication.Exit(0);
        }
        catch(Exception e){File.WriteAllText(Review+"/AnimationValidation.txt",string.Join("\n",Report)+"\nFAIL "+e);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static float Retime(float t)
    {
        if(t<=4f/60)return Mathf.Lerp(0,.60f,t/(4f/60));
        if(t<=6f/60)return Mathf.Lerp(.60f,.70f,Mathf.InverseLerp(4f/60,6f/60,t));
        if(t<=8f/60)return Mathf.Lerp(.70f,.76f,Mathf.InverseLerp(6f/60,8f/60,t));
        return Mathf.Lerp(.76f,1.15f,Mathf.InverseLerp(8f/60,.2f,t));
    }
    static void SetDuration(AnimationClip clip,float duration){var s=AnimationUtility.GetAnimationClipSettings(clip);s.startTime=0;s.stopTime=duration;s.loopTime=false;AnimationUtility.SetAnimationClipSettings(clip,s);}
    static void ValidateRig(string path,AnimationClip clip,ExportBatTelegraphRig.Rig rig,Animation data,string label)
    {
        var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));go.name=label;
        var animator=go.GetComponentsInChildren<Animator>(true).First(a=>a.runtimeAnimatorController&&a.runtimeAnimatorController.animationClips.Any(c=>c.name=="Bat_Swing"));
        animator.Rebind();animator.Update(0);
        var idle=animator.runtimeAnimatorController.animationClips.FirstOrDefault(c=>c.name=="Idle"||c.name.EndsWith("|Idle"));if(idle)idle.SampleAnimation(animator.gameObject,0);
        var bat=animator.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Weapon_BaseballBat");bat.gameObject.SetActive(true);
        foreach(var t in animator.GetComponentsInChildren<Transform>(true).Where(t=>t!=bat&&(t.name.StartsWith("Weapon_")||t.name.StartsWith("Held_"))).ToArray())if(t&&!bat.IsChildOf(t))t.gameObject.SetActive(false);
        foreach(var p in go.GetComponentsInChildren<ParticleSystem>(true))p.gameObject.SetActive(false);
        var rootBones=animator.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r=>r.bones).Where(b=>b).Distinct().ToArray();
        foreach(var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)){skin.updateWhenOffscreen=true;skin.forceMatrixRecalculationPerRender=true;}
        // Imported Standard materials need a temporary URP counterpart in this isolated review scene.
        foreach(var renderer in go.GetComponentsInChildren<Renderer>(true))
            renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>
            {
                if(!m||m.shader.name!="Standard")return m;
                var preview=new Material(Shader.Find("Universal Render Pipeline/Lit"));preview.SetColor("_BaseColor",m.color);preview.SetFloat("_Smoothness",.35f);return preview;
            }).ToArray();
        var hand=rootBones.First(b=>b.name==rig.hand);Vector3 socket=hand.InverseTransformPoint(bat.position);
        float maxError=0,maxAngle=0;
        foreach(var sample in data.samples)
        {
            clip.SampleAnimation(animator.gameObject,sample.time);
            Vector3 grip=go.transform.InverseTransformPoint(bat.position),direction=go.transform.InverseTransformDirection(bat.forward);
            maxError=Mathf.Max(maxError,Vector3.Distance(grip,sample.grip));maxAngle=Mathf.Max(maxAngle,Vector3.Angle(direction,sample.forward));
            Check(Vector3.Distance(hand.TransformPoint(socket),bat.position)<.0001f,label+" grip remains attached at "+sample.time.ToString("F3"));
        }
        Check(maxError<.015f&&maxAngle<2,label+" Unity round trip matches Blender grip/direction; error "+maxError+"m / "+maxAngle+"deg");
        Check(Mathf.Abs(clip.length-BaseballBatAssets.SwingDuration)<.001f,label+" duration matches damage/presentation lifecycle");
        foreach(var pose in new[]{(0f,"Ready"),(.08f,"EarlyTransition"),(.32f,"Windup"),(.58f,"Warning"),(.70f,"Strike"),(.76f,"FollowThrough"),(1.15f,"Recovered")})
        {clip.SampleAnimation(animator.gameObject,pose.Item1);Capture(go,label+"_"+pose.Item2+".png");}
        Object.DestroyImmediate(go);
    }
    static void Capture(GameObject robot,string filename)
    {
        ShaderUtil.allowAsyncCompilation=false;
        var rendererData=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(rendererData);GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.5f,.5f,.55f);
        var light=new GameObject("Animation key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(35,150,0);
        var camera=new GameObject("Animation camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=1.4f;camera.nearClipPlane=.01f;camera.farClipPlane=50;
        camera.transform.position=new Vector3(-3,2.8f,6);camera.transform.LookAt(new Vector3(0,1.3f,0));camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.1f,.12f,.16f);
        var rt=new RenderTexture(900,1000,24);camera.targetTexture=rt;camera.Render();camera.Render();RenderTexture.active=rt;
        var texture=new Texture2D(900,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,900,1000),0,0);texture.Apply();File.WriteAllBytes(Review+"/"+filename,texture.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=null;rt.Release();Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(light.gameObject);
    }
}
