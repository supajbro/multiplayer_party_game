using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Weapons;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateBalloonNpcTargets
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static IEnumerator probe;static double deadline;static float until;static int exceptions;
    const string Report="BalloonNpcTargetsResult.txt";
    static ValidateBalloonNpcTargets()
    {
        EditorApplication.playModeStateChanged+=s=>
        {
            if(s!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("BalloonNpc.Test",false))return;
            SessionState.SetBool("BalloonNpc.Test",false);EditorApplication.LockReloadAssemblies();
            exceptions=0;
            Application.logMessageReceived+=(m,stack,t)=>{if(t==LogType.Exception && !stack.Contains("UnityEditor.Search"))exceptions++;};
            probe=RunProbe();deadline=EditorApplication.timeSinceStartup+100;EditorApplication.update+=Tick;
        };
    }
    public static void Run()
    {
        File.WriteAllText(Report,"");EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool("BalloonNpc.Test",true);EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        try {
            // These peers share one editor physics world. Their remote replicas
            // must not collide with the authoritative actors at the same positions.
            foreach(var n in Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
                if(n.IsClientInitialized&&!n.IsServerInitialized)
                    foreach(var body in n.GetComponentsInChildren<Rigidbody>())body.detectCollisions=false;
            if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException();if(probe.MoveNext())return;Finish(0,"SUCCESS");}
        catch(Exception e){Debug.LogException(e);Finish(1,"FAIL: "+e);}
    }
    static void Finish(int code,string message)
    {
        File.AppendAllText(Report,message+"\n");EditorApplication.update-=Tick;
        EditorApplication.Exit(code);
    }
    static void Check(bool test,string message){if(!test)throw new Exception(message);File.AppendAllText(Report,"PASS: "+message+"\n");}
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Flags).SetValue(o,value);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Flags).Invoke(o,args);
    static BalloonLiftEffect Effect(NetworkObject n)=>Object.FindObjectsByType<BalloonLiftEffect>(FindObjectsSortMode.None).FirstOrDefault(e=>e.IsServerInitialized&&e.Target==n);
    static NetworkManager Manager(string name,SinglePrefabObjects list)
    {
        var go=new GameObject(name);go.SetActive(false);var manager=go.AddComponent<NetworkManager>();
        Set(manager,"_persistence",NetworkManager.PersistenceType.AllowMultiple);Set(manager,"_dontDestroyOnLoad",false);
        manager.SpawnablePrefabs=list;go.SetActive(true);
        manager.TransportManager.Transport.SetPort(28381);manager.TransportManager.Transport.SetClientAddress("127.0.0.1");return manager;
    }
    static IEnumerator RunProbe()
    {
        Application.runInBackground=true;
        var settings=Resources.Load<BalloonGunSettings>(BalloonGunSettings.ResourcesPath);
        var pedestrianSettings=Resources.Load<PedestrianSettings>("Pedestrians/PedestrianSettings");
        Check(settings!=null&&settings.LiftPrefab!=null&&pedestrianSettings!=null,"Existing gun and pedestrian settings load");
        Check((byte)BalloonTargetKind.Player==7&&(byte)BalloonTargetKind.Pedestrian==8&&(byte)BalloonTargetKind.TrafficCar==9,"Existing network enum IDs preserved");
        var pedestrianPrefab=pedestrianSettings.Characters.First(n=>n!=null);
        var trafficPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/TrafficCar.prefab").GetComponent<NetworkObject>();
        Check(pedestrianPrefab!=null&&trafficPrefab!=null,"Saved network pedestrian and traffic prefabs available");
        var list=ScriptableObject.CreateInstance<SinglePrefabObjects>();list.AddObject(settings.LiftPrefab.NetworkObject);list.AddObject(pedestrianPrefab);list.AddObject(trafficPrefab);
        var server=Manager("Balloon NPC dedicated server",list);server.ServerManager.StartConnection();
        until=Time.realtimeSinceStartup+1;while(Time.realtimeSinceStartup<until)yield return null;
        var client=Manager("Balloon NPC remote client",list);client.ClientManager.StartConnection();
        until=Time.realtimeSinceStartup+8;while((!client.IsClientStarted||server.ServerManager.Clients.Count<1)&&Time.realtimeSinceStartup<until)yield return null;
        Check(server.IsServerStarted&&client.IsClientOnlyStarted,"Dedicated server and independent client connected");
        NetworkManager late=null;
        foreach(int scenario in new[]{0,1,2})
        {
            bool ped=scenario==0;bool distant=scenario==2;
            var kind=ped?BalloonTargetKind.Pedestrian:BalloonTargetKind.TrafficCar;
            var tuning=settings.For(kind);Set(tuning,"m_seconds",1.8f);Set(tuning,"m_height",3f);
            var target=Object.Instantiate(ped?pedestrianPrefab:trafficPrefab,new Vector3(4000+scenario*20,30,4000),Quaternion.identity);
            server.ServerManager.Spawn(target);yield return null;
            PedestrianController pedestrian=target.GetComponent<PedestrianController>();
            TrafficVehicleController traffic=target.GetComponent<TrafficVehicleController>();
            var trafficSettings=ScriptableObject.CreateInstance<TrafficSettings>();
            if(ped)Call(pedestrian,"InitialiseRecipientServer",null,pedestrianSettings);
            if(distant)
            {
                Set(traffic,"m_simulationSettings",trafficSettings);Call(traffic,"SetDistantSimulation",true);
                Check(target.GetComponent<Rigidbody>().isKinematic,"Distant NPC car starts in kinematic simulation");
            }
            var hit=target.GetComponentsInChildren<Collider>().First(c=>c.enabled&&(ped||!c.isTrigger));
            Check(BalloonLiftEffect.TryApplyServer(hit,null,settings),"Actual NPC hurtbox accepts balloon: "+scenario);
            yield return null;
            var effect=Effect(target);Check(effect!=null&&effect.Kind==kind,"Correct target classification: "+scenario);
            float start=target.transform.position.y;
            if(ped)
            {
                var ragdoll=target.GetComponentInChildren<PedestrianRagdoll>();
                Check(pedestrian.IsAlive&&ragdoll.IsFallen&&!ragdoll.Body.isKinematic,"Living pedestrian enters replicated dynamic ragdoll");
            }
            else Check(!target.GetComponent<Rigidbody>().isKinematic&&!traffic.IsDistantSimulation,"NPC car switches to full physics");
            until=Time.time+.7f;while(Time.time<until)yield return null;
            Check(target.transform.position.y>start+.15f,"Server physics raises target: "+scenario+" ("+start+" -> "+target.transform.position.y+")");
            until=Time.realtimeSinceStartup+3;while(!client.ClientManager.Objects.Spawned.ContainsKey(target.ObjectId)&&Time.realtimeSinceStartup<until)yield return null;
            var replica=client.ClientManager.Objects.Spawned[target.ObjectId];
            Check(BalloonLiftEffect.IsLifted(replica),"Remote client receives balloon target and effect: "+scenario);
            Check(BalloonLiftEffect.TryApplyServer(hit,null,settings)&&Effect(target)==effect,"Repeat hit refreshes one balloon: "+scenario);
            if(distant)
            {
                Set(traffic,"m_serverDriving",true);Set(traffic,"m_fullPhysicsUntil",0f);
                Call(traffic,"RefreshSimulationServer",new List<TrafficObserver>(),trafficSettings);
                Check(!traffic.IsDistantSimulation&&!target.GetComponent<Rigidbody>().isKinematic,"Lift prevents distant simulation after interaction grace expires");
                Check(!(bool)typeof(TrafficVehicleController).GetProperty("CanPool",Flags).GetValue(traffic),"Lifted traffic cannot be pooled/despawned as dormant traffic");
                late=Manager("Balloon NPC late client",list);late.ClientManager.StartConnection();
                until=Time.realtimeSinceStartup+1;while(Time.realtimeSinceStartup<until)yield return null;
                Check(late.IsClientStarted&&late.ClientManager.Objects.Spawned.ContainsKey(target.ObjectId),"Late joiner receives lifted NPC car");
                Check(BalloonLiftEffect.IsLifted(late.ClientManager.Objects.Spawned[target.ObjectId]),"Late joiner receives active balloon effect");
            }
            until=Time.time+2.1f;while(Time.time<until)yield return null;
            Check(!BalloonLiftEffect.IsLifted(target)&&!BalloonLiftEffect.IsLifted(replica),"Timed balloon expires on server and client: "+scenario);
            if(ped)Check(pedestrian.IsAlive,"Pedestrian survives balloon lift");
            server.ServerManager.Despawn(target);yield return null;
        }
        Check(exceptions==0,"No gameplay exceptions");
        if(late!=null)late.ClientManager.StopConnection();client.ClientManager.StopConnection();server.ServerManager.StopConnection(true);
    }
}
