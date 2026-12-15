// Explicit headless Play mode regression. This tool is copied only into a private batch project.
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateGrapplerCombat
{
    const string Pending="GrapplerCombat.Pending",Finished="GrapplerCombat.Finished",Code="GrapplerCombat.Code";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static IEnumerator routine;
    static readonly List<string> lines=new List<string>();
    static string Report { get { var a=Environment.GetCommandLineArgs();return a[Array.IndexOf(a,"-grappleReport")+1]; } }
    static ValidateGrapplerCombat() { EditorApplication.playModeStateChanged+=State; }
    static void Require(bool ok,string message) { if(!ok)throw new Exception(message); }
    public static void Run()
    {
        Directory.CreateDirectory(Report);
        var configured=AssetDatabase.LoadAssetAtPath<GrapplerThiefSettings>("Assets/_Project/Settings/Thieves/GrapplerThiefSettings.asset");
        var defaults=ScriptableObject.CreateInstance<GrapplerThiefSettings>();
        Require(configured.AimWindup==0&&defaults.AimWindup==0,"Aim wind-up is not zero");Object.DestroyImmediate(defaults);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false))
        {
            SessionState.SetBool(Pending,false);routine=Probe();EditorApplication.update+=Tick;
        }
        if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool(Finished,false))
        {
            SessionState.SetBool(Finished,false);int code=SessionState.GetInt(Code,1);EditorApplication.delayCall+=()=>EditorApplication.Exit(code);
        }
    }
    static void Tick()
    {
        try { if(routine!=null&&!routine.MoveNext())Finish(0); }
        catch(Exception e) { lines.Add("FAIL: "+e);Debug.LogException(e);Finish(1); }
    }
    static void Finish(int code)
    {
        EditorApplication.update-=Tick;routine=null;File.WriteAllLines(Path.Combine(Report,"CombatRegression.txt"),lines);
        SessionState.SetInt(Code,code);SessionState.SetBool(Finished,true);EditorApplication.ExitPlaymode();
    }
    static void Set(object owner,string field,object value) => owner.GetType().GetField(field,Private).SetValue(owner,value);
    static T Get<T>(object owner,string field) => (T)owner.GetType().GetField(field,Private).GetValue(owner);
    static IEnumerator Probe()
    {
        var enemyPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab");
        var pickupPrefab=Resources.Load<GameObject>("WeaponPickups/GrappleGun");Require(pickupPrefab,"Grapple pickup missing");
        var collection=ScriptableObject.CreateInstance<DefaultPrefabObjects>();collection.AddObject(enemyPrefab.GetComponent<NetworkObject>());collection.AddObject(pickupPrefab.GetComponent<NetworkObject>());
        var managerRoot=new GameObject("Regression server");managerRoot.SetActive(false);var manager=managerRoot.AddComponent<NetworkManager>();manager.SpawnablePrefabs=collection;managerRoot.SetActive(true);
        yield return null;
        manager.TransportManager.Transport.SetPort(48971);manager.ServerManager.StartConnection();
        float deadline=Time.realtimeSinceStartup+20;
        while(!manager.ServerManager.Started&&Time.realtimeSinceStartup<deadline)yield return null;
        Require(manager.ServerManager.Started,"Regression server did not start");
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=Vector3.down*.5f;floor.transform.localScale=new Vector3(200,1,200);Physics.SyncTransforms();
        var scene=SceneManager.CreateScene("Grapple drop regression");
        int CountDrops()=>Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).Count(p=>p.NetworkObject.IsSpawned&&p.DisplayName=="Grapple Gun");
        var sharedSettings=Object.Instantiate(AssetDatabase.LoadAssetAtPath<ThiefSettings>("Assets/_Project/Settings/Thieves/PistolThiefSettings.asset"));sharedSettings.Health.WeaponDropChance=0;
        for(int i=0;i<32;i++)
        {
            UnityEngine.Random.InitState(i*7919+13);
            var enemy=Object.Instantiate(enemyPrefab,new Vector3((i%8)*4,0,(i/8)*4),Quaternion.identity);SceneManager.MoveGameObjectToScene(enemy,scene);
            enemy.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled=false;enemy.GetComponent<ThiefNavigator>().enabled=false;enemy.GetComponent<GrapplerThief>().enabled=false;
            var health=enemy.GetComponent<ThiefHealth>();Set(health,"m_settings",sharedSettings);manager.ServerManager.Spawn(enemy.GetComponent<NetworkObject>());
            Require(health.IsServerInitialized&&health.IsAlive,"Enemy did not initialize on server");
            if(i==0)
            {
                var grapple=enemy.GetComponent<GrapplerThief>();Require(Mathf.Abs(Get<float>(grapple,"m_nextAttack")-Time.time)<.001f,"Initial shot is delayed");
                var targetRoot=new GameObject("Unobstructed aim point");targetRoot.transform.position=new Vector3(0,0,9);targetRoot.AddComponent<NetworkObject>();var target=targetRoot.AddComponent<PlayerHealth>();
                var settings=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GrapplerThiefSettings>("Assets/_Project/Settings/Thieves/GrapplerThiefSettings.asset"));settings.HitMask=0;
                Set(grapple,"m_settings",settings);Set(grapple,"m_target",target);
                float shotTime=Time.time;typeof(GrapplerThief).GetMethod("BeginAttackServer",Private).Invoke(grapple,null);
                Require(Get<float>(grapple,"m_nextAttack")>=shotTime+settings.AttackCooldown-.001f,"Ready shot did not fire immediately");
                Require(Get<float>(grapple,"m_windupEnds")==0,"Ready shot started a wind-up");
                var telegraph=enemy.GetComponent<ThreatTelegraph>();Require(telegraph.Phase==ThreatAttackPhase.Committed,"Shot did not commit on the same frame");
                Require(Vector3.Distance(telegraph.AimPoint,target.AimPoint)<.001f,"Immediate shot used a stale telegraph aim point");
                lines.Add("PASS: zero default/saved wind-up; no spawn delay; a ready shot fires in the same frame, starts its normal cooldown and commits the current target aim point.");
                Object.Destroy(targetRoot);Object.Destroy(settings);
            }
            int before=CountDrops();health.ApplyDamageServer(1000,Vector3.forward,0);
            Require(!health.IsAlive,"Lethal damage did not kill the thief");Require(CountDrops()==before+1,"Grapple gun was not guaranteed with shared drop chance zero, seed "+i);
            var drop=Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).Where(p=>p.NetworkObject.IsSpawned&&p.DisplayName=="Grapple Gun").OrderBy(p=>Vector3.SqrMagnitude(p.transform.position-enemy.transform.position)).First();
            Require(drop.gameObject.scene==scene,"Drop spawned outside the thief's scene");
            var meshes=drop.GetComponentsInChildren<MeshFilter>(true);
            Require(meshes.Length==12&&meshes.All(f=>f.sharedMesh&&AssetDatabase.GetAssetPath(f.sharedMesh)=="Assets/_Project/Models/Weapons/GrappleGun/CG_GrappleGun.fbx"),"Death drop used a placeholder instead of the actual grapple-gun model");
            health.ApplyDamageServer(1000,Vector3.forward,0);Require(CountDrops()==before+1,"Repeated damage duplicated the death drop");
            manager.ServerManager.Despawn(enemy.GetComponent<NetworkObject>());
        }
        lines.Add("PASS: 32 actual network-spawned deaths across 32 random seeds each produced exactly one grapple-gun pickup with the shared weapon-drop chance forced to 0%.");
        lines.Add("PASS: every pickup spawned in the thief's additive scene; repeated lethal damage created no duplicate pickups.");
        lines.Add("PASS: every spawned death drop contains the actual grapple-gun meshes across all three LODs, with no cube placeholder.");
        manager.ServerManager.StopConnection(true);Object.Destroy(managerRoot);Object.Destroy(sharedSettings);yield return null;
    }
}
