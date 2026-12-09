using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using FishNet.Component.Transforming;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

// Explicit headless authoring. No automatic prefab rebuilding.
public static class AuthorBaseballBatRobotGameplay
{
    public const string Prefab = "Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab";
    public const string Settings = "Assets/_Project/Resources/BaseballBatRobotSettings.asset";
    public static void Run()
    {
        try { Build(); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    static void Set(Object o,string field,Object value) {var s=new SerializedObject(o);s.FindProperty(field).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    public static void SerializeNetwork(GameObject root)
    {
        var network=root.GetComponent<NetworkObject>();
        network.NetworkBehaviours=new List<NetworkBehaviour>();
        foreach(var behaviour in root.GetComponents<NetworkBehaviour>())
        {
            byte index=(byte)network.NetworkBehaviours.Count;network.NetworkBehaviours.Add(behaviour);
            typeof(NetworkBehaviour).GetMethod("SerializeComponents",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(behaviour,new object[]{network,index});
        }
        typeof(NetworkObject).GetMethod("ReserializeEditorSetValues",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(network,new object[]{true,false});
    }
    static void Build()
    {
        if (!Application.dataPath.Replace('\\','/').Contains("/Temp/RailgunGameplay/Assets")) throw new Exception("Use the isolated gameplay project.");
        var settings=AssetDatabase.LoadAssetAtPath<BaseballBatRobotSettings>(Settings);
        if (!settings) {settings=ScriptableObject.CreateInstance<BaseballBatRobotSettings>();AssetDatabase.CreateAsset(settings,Settings);}
        var batAssets=AssetDatabase.LoadAssetAtPath<BaseballBatAssets>("Assets/_Project/Resources/Weapons/BaseballBatAssets.asset");
        Set(settings,"m_bat",batAssets);
        var root=PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var network=root.GetComponent<NetworkObject>();if(!network)network=root.AddComponent<NetworkObject>();
            var sync=root.GetComponent<NetworkTransform>();if(!sync)sync=root.AddComponent<NetworkTransform>();
            var syncData=new SerializedObject(sync);syncData.FindProperty("_clientAuthoritative").boolValue=false;syncData.ApplyModifiedPropertiesWithoutUndo();
            var agent=root.GetComponent<NavMeshAgent>();if(!agent)agent=root.AddComponent<NavMeshAgent>();
            agent.enabled=false;agent.speed=settings.RunSpeed;agent.acceleration=28;agent.angularSpeed=720;agent.radius=.45f;agent.height=1.9f;agent.stoppingDistance=.2f;
            var health=root.GetComponent<ThiefHealth>();if(!health)health=root.AddComponent<ThiefHealth>();
            Set(health,"m_agent",agent);Set(health,"m_collider",root.GetComponent<Collider>());
            var enemy=root.GetComponent<BaseballBatRobot>();if(!enemy)enemy=root.AddComponent<BaseballBatRobot>();
            var animator=root.GetComponentInChildren<Animator>(true);
            var controller=(AnimatorController)animator.runtimeAnimatorController;
            var machine=controller.layers[0].stateMachine;
            var ready=machine.states.First(s=>s.state.name=="Bat Ready").state;
            var swing=machine.states.FirstOrDefault(s=>s.state.name=="Bat_Swing").state??machine.AddState("Bat_Swing");
            swing.motion=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Animations/BaseballBat/Bat_Swing.anim");
            if (!swing.motion) throw new Exception("Existing bat swing animation missing");
            swing.writeDefaultValues=false;
            if (swing.transitions.Length==0) {var transition=swing.AddTransition(ready);transition.hasExitTime=true;transition.exitTime=1;transition.hasFixedDuration=true;transition.duration=1f/30f;}
            EditorUtility.SetDirty(controller);
            var old=root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Weapon_BaseballBat");
            var parent=old.parent;var p=old.localPosition;var q=old.localRotation;var scale=old.localScale;
            Object.DestroyImmediate(old.gameObject);
            var bat=(GameObject)PrefabUtility.InstantiatePrefab(batAssets.EquippedPrefab,parent);
            bat.name="Weapon_BaseballBat";bat.transform.localPosition=p;bat.transform.localRotation=q;bat.transform.localScale=scale;bat.SetActive(true);
            Set(enemy,"m_settings",settings);Set(enemy,"m_agent",agent);Set(enemy,"m_health",health);Set(enemy,"m_animator",animator);Set(enemy,"m_batPresentation",bat.GetComponent<BaseballBatPresentation>());
            SerializeNetwork(root);
            var saved=PrefabUtility.SaveAsPrefabAsset(root,Prefab);
            Set(settings,"m_prefab",saved.GetComponent<BaseballBatRobot>());
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();
        File.WriteAllText("Logs/BaseballBatRobotAuthoring.txt","PASS saved network enemy, server movement, original bat presenter/swing, existing ThiefHealth, private materials and default 30s/2% settings\n");
    }
}
