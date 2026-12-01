using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using CouchGuys.Gameplay.Balloon;
using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using FishNet.Component.Transforming;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AuthorBalloonBuddy
{
    const string Prefabs = "Assets/_Project/Prefabs/Events/Balloon/";
    const string Settings = "Assets/_Project/Settings/Gameplay/BalloonBuddySettings.asset";
    const string Animations = "Assets/_Project/Animations/Balloon/";
    const string Model = "Assets/_Project/Models/Balloon/BalloonBuddy.fbx";
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target); var p = so.FindProperty(field);
        Check(p != null, "Missing field " + field); p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    static void NetworkSerialization(GameObject go)
    {
        var nob = go.GetComponent<NetworkObject>();
        nob.NetworkBehaviours = new List<NetworkBehaviour>();
        foreach (var behaviour in go.GetComponents<NetworkBehaviour>())
        {
            byte index = (byte)nob.NetworkBehaviours.Count; nob.NetworkBehaviours.Add(behaviour);
            typeof(NetworkBehaviour).GetMethod("SerializeComponents", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(behaviour, new object[] { nob, index });
        }
        typeof(NetworkObject).GetMethod("ReserializeEditorSetValues", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(nob, new object[] { true, false });
    }
    public static void Run()
    {
        try
        {
            Check(Application.dataPath.Replace('\\','/').EndsWith("/balloon-buddy-gameplay/Unity/Assets"), "Use isolated authoring project");
            Directory.CreateDirectory(Prefabs); Directory.CreateDirectory(Animations);
            Directory.CreateDirectory("Assets/_Project/Settings/Gameplay");
            Directory.CreateDirectory("Assets/_Project/Resources");
            AssetDatabase.Refresh();
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.animationType = ModelImporterAnimationType.Generic; importer.importAnimation = true;
            importer.optimizeGameObjects = false; importer.animationCompression = ModelImporterAnimationCompression.Off;
            var clips = importer.defaultClipAnimations; Check(clips.Length == 1, "Expected one FBX dance take");
            clips[0].name = "BalloonBuddy_Dance_Loop"; clips[0].loopTime = true; clips[0].loopPose = false;
            importer.clipAnimations = clips; importer.SaveAndReimport();
            var sourceClip = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            Check(Mathf.Abs(sourceClip.length - 4f) < .04f, "Dance clip must be four seconds: " + sourceClip.length);
            var clip = Object.Instantiate(sourceClip); clip.name = "BalloonBuddy_Dance_Loop";
            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip); clipSettings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
            AssetDatabase.DeleteAsset(Animations + "BalloonBuddy.controller");
            AssetDatabase.DeleteAsset(Animations + "BalloonBuddy_Dance_Loop.anim");
            AssetDatabase.CreateAsset(clip, Animations + "BalloonBuddy_Dance_Loop.anim");
            var controller = AnimatorController.CreateAnimatorControllerAtPath(Animations + "BalloonBuddy.controller");
            var state = controller.layers[0].stateMachine.AddState("Dance"); state.motion = clip;
            controller.layers[0].stateMachine.defaultState = state;

            var settings = AssetDatabase.LoadAssetAtPath<BalloonBuddySettings>(Settings);
            if(settings==null) {settings=ScriptableObject.CreateInstance<BalloonBuddySettings>();AssetDatabase.CreateAsset(settings,Settings);}
            // Saved burst of pink, blue, purple and lime latex fragments.
            var popObject = new GameObject("BalloonBuddyPop"); var pop = popObject.AddComponent<ParticleSystem>();
            var main = pop.main; main.loop = false; main.playOnAwake = false; main.duration = .15f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.035f, .12f); main.gravityModifier = .8f;
            main.maxParticles = 72; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color(1,.05f,.52f),0), new GradientColorKey(new Color(.08f,.5f,1),.34f),
                new GradientColorKey(new Color(.55f,.08f,1),.67f), new GradientColorKey(new Color(.6f,1,.03f),1) },
                new[] { new GradientAlphaKey(1,0),new GradientAlphaKey(1,1) });
            main.startColor = new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };
            var emission = pop.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, 56) });
            var shape = pop.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .55f;
            var size = pop.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0,1,1,0));
            var color = pop.colorOverLifetime; color.enabled = true;
            var fade = new Gradient(); fade.SetKeys(new[] { new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1) },
                new[] {new GradientAlphaKey(1,0),new GradientAlphaKey(1,.65f),new GradientAlphaKey(0,1)});
            color.color = fade;
            var popMat = AssetDatabase.LoadAssetAtPath<Material>(Prefabs + "BalloonBuddyPop.mat");
            if(popMat==null) {popMat=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));popMat.name="BalloonBuddyPop";AssetDatabase.CreateAsset(popMat,Prefabs+"BalloonBuddyPop.mat");}
            popMat.SetFloat("_Surface",1);popMat.SetFloat("_ZWrite",0);
            popMat.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            popMat.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            popMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");popMat.SetOverrideTag("RenderType","Transparent");popMat.renderQueue=3000;
            EditorUtility.SetDirty(popMat);
            var renderer = pop.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = popMat;
            renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.lengthScale = .4f; renderer.velocityScale = .02f;
            var popAsset = PrefabUtility.SaveAsPrefabAsset(popObject, Prefabs + "BalloonBuddyPop.prefab"); Object.DestroyImmediate(popObject);

            var root = new GameObject("BalloonBuddy"); root.AddComponent<NetworkObject>();
            var rigidbody = root.AddComponent<Rigidbody>(); rigidbody.isKinematic = true; rigidbody.useGravity = false;
            var nt = root.AddComponent<NetworkTransform>(); var nts = new SerializedObject(nt);
            nts.FindProperty("_clientAuthoritative").boolValue = false; nts.ApplyModifiedPropertiesWithoutUndo();
            var buddy = root.AddComponent<BalloonBuddy>();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model); Check(model != null, "Missing model");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform); visual.name = "Visual";
            var animator = visual.GetComponent<Animator>(); if (animator == null) animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var latex = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Models/Balloon/BalloonBuddy_Latex.mat");
            foreach (var skinned in visual.GetComponentsInChildren<SkinnedMeshRenderer>()) { skinned.sharedMaterial = latex; skinned.updateWhenOffscreen = true; }
            var hurtboxes = new List<Collider>();
            var torso = root.AddComponent<CapsuleCollider>(); torso.radius = .38f; torso.height = 2.16f; torso.center = new Vector3(0,1.35f,0); hurtboxes.Add(torso);
            var bones = visual.GetComponentsInChildren<Transform>();
            foreach (string side in new[] { "L", "R" })
            {
                var arm = bones.First(t => t.name == "Arm." + side); var hand = bones.First(t => t.name == "Hand." + side);
                AddLimb(arm, arm.position, hand.position + (hand.position - arm.position).normalized * .25f, .215f, hurtboxes);
                var thigh = bones.First(t => t.name == "Thigh." + side); var foot = bones.First(t => t.name == "Foot." + side);
                AddLimb(thigh, thigh.position, foot.position + (foot.position - thigh.position).normalized * .22f, .235f, hurtboxes);
            }
            Set(buddy,"m_settings",settings); Set(buddy,"m_animator",animator); Set(buddy,"m_visual",visual);
            var pickup = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Weapons/BalloonGun/BalloonGunPickup.prefab");
            Check(pickup != null, "Missing Balloon Gun pickup");
            Set(buddy,"m_balloonGunPickup",pickup.GetComponent<WeaponPickup>());
            Set(buddy,"m_popPrefab",popAsset.GetComponent<ParticleSystem>());
            var so = new SerializedObject(buddy); var shapes = so.FindProperty("m_hurtboxes"); shapes.arraySize = hurtboxes.Count;
            for (int i=0;i<hurtboxes.Count;i++) shapes.GetArrayElementAtIndex(i).objectReferenceValue=hurtboxes[i];
            so.ApplyModifiedPropertiesWithoutUndo(); NetworkSerialization(root);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "BalloonBuddy.prefab"); Object.DestroyImmediate(root);
            settings.CharacterPrefab = prefab.GetComponent<NetworkObject>(); EditorUtility.SetDirty(settings);

            var spawner = new GameObject("BalloonBuddySpawner"); var spawn = spawner.AddComponent<BalloonBuddySpawner>();
            Set(spawn,"m_settings",settings);
            var spawnerPrefab = PrefabUtility.SaveAsPrefabAsset(spawner,Prefabs + "BalloonBuddySpawner.prefab");Object.DestroyImmediate(spawner);
            var registry = AssetDatabase.LoadAssetAtPath<BalloonBuddyEventAssets>("Assets/_Project/Resources/BalloonBuddyEventAssets.asset");
            if(registry==null) {registry=ScriptableObject.CreateInstance<BalloonBuddyEventAssets>();AssetDatabase.CreateAsset(registry,"Assets/_Project/Resources/BalloonBuddyEventAssets.asset");}
            registry.SpawnerPrefab = spawnerPrefab;EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
            var nob = prefab.GetComponent<NetworkObject>();
            Check(nob.NetworkBehaviours.Count == 2, "Incorrect serialized FishNet components");
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(nob, out string guid, out long id);
            File.WriteAllText("BalloonBuddyPrefabEntry.txt",$"  - {{fileID: {id}, guid: {guid}, type: 3}}\n");
            Check(prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 1,"Expected skinned model");
            Check(AnimationUtility.GetCurveBindings(clip).Any(b => b.propertyName.Contains("Scale")),"Squash curves missing");
            Check(!ShaderUtil.ShaderHasError(latex.shader),"Latex shader contains errors");
            for (int i=0;i<2000;i++)
            {
                Bounds b = new Bounds(new Vector3(30,0,40),new Vector3(200,30,300));
                Vector3 p = BalloonBuddySpawner.SampleEdge(b,5,12,i/1999f,(i%100)/99f);
                float edge = Mathf.Min(p.x-b.min.x,b.max.x-p.x,p.z-b.min.z,b.max.z-p.z);
                Check(edge>=4.99f && edge<=17.01f,"Position escaped edge band");
            }
            File.WriteAllText("BalloonBuddyAuthorResult.txt","PASS: prefab, weighted FBX, 4s looping animation with scale curves, settings, pop, FishNet serialization, shader and 2000 edge samples.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e) { Debug.LogException(e); File.WriteAllText("BalloonBuddyAuthorResult.txt",e.ToString()); EditorApplication.Exit(1); }
    }
    static void AddLimb(Transform parent, Vector3 start, Vector3 end, float radius, List<Collider> list)
    {
        var go = new GameObject("BalloonHurtbox"); go.transform.SetParent(parent,true);
        go.transform.position = (start+end)*.5f; go.transform.rotation = Quaternion.FromToRotation(Vector3.up,end-start);
        var shape = go.AddComponent<CapsuleCollider>(); shape.radius = radius; shape.height = Vector3.Distance(start,end)+radius*1.3f;
        list.Add(shape);
    }
}

