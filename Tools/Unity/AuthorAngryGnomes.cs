// Explicit batch authoring only: preserves all existing normal gnome assets.
using System;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using FishNet.Component.Transforming;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Object=UnityEngine.Object;

public static class AuthorAngryGnomes
{
    public const string Prefab="Assets/_Project/Prefabs/Enemies/Gnomes/AngryGnome.prefab";
    public const string Settings="Assets/_Project/Resources/AngryGnomeSettings.asset";
    public const string Controller="Assets/_Project/Animations/Gnomes/AngryGnome.controller";
    static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;Folder(Path.GetDirectoryName(p).Replace('\\','/'));AssetDatabase.CreateFolder(Path.GetDirectoryName(p).Replace('\\','/'),Path.GetFileName(p));}
    static void Ref(Object obj,string field,Object value){var s=new SerializedObject(obj);s.FindProperty(field).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    public static void Run()
    {
        try
        {
            if(File.Exists(Prefab)||File.Exists(Settings)||File.Exists(Controller))throw new Exception("Preserve existing Inspector customizations: angry gnome assets already exist.");
            Folder(Path.GetDirectoryName(Prefab).Replace('\\','/'));Folder(Path.GetDirectoryName(Controller).Replace('\\','/'));Folder("Assets/_Project/Resources");
            var settings=ScriptableObject.CreateInstance<AngryGnomeSettings>();AssetDatabase.CreateAsset(settings,Settings);
            const string model="Assets/_Project/Models/Gnomes/AngryGnome.fbx";
            var clips=AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToDictionary(c=>c.name.Split('|').Last());
            var controller=AnimatorController.CreateAnimatorControllerAtPath(Controller);
            foreach(var name in new[]{"Idle","AngryCharge_Run","MeleeAttack","HitReaction","Death"})
            {if(!clips.ContainsKey(name))throw new Exception("Missing authored clip "+name);var state=controller.layers[0].stateMachine.AddState(name);state.motion=clips[name];if(name=="Idle")controller.layers[0].stateMachine.defaultState=state;}
            var root=new GameObject("AngryGnome");root.AddComponent<NetworkObject>();var gnome=root.AddComponent<AngryGnome>();
            var agent=root.GetComponent<NavMeshAgent>();agent.radius=.26f;agent.height=1.1f;agent.baseOffset=0;agent.acceleration=18;agent.angularSpeed=540;agent.stoppingDistance=.8f;agent.enabled=false;
            var nt=root.AddComponent<NetworkTransform>();var nts=new SerializedObject(nt);nts.FindProperty("_clientAuthoritative").boolValue=false;nts.ApplyModifiedPropertiesWithoutUndo();
            var visual=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(model),root.transform);visual.name="AngryGnomeVisual";
            var animator=visual.GetComponentInChildren<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            clips["Idle"].SampleAnimation(visual,0f);
            var collider=root.AddComponent<CapsuleCollider>();collider.radius=.32f;collider.height=1.09f;collider.center=Vector3.up*.545f;
            var body=root.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
            var audio=root.AddComponent<WeaponAudioEmitter>();
            Ref(gnome,"m_settings",settings);Ref(gnome,"m_agent",agent);Ref(gnome,"m_animator",animator);Ref(gnome,"m_hurtbox",collider);Ref(gnome,"m_audio",audio);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Prefab);Object.DestroyImmediate(root);Ref(settings,"m_prefab",prefab.GetComponent<AngryGnome>());
            AssetDatabase.SaveAssets();AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab.GetComponent<NetworkObject>(),out string guid,out long id);
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/AngryGnomeNetworkReference.txt",$"  - {{fileID: {id}, guid: {guid}, type: 3}}\n");
            File.WriteAllText("Logs/AngryGnomeAuthoring.txt","PASS: angry gnome network prefab, five authored animation states, saved audio component and 5-10 swarm settings.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
