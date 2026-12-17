// Explicit batch asset authoring. No import, reload or play-mode callbacks.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Pedestrians;
using Object = UnityEngine.Object;

public static class IntegrateGrappleThief
{
    const string Target = "Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab";
    const string Models = "Assets/_Project/Models/Thieves/GrappleThief/";
    const string Animations = "Assets/_Project/Animations/Thieves/GrappleThief";
    const string Visual = "Assets/_Project/Prefabs/Enemies/GrappleThiefVisual.prefab";
    static string Report { get { var a=Environment.GetCommandLineArgs(); return a[System.Array.IndexOf(a,"-grappleReport")+1]; } }
    static void Require(bool value,string message) { if(!value) throw new Exception(message); }
    static void Reference(Object owner,string name,Object value)
    {
        var so=new SerializedObject(owner); var p=so.FindProperty(name);
        Require(p!=null,"Missing serialized field "+name);p.objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();
    }
    static void Array(Object owner,string name,IEnumerable<Object> items)
    {
        var values=items.ToArray();var so=new SerializedObject(owner);var p=so.FindProperty(name);p.arraySize=values.Length;
        for(int i=0;i<values.Length;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    static Dictionary<string,Transform> Bones(GameObject visual) => visual.GetComponentsInChildren<Transform>(true)
        .Where(t=>new[]{"Root","Torso","Head","UpperArm_L","LowerArm_L","Hand_L","UpperArm_R","LowerArm_R","Hand_R","Backpack","Hover"}.Contains(t.name)).ToDictionary(t=>t.name);
    static Bounds Surface(IEnumerable<SkinnedMeshRenderer> skins)
    {
        bool first=true;Bounds result=default;var mesh=new Mesh();
        foreach(var skin in skins)
        {
            skin.BakeMesh(mesh,true);
            foreach(var v in mesh.vertices)
            {
                var world=skin.transform.TransformPoint(v);if(first){result=new Bounds(world,Vector3.zero);first=false;}else result.Encapsulate(world);
            }
        }
        Object.DestroyImmediate(mesh);Require(!first,"No skin surface");return result;
    }
    public static void Run()
    {
        Directory.CreateDirectory(Report);
        try { Author();Validate();AssetDatabase.SaveAssets();Debug.Log("GRAPPLE_THIEF_INTEGRATION_PASS");EditorApplication.Exit(0); }
        catch(Exception e) { File.WriteAllText(Path.Combine(Report,"Failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1); }
    }
    public static void Check()
    {
        try { Validate();Debug.Log("GRAPPLE_THIEF_VALIDATION_PASS");EditorApplication.Exit(0); }
        catch(Exception e) { File.WriteAllText(Path.Combine(Report,"Failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1); }
    }
    public static void Probe()
    {
        var lines=new List<string>();
        foreach(string path in new[]{"Assets/_Project/Prefabs/Enemies/GrapplerThief_OriginalProbe.prefab",Target,Models+"GrappleThief_LOD0.fbx"})
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));lines.Add(path);
            foreach(var t in go.GetComponentsInChildren<Transform>(true).Where(t=>t.name.Contains("Rig")||new[]{"Root","Torso","Head","Hand_R"}.Contains(t.name)))lines.Add(t.name+" position="+t.position+" scale="+t.lossyScale);
            var a=go.GetComponentInChildren<Animator>(true);
            if(a&&a.runtimeAnimatorController)a.runtimeAnimatorController.animationClips.First(c=>c.name.Contains("Idle")).SampleAnimation(a.gameObject,0);
            foreach(var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Take(3))
            {
                lines.Add(r.name+" renderer="+r.bounds+" local="+r.localBounds+" shared="+r.sharedMesh.bounds+" scale="+r.transform.lossyScale);
                var mesh=new Mesh();r.BakeMesh(mesh,false);lines.Add("bake false "+mesh.bounds+" point="+r.transform.TransformPoint(mesh.vertices[0]));r.BakeMesh(mesh,true);lines.Add("bake true "+mesh.bounds);Object.DestroyImmediate(mesh);
            }
            Object.DestroyImmediate(go);
        }
        File.WriteAllLines(Path.Combine(Report,"Probe.txt"),lines);EditorApplication.Exit(0);
    }
    static void Author()
    {
        Directory.CreateDirectory(Animations);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var root=PrefabUtility.LoadPrefabContents(Target);
        try
        {
            var oldAnimator=root.GetComponentInChildren<Animator>(true);Require(oldAnimator,"Original Animator missing");
            var oldVisual=oldAnimator.gameObject;var oldRagdoll=oldVisual.GetComponent<PedestrianRagdoll>();
            var grapple=root.GetComponent<GrapplerThief>();var gs=new SerializedObject(grapple);
            var oldGun=(Transform)gs.FindProperty("m_gun").objectReferenceValue;
            var oldMuzzle=(Transform)gs.FindProperty("m_muzzle").objectReferenceValue;
            var oldIdentity=(Transform)new SerializedObject(root.GetComponent<ThreatTelegraph>()).FindProperty("m_identificationVisual").objectReferenceValue;
            var oldIdle=oldAnimator.runtimeAnimatorController.animationClips.First(c=>c.name.IndexOf("Idle",StringComparison.OrdinalIgnoreCase)>=0);
            oldIdle.SampleAnimation(oldVisual,0);
            var oldBounds=Surface(oldVisual.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>!r.name.Contains("Weapon")));
            var visual=new GameObject("GrappleThiefVisual");visual.transform.SetParent(root.transform,false);
            var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Models+"GrappleThief_LOD0.fbx"),visual.transform);
            PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            foreach(var a in model.GetComponentsInChildren<Animator>(true))Object.DestroyImmediate(a);
            var animator=visual.AddComponent<Animator>();animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var bones=Bones(visual);Require(bones.Count==11,"Incorrect robot skeleton");
            var levels=new List<LOD>();var level0=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            levels.Add(new LOD(.55f,level0));
            for(int lod=1;lod<3;lod++)
            {
                var other=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Models+$"GrappleThief_LOD{lod}.fbx"),visual.transform);
                PrefabUtility.UnpackPrefabInstance(other,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                var skins=other.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach(var skin in skins)
                {
                    skin.bones=skin.bones.Select(t=>bones[t.name]).ToArray();skin.rootBone=bones[skin.rootBone.name];
                    skin.transform.SetParent(level0[0].transform.parent,true);skin.updateWhenOffscreen=true;
                }
                Object.DestroyImmediate(other);levels.Add(new LOD(lod==1?.22f:.015f,skins));
            }
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
            var newBounds=Surface(level0);Require(newBounds.size.y>1&&newBounds.size.y<3,"Unexpected imported robot units");float fit=oldBounds.size.y/newBounds.size.y;
            Require(fit>.2f&&fit<5f,"Unreasonable character fit "+fit);
            visual.transform.localScale=Vector3.one*fit;
            visual.transform.localPosition=new Vector3(0,oldBounds.min.y-newBounds.min.y*fit,0);
            // Raise the gun arm in a real, length-preserving two-bone carry pose.
            Carry(visual.transform,bones);
            var gun=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Weapons/GrappleGun.prefab"),bones["Hand_R"]);
            gun.name="Weapon_GrappleGun";gun.SetActive(true);
            const float gunScale=1.35f;
            gun.transform.SetPositionAndRotation(bones["Hand_R"].position+visual.transform.up*.075f*fit*gunScale,visual.transform.rotation);
            var hs=bones["Hand_R"].lossyScale;gun.transform.localScale=new Vector3(fit/hs.x,fit/hs.y,fit/hs.z)*gunScale;
            var muzzle=gun.transform.Find("Muzzle");Require(muzzle,"Saved grapple gun muzzle missing");
            // Identification visibility now controls the model's actual backpack, at all LODs.
            var backpack=new GameObject("BackpackRenderers");backpack.transform.SetParent(visual.transform,false);
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.name.StartsWith("Backpack_LOD")))skin.transform.SetParent(backpack.transform,true);
            var group=visual.AddComponent<LODGroup>();group.SetLODs(levels.ToArray());group.RecalculateBounds();
            var ragdoll=Ragdoll(visual,animator,bones,fit);
            MakeClips(visual,animator,bones);
            var replacements=new Dictionary<Object,Object>{{oldAnimator,animator},{oldRagdoll,ragdoll},{oldGun,gun.transform},{oldMuzzle,muzzle}};
            if(oldIdentity)replacements[oldIdentity]=backpack.transform;
            foreach(var component in root.GetComponents<MonoBehaviour>())
            {
                if(!component)continue;var so=new SerializedObject(component);var p=so.GetIterator();bool changed=false;
                while(p.Next(true))if(p.propertyType==SerializedPropertyType.ObjectReference&&p.objectReferenceValue&&replacements.TryGetValue(p.objectReferenceValue,out var next))
                {p.objectReferenceValue=next;changed=true;}
                if(changed)so.ApplyModifiedPropertiesWithoutUndo();
            }
            Object.DestroyImmediate(oldVisual);
            if(oldIdentity&&oldIdentity.IsChildOf(root.transform))Object.DestroyImmediate(oldIdentity.gameObject);
            // Save the complete configurable visual as a reusable prefab, then the existing gameplay prefab.
            PrefabUtility.SaveAsPrefabAssetAndConnect(visual,Visual,InteractionMode.AutomatedAction);
            PrefabUtility.SaveAsPrefabAsset(root,Target);
            File.WriteAllText(Path.Combine(Report,"Fit.txt"),$"Previous body bounds {oldBounds}\nRobot rest bounds {newBounds}\nVisual scale {fit}\nPosition {visual.transform.localPosition}\nGun socket {AnimationUtility.CalculateTransformPath(gun.transform,visual.transform)}\n");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    static void Carry(Transform visual,Dictionary<string,Transform> b)
    {
        var upper=b["UpperArm_R"];var lower=b["LowerArm_R"];var hand=b["Hand_R"];
        Vector3 shoulder=upper.position;float a=Vector3.Distance(upper.position,lower.position),c=Vector3.Distance(lower.position,hand.position);
        float size=visual.lossyScale.x;
        float side=Mathf.Sign(Vector3.Dot(shoulder-visual.position,visual.right));
        Vector3 target=shoulder+visual.forward*.47f*size-visual.up*.10f*size+visual.right*.16f*size*side;
        Vector3 direction=(target-shoulder).normalized;float d=Mathf.Min(Vector3.Distance(target,shoulder),a+c-.005f*size);
        target=shoulder+direction*d;float along=(a*a-c*c+d*d)/(2*d);float down=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        Vector3 bend=Vector3.ProjectOnPlane(-visual.up,direction).normalized;
        Vector3 elbow=shoulder+direction*along+bend*down;
        upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-shoulder)*upper.rotation;
        lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,target-lower.position)*lower.rotation;
    }
    static PedestrianRagdoll Ragdoll(GameObject visual,Animator animator,Dictionary<string,Transform> bones,float fit)
    {
        var rigid=new List<Rigidbody>();var colliders=new List<Collider>();
        foreach(string n in new[]{"Torso","Head","UpperArm_L","LowerArm_L","Hand_L","UpperArm_R","LowerArm_R","Hand_R"})
        {
            var t=bones[n];var body=t.gameObject.AddComponent<Rigidbody>();body.mass=n=="Torso"?8:n=="Head"?4:1;
            body.isKinematic=true;body.useGravity=true;body.linearDamping=.4f;body.angularDamping=1.5f;body.interpolation=RigidbodyInterpolation.Interpolate;
            var sphere=t.gameObject.AddComponent<SphereCollider>();float radius=n=="Torso"?.47f:n=="Head"?.61f:n.StartsWith("Upper")?.18f:.15f;
            Vector3 center=t.position;
            if(n=="Torso")center+=visual.transform.up*.59f*fit;
            else if(n=="Head")center+=visual.transform.up*.41f*fit;
            else if(n.StartsWith("UpperArm"))center=(t.position+bones[n.Replace("UpperArm","LowerArm")].position)/2;
            else if(n.StartsWith("LowerArm"))center=(t.position+bones[n.Replace("LowerArm","Hand")].position)/2;
            sphere.center=t.InverseTransformPoint(center);sphere.radius=radius*fit/Mathf.Abs(t.lossyScale.x);sphere.enabled=false;
            if(n!="Torso")
            {
                var parent=t.parent;while(parent&&!parent.GetComponent<Rigidbody>())parent=parent.parent;
                Require(parent,"No ragdoll parent for "+n);var joint=t.gameObject.AddComponent<CharacterJoint>();joint.connectedBody=parent.GetComponent<Rigidbody>();
                joint.lowTwistLimit=new SoftJointLimit{limit=-35};joint.highTwistLimit=new SoftJointLimit{limit=35};
                joint.swing1Limit=new SoftJointLimit{limit=40};joint.swing2Limit=new SoftJointLimit{limit=30};joint.enableProjection=true;joint.projectionDistance=.1f;
            }
            rigid.Add(body);colliders.Add(sphere);
        }
        var rag=visual.AddComponent<PedestrianRagdoll>();Reference(rag,"m_animator",animator);Array(rag,"m_bones",rigid);Array(rag,"m_colliders",colliders);rag.enabled=false;return rag;
    }
    struct Pose { public Vector3 p; public Quaternion q; public Vector3 s; }
    static void MakeClips(GameObject visual,Animator animator,Dictionary<string,Transform> bones)
    {
        var rest=bones.ToDictionary(x=>x.Key,x=>new Pose{p=x.Value.localPosition,q=x.Value.localRotation,s=x.Value.localScale});
        var clips=new Dictionary<string,AnimationClip>();
        foreach(var spec in new[]{("Idle",1.6f,true),("Walk",.8f,true),("Shoot",.55f,false),("Death",1f,false),("Frustration",1.3f,false)})
        {
            var curves=bones.ToDictionary(x=>x.Key,x=>Enumerable.Range(0,10).Select(_=>new AnimationCurve()).ToArray());
            int frames=Mathf.CeilToInt(spec.Item2*30);
            for(int i=0;i<=frames;i++)
            {
                float u=(float)i/frames,t=u*spec.Item2,w=Mathf.Sin(u*Mathf.PI*2);
                foreach(var pair in bones){var r=rest[pair.Key];pair.Value.SetLocalPositionAndRotation(r.p,r.q);pair.Value.localScale=r.s;}
                float bob=.018f*w,lean=0;
                if(spec.Item1=="Walk")
                {
                    bob=.033f*Mathf.Sin(u*Mathf.PI*4);lean=7;
                    bones["UpperArm_L"].rotation=Quaternion.AngleAxis(13*w,visual.transform.right)*bones["UpperArm_L"].rotation;
                    bones["LowerArm_L"].rotation=Quaternion.AngleAxis(-8*w,visual.transform.right)*bones["LowerArm_L"].rotation;
                    bones["UpperArm_R"].rotation=Quaternion.AngleAxis(2*w,visual.transform.right)*bones["UpperArm_R"].rotation;
                    bones["Backpack"].rotation=Quaternion.AngleAxis(-2*w,visual.transform.forward)*bones["Backpack"].rotation;
                }
                if(spec.Item1=="Shoot")
                {
                    float kick=u<.16f?Mathf.Sin(u/.16f*Mathf.PI*.5f):Mathf.Exp(-(u-.16f)*7f);
                    lean=-4*kick;bob=-.018f*kick;
                    bones["UpperArm_R"].rotation=Quaternion.AngleAxis(-12*kick,visual.transform.right)*bones["UpperArm_R"].rotation;
                    bones["LowerArm_R"].rotation=Quaternion.AngleAxis(6*kick,visual.transform.right)*bones["LowerArm_R"].rotation;
                    bones["Head"].rotation=Quaternion.AngleAxis(3*kick,visual.transform.right)*bones["Head"].rotation;
                }
                if(spec.Item1=="Death") {lean=-32*Mathf.SmoothStep(0,1,u);bob=-.15f*Mathf.SmoothStep(0,1,u);}
                if(spec.Item1=="Frustration")
                {
                    float envelope=Mathf.Sin(Mathf.PI*u);bones["UpperArm_L"].rotation=Quaternion.AngleAxis(-60*envelope,visual.transform.right)*bones["UpperArm_L"].rotation;
                    bones["Head"].rotation=Quaternion.AngleAxis(9*Mathf.Sin(u*Mathf.PI*6)*envelope,visual.transform.up)*bones["Head"].rotation;
                }
                bones["Torso"].position+=visual.transform.up*bob*visual.transform.lossyScale.x;
                bones["Torso"].rotation=Quaternion.AngleAxis(lean,visual.transform.right)*bones["Torso"].rotation;
                foreach(var pair in bones)
                {
                    var tr=pair.Value;var q=tr.localRotation;var p=tr.localPosition;var sc=tr.localScale;
                    float[] v={p.x,p.y,p.z,q.x,q.y,q.z,q.w,sc.x,sc.y,sc.z};
                    for(int k=0;k<10;k++)curves[pair.Key][k].AddKey(t,v[k]);
                }
            }
            var clip=new AnimationClip{name="GrappleThief_"+spec.Item1,frameRate=30};
            string[] props={"m_LocalPosition.x","m_LocalPosition.y","m_LocalPosition.z","m_LocalRotation.x","m_LocalRotation.y","m_LocalRotation.z","m_LocalRotation.w","m_LocalScale.x","m_LocalScale.y","m_LocalScale.z"};
            foreach(var pair in bones)for(int k=0;k<10;k++)
            {
                var curve=curves[pair.Key][k];for(int key=0;key<curve.length;key++){AnimationUtility.SetKeyLeftTangentMode(curve,key,AnimationUtility.TangentMode.ClampedAuto);AnimationUtility.SetKeyRightTangentMode(curve,key,AnimationUtility.TangentMode.ClampedAuto);}
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(AnimationUtility.CalculateTransformPath(pair.Value,visual.transform),typeof(Transform),props[k]),curve);
            }
            clip.EnsureQuaternionContinuity();var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=spec.Item3;settings.loopBlend=spec.Item3;AnimationUtility.SetAnimationClipSettings(clip,settings);
            AssetDatabase.CreateAsset(clip,$"{Animations}/{clip.name}.anim");clips[spec.Item1]=clip;
        }
        foreach(var pair in bones){var r=rest[pair.Key];pair.Value.SetLocalPositionAndRotation(r.p,r.q);pair.Value.localScale=r.s;}
        var controller=AnimatorController.CreateAnimatorControllerAtPath(Animations+"/GrappleThief.controller");
        controller.AddParameter("Speed",AnimatorControllerParameterType.Float);controller.AddParameter("Shoot",AnimatorControllerParameterType.Trigger);controller.AddParameter("Dead",AnimatorControllerParameterType.Bool);
        controller.AddParameter("FrustrationSpeed",AnimatorControllerParameterType.Float);var parameters=controller.parameters;parameters[3].defaultFloat=1;controller.parameters=parameters;
        var sm=controller.layers[0].stateMachine;var states=new Dictionary<string,AnimatorState>();
        foreach(var pair in clips){var st=sm.AddState(pair.Key);st.motion=pair.Value;st.writeDefaultValues=true;states[pair.Key]=st;}
        sm.defaultState=states["Idle"];states["Frustration"].speedParameter="FrustrationSpeed";states["Frustration"].speedParameterActive=true;
        var walk=states["Idle"].AddTransition(states["Walk"]);walk.duration=.12f;walk.hasExitTime=false;walk.AddCondition(AnimatorConditionMode.Greater,.08f,"Speed");
        var idle=states["Walk"].AddTransition(states["Idle"]);idle.duration=.12f;idle.hasExitTime=false;idle.AddCondition(AnimatorConditionMode.Less,.081f,"Speed");
        var shoot=sm.AddAnyStateTransition(states["Shoot"]);shoot.duration=.035f;shoot.hasExitTime=false;shoot.canTransitionToSelf=true;shoot.AddCondition(AnimatorConditionMode.If,0,"Shoot");shoot.AddCondition(AnimatorConditionMode.IfNot,0,"Dead");
        var death=sm.AddAnyStateTransition(states["Death"]);death.duration=.05f;death.hasExitTime=false;death.canTransitionToSelf=false;death.AddCondition(AnimatorConditionMode.If,0,"Dead");
        foreach(string n in new[]{"Shoot","Frustration"}){var exit=states[n].AddTransition(states["Idle"]);exit.hasExitTime=true;exit.exitTime=1;exit.duration=.1f;}
        animator.avatar=null;animator.runtimeAnimatorController=controller;
    }
    static void Validate()
    {
        AssetDatabase.SaveAssets();var root=PrefabUtility.LoadPrefabContents(Target);var lines=new List<string>();
        try
        {
            Require(root.GetComponentsInChildren<Component>(true).All(c=>c),"Missing scripts");
            var animators=root.GetComponentsInChildren<Animator>(true);Require(animators.Length==1,"Animator count");var animator=animators[0];
            Require(root.GetComponent<ThiefAnimationDriver>().Animator==animator,"Animation driver not bound");Require(!animator.applyRootMotion,"Root motion must remain disabled");
            var skins=animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);Require(skins.Length==33,"Expected 33 skin renderers across three LODs");
            var bones=Bones(animator.gameObject);var lods=animator.GetComponent<LODGroup>().GetLODs();Require(lods.Length==3,"LOD count");
            for(int l=0;l<3;l++)
            {
                Require(lods[l].renderers.Length==11,"Wrong LOD renderer count");
                int triangles=0;
                foreach(var renderer in lods[l].renderers.Cast<SkinnedMeshRenderer>())
                {
                    Require(AssetDatabase.GetAssetPath(renderer.sharedMesh).StartsWith(Models),"Old character mesh retained");
                    Require(renderer.bones.All(b=>b&&bones.Values.Contains(b)),"LOD skin not on shared skeleton");
                    Require(renderer.sharedMaterials.All(m=>m&&m.shader&&m.shader.name!="Hidden/InternalErrorShader"),"Missing skin material");triangles+=renderer.sharedMesh.triangles.Length/3;
                }
                lines.Add($"LOD{l}: {triangles} triangles, 11 renderers, shared skeleton and materials valid.");
            }
            var gso=new SerializedObject(root.GetComponent<GrapplerThief>());var gun=(Transform)gso.FindProperty("m_gun").objectReferenceValue;var muzzle=(Transform)gso.FindProperty("m_muzzle").objectReferenceValue;
            Require(gun&&gun.parent==bones["Hand_R"]&&muzzle&&muzzle.IsChildOf(gun),"Gun/muzzle not on animated hand");
            // m_gun may be the saved palm pivot; the muzzle belongs to the reused weapon instance.
            Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(muzzle.gameObject)=="Assets/_Project/Prefabs/Weapons/GrappleGun.prefab","Gun was not reused");
            Require(gso.FindProperty("m_rope").objectReferenceValue,"Rope reference lost");
            var rag=(PedestrianRagdoll)new SerializedObject(root.GetComponent<ThiefHealth>()).FindProperty("m_ragdoll").objectReferenceValue;
            Require(rag&&rag.GetComponent<Animator>()==animator,"Ragdoll not bound");Require(rag.GetComponentsInChildren<Rigidbody>(true).Length==8,"Ragdoll body count");
            Require(rag.GetComponentsInChildren<CharacterJoint>(true).All(j=>j.connectedBody),"Ragdoll disconnected");
            var control=(AnimatorController)animator.runtimeAnimatorController;var clips=control.animationClips.Distinct().ToArray();
            animator.Rebind();animator.Update(0);
            foreach(var clip in clips)foreach(var binding in AnimationUtility.GetCurveBindings(clip))Require(animator.transform.Find(binding.path),"Unresolved animation path "+binding.path);
            var samples=new Dictionary<string,Vector3[]>();
            foreach(string state in new[]{"Idle","Walk","Shoot","Death","Frustration"})
            {
                Require(animator.HasState(0,Animator.StringToHash("Base Layer."+state)),"Missing state "+state);
                var clip=clips.Single(c=>c.name=="GrappleThief_"+state);var positions=new List<Vector3>();
                foreach(float normalized in new[]{0f,.125f,.25f,.5f,.75f,.99f})
                {
                    clip.SampleAnimation(animator.gameObject,clip.length*normalized);positions.Add(bones["Hand_R"].position);positions.Add(bones["Torso"].position);
                    var mesh=new Mesh();foreach(var skin in skins){skin.BakeMesh(mesh);Require(mesh.vertices.All(v=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)),"Invalid animated skin "+state);}Object.DestroyImmediate(mesh);
                }
                samples[state]=positions.ToArray();var track=positions.Where((v,index)=>index%2==(state=="Shoot"?0:1)).ToArray();
                Require(track.Any(p=>Vector3.Distance(p,track[0])>.001f),"Static clip "+state);
                if(state=="Idle"||state=="Walk")
                {
                    Require(AnimationUtility.GetAnimationClipSettings(clip).loopTime,"Locomotion clip must loop");
                    clip.SampleAnimation(animator.gameObject,0);var start=bones.ToDictionary(x=>x.Key,x=>new Pose{p=x.Value.localPosition,q=x.Value.localRotation});
                    clip.SampleAnimation(animator.gameObject,clip.length);
                    Require(bones.All(x=>Vector3.Distance(start[x.Key].p,x.Value.localPosition)<.0001f&&Quaternion.Angle(start[x.Key].q,x.Value.localRotation)<.02f),"Locomotion loop seam");
                }
                lines.Add(state+": resolved curves; measurable motion; six pose samples and all 33 animated skins valid.");
            }
            // Exercise the controller contract and existing shoot event on an isolated instance.
            var instance=Object.Instantiate(root);var a=instance.GetComponentInChildren<Animator>(true);a.Rebind();a.Update(0);
            a.SetFloat("Speed",2);for(int i=0;i<20;i++)a.Update(.02f);Require(a.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Walk"),"Speed did not select Walk");
            instance.GetComponent<ThiefAnimationDriver>().TriggerShoot();for(int i=0;i<5;i++)a.Update(.02f);Require(a.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Shoot"),"Existing TriggerShoot did not select Shoot");
            for(int i=0;i<50;i++)a.Update(.02f);Require(a.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Walk"),"Shoot did not return to locomotion");
            a.SetFloat("Speed",0);for(int i=0;i<20;i++)a.Update(.02f);Require(a.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Idle"),"Stopping did not select Idle");
            instance.GetComponent<ThiefAnimationDriver>().TriggerDeath();for(int i=0;i<10;i++)a.Update(.02f);Require(a.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Death"),"Death event not bound");Object.DestroyImmediate(instance);
            lines.Add("Controller transitions PASS: Speed -> Walk, existing TriggerShoot -> Shoot -> Walk, stopping -> Idle, TriggerDeath -> Death.");
            instance=Object.Instantiate(root);var r=instance.GetComponentInChildren<PedestrianRagdoll>(true);
            typeof(PedestrianRagdoll).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(r,null);
            r.Fall(Vector3.forward,false);Require(r.IsFallen&&!r.GetComponent<Animator>().enabled&&r.GetComponentsInChildren<Rigidbody>(true).All(body=>!body.isKinematic),"Ragdoll fall failed");
            r.Recover();Require(!r.IsFallen&&r.GetComponent<Animator>().enabled&&r.GetComponentsInChildren<Rigidbody>(true).All(body=>body.isKinematic),"Ragdoll recovery failed");Object.DestroyImmediate(instance);
            lines.Add("Ragdoll fall and recovery PASS: eight connected bodies switch between physics and animation.");
            Render(root,animator,clips);
            File.WriteAllLines(Path.Combine(Report,"Validation.txt"),lines);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    static void Render(GameObject prefab,Animator prefabAnimator,AnimationClip[] clips)
    {
        var root=Object.Instantiate(prefab);var animator=root.GetComponentInChildren<Animator>(true);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        foreach(var t in root.GetComponentsInChildren<Transform>(true))
            if(new[]{"Preparation Signal","Recovery Signal","Attack Bearing"}.Contains(t.name))t.gameObject.SetActive(false);
        ShaderUtil.allowAsyncCompilation=false;
        var rendererData=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(rendererData);pipeline.supportsHDR=true;
        GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.20f,.22f,.26f);
        var light=new GameObject("ReviewLight").AddComponent<Light>();light.type=LightType.Directional;light.intensity=.85f;light.transform.rotation=Quaternion.Euler(35,150,0);
        var cam=new GameObject("ReviewCamera").AddComponent<Camera>();cam.backgroundColor=new Color(.035f,.046f,.075f);cam.clearFlags=CameraClearFlags.SolidColor;cam.orthographic=true;
        foreach(var group in root.GetComponentsInChildren<LODGroup>(true))group.ForceLOD(0);
        var bounds=Surface(animator.GetComponent<LODGroup>().GetLODs()[0].renderers.Cast<SkinnedMeshRenderer>());cam.orthographicSize=bounds.size.y*.67f;cam.nearClipPlane=.01f;cam.farClipPlane=100;
        var rt=new RenderTexture(1100,1100,24,RenderTextureFormat.ARGB32);cam.targetTexture=rt;
        foreach(var spec in new[]{("Idle",.3f),("Walk",.20f),("Shoot",.08f)})
        {
            clips.Single(c=>c.name=="GrappleThief_"+spec.Item1).SampleAnimation(animator.gameObject,spec.Item2);
            cam.transform.position=bounds.center+new Vector3(-4,2,7).normalized*bounds.size.y*3;cam.transform.LookAt(bounds.center);
            cam.Render();cam.Render();RenderTexture.active=rt;var texture=new Texture2D(1100,1100,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1100,1100),0,0);texture.Apply();
            File.WriteAllBytes(Path.Combine(Report,spec.Item1+".png"),texture.EncodeToPNG());Object.DestroyImmediate(texture);
        }
        RenderTexture.active=null;cam.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(cam.gameObject);Object.DestroyImmediate(light.gameObject);Object.DestroyImmediate(root);
    }
}

