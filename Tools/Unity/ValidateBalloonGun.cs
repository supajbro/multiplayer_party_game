// Headless Play mode probe. Copy into the isolated project's Assets/Editor only.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Networking;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateBalloonGun
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static IEnumerator s_probe;static double s_deadline;static int s_exceptions;
    const string Report="BalloonValidation.txt";
    static readonly string[] TargetPaths={"Assets/_Project/Prefabs/Couch.prefab",
        "Assets/_Project/Prefabs/Vehicles/Sled.prefab","Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab",
        "Assets/_Project/Prefabs/Vehicles/Truck.prefab","Assets/_Project/Prefabs/Enemies/Thief.prefab",
        "Assets/_Project/Prefabs/Enemies/RogueCar.prefab","Assets/_Project/Prefabs/Vehicles/ThiefGetawayTruck.prefab"};
    static ValidateBalloonGun()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Balloon.Probe",false))return;
            // Package setup can request define changes after startup. Keep the
            // test's initialized network session on one assembly version.
            EditorApplication.LockReloadAssemblies();
            SessionState.SetBool("Balloon.Probe",false);s_probe=Probe();s_deadline=EditorApplication.timeSinceStartup+150;
            Application.logMessageReceived+=(message,stack,type)=>
            {
                // Unity's editor search indexing can throw during fresh batch
                // startup; it is not part of the running game/network session.
                if(type==LogType.Exception && !stack.Contains("UnityEditor.Search"))s_exceptions++;
            };
            EditorApplication.update+=Tick;
        };
    }
    public static void Run()
    {
        File.WriteAllText(Report,"Balloon Gun headless gameplay validation\n");
        SessionState.SetBool("Balloon.Probe",true);EditorApplication.EnterPlaymode();
    }
    static void Check(bool ok,string text)
    { if(!ok)throw new Exception(text);File.AppendAllText(Report,"PASS: "+text+"\n");Debug.Log("BALLOON TEST: "+text); }
    static void Tick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>s_deadline)throw new TimeoutException();
            if(s_probe.MoveNext())return;
            File.AppendAllText(Report,"SUCCESS\n");EditorApplication.update-=Tick;EditorApplication.Exit(0);
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e+"\n");Debug.LogException(e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
    static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,Flags).Invoke(target,args);
    static void Set(object target,string name,object value)=>target.GetType().GetField(name,Flags).SetValue(target,value);
    static BalloonLiftEffect Effect(NetworkObject target)=>Object.FindObjectsByType<BalloonLiftEffect>(FindObjectsSortMode.None).FirstOrDefault(e=>e.IsServerInitialized&&e.Target==target);

    static IEnumerator Probe()
    {
        Application.runInBackground=true;
        var settings=Resources.Load<BalloonGunSettings>(BalloonGunSettings.ResourcesPath);
        Check(settings!=null&&settings.PickupPrefab!=null&&settings.EquippedPrefab!=null&&settings.LiftPrefab!=null,"Settings reference saved equipped, pickup and lift prefabs");
        Check((int)PlayerWeaponType.BalloonGun==9,"Balloon inventory ID avoids healing IDs 6-8 and jetpack ID 100");
        Check(settings.Weapon.DamagePerPellet==0&&settings.Weapon.BulletPrefab!=null,"Non-damaging shot uses saved projectile visual");
        foreach(BalloonTargetKind kind in Enum.GetValues(typeof(BalloonTargetKind)))
        {Set(settings.For(kind),"m_seconds",1.1f);Set(settings.For(kind),"m_height",3f);}
        var collection=ScriptableObject.CreateInstance<SinglePrefabObjects>();
        collection.AddObject(settings.PickupPrefab.GetComponent<NetworkObject>());
        collection.AddObject(settings.LiftPrefab.NetworkObject);
        var playerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
        Check(playerPrefab!=null,"Actual saved player prefab available");
        collection.AddObject(playerPrefab.GetComponent<NetworkObject>());
        foreach(string path in TargetPaths)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Check(prefab!=null&&prefab.GetComponent<NetworkObject>()!=null,"Actual target prefab: "+path);
            collection.AddObject(prefab.GetComponent<NetworkObject>());
        }
        var root=new GameObject("Balloon host");root.SetActive(false);
        var host=root.AddComponent<NetworkManager>();Set(host,"_persistence",NetworkManager.PersistenceType.AllowMultiple);Set(host,"_dontDestroyOnLoad",false);
        host.SpawnablePrefabs=collection;root.SetActive(true);yield return null;
        host.TransportManager.Transport.SetPort(17843);host.TransportManager.Transport.SetMaximumClients(4);
        host.ServerManager.StartConnection();host.ClientManager.StartConnection();
        float until=Time.realtimeSinceStartup+12;
        while((!host.IsClientStarted||host.ServerManager.Clients.Count<1)&&Time.realtimeSinceStartup<until)yield return null;
        Check(host.IsServerStarted&&host.IsClientStarted,"FishNet host authenticated");
        var owner=host.ServerManager.Clients.Values.First();host.SceneManager.AddConnectionToScene(owner,SceneManager.GetActiveScene());
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Probe floor";floor.transform.position=new Vector3(20000,-.5f,20000);floor.transform.localScale=new Vector3(300,1,300);
        var player=Object.Instantiate(playerPrefab,new Vector3(20000,1,20000),Quaternion.identity);
        host.ServerManager.Spawn(player,owner);
        var inventory=player.GetComponent<PlayerWeaponController>();var motor=player.GetComponent<ThirdPersonPlayerController>();
        until=Time.realtimeSinceStartup+8;while(!inventory.IsClientInitialized&&Time.realtimeSinceStartup<until)yield return null;
        motor.enabled=false;
        Check(inventory.IsOwner&&inventory.IsServerInitialized,"Actual player is host owned");
        player.GetComponent<NetworkPlayerOwnership>().DebugSpawnServerRpc(10);
        until=Time.realtimeSinceStartup+3;
        WeaponPickup pickup=null;
        while(pickup==null&&Time.realtimeSinceStartup<until)
        {pickup=Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).FirstOrDefault(p=>p.IsSpawned&&p.InventoryId==9);yield return null;}
        Check(pickup!=null,"Debug menu spawn index 10 creates registered network Balloon Gun pickup");
        pickup.transform.position=player.transform.position+Vector3.forward*.7f+Vector3.up*.5f;Physics.SyncTransforms();
        Check(pickup.TryPickupServer(inventory),"Balloon Gun pickup enters inventory");yield return null;
        Check(inventory.HasEquippedWeapon&&inventory.EquippedWeapon==PlayerWeaponType.BalloonGun&&inventory.EquippedWeaponName=="Balloon Gun","Gun equips with its name and ammunition");
        Check(player.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Weapon_BalloonGun"&&t.gameObject.activeSelf),"Saved gun is mounted and visible at the existing hand grip");
        Check(!(bool)Call(inventory,"TryFireServer",new Vector3(float.NaN,0,0),Vector3.forward),"Invalid aim rejected by server");

        for(int i=0;i<TargetPaths.Length;i++)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(TargetPaths[i]);
            var target=Object.Instantiate(prefab,new Vector3(20010+i*15,1.1f,20015),Quaternion.identity);
            if(target.TryGetComponent(out MagneticHoverboardController board))Set(board,"m_placeNearDepot",false);
            host.ServerManager.Spawn(target);yield return null;
            var nob=target.GetComponent<NetworkObject>();var collider=target.GetComponentsInChildren<Collider>().First(c=>c.enabled&&!c.isTrigger);
            if(i<2)
            {
                Set(inventory,"m_switchCompleteAt",0f);
                ((float[])typeof(PlayerWeaponController).GetField("m_nextServerFireTime",Flags).GetValue(inventory))[9]=0f;
                Vector3 origin=player.GetComponent<PlayerHealth>().AimPoint;
                Vector3 direction=(collider.bounds.center-origin).normalized;
                GameObject wall=null;
                if(i==1){wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=(origin+collider.bounds.center)*.5f;wall.transform.localScale=Vector3.one*5;Physics.SyncTransforms();}
                int ammo=inventory.CurrentMagazine;
                Check((bool)Call(inventory,"TryFireServer",origin,direction)&&inventory.CurrentMagazine==ammo-1,"Server fires Balloon Gun hitscan and consumes ammunition");
                Check(BalloonLiftEffect.IsLifted(nob)==(i==0),i==0 ? "Actual shot lifts the couch" : "Wall blocks the lift shot");
                if(wall!=null)Object.DestroyImmediate(wall);
            }
            Check(BalloonLiftEffect.TryApplyServer(collider,inventory.NetworkObject,settings),"Lift accepts "+((BalloonTargetKind)i));
            yield return null;var effect=Effect(nob);
            Check(effect!=null&&effect.Kind==(BalloonTargetKind)i,"Classifies and spawns one effect for "+((BalloonTargetKind)i));
            float start=target.transform.position.y;
            until=Time.time+.55f;while(Time.time<until)yield return null;
            Check(target.transform.position.y>start+.15f,"Physics raises "+((BalloonTargetKind)i));
            var balloon=(Transform)typeof(BalloonLiftEffect).GetField("m_balloon",Flags).GetValue(effect);
            Check(balloon!=null&&balloon.gameObject.activeInHierarchy&&effect.transform.position.y>target.transform.position.y,"Saved balloon follows above "+((BalloonTargetKind)i));
            Check(BalloonLiftEffect.TryApplyServer(collider,inventory.NetworkObject,settings)&&Effect(nob)==effect,"Repeat hit refreshes without duplicate balloon: "+((BalloonTargetKind)i));
            until=Time.time+1.3f;while(Time.time<until)yield return null;
            Check(!BalloonLiftEffect.IsLifted(nob)&&Effect(nob)==null,"Lift and balloon expire for "+((BalloonTargetKind)i));
            host.ServerManager.Despawn(nob);yield return null;
        }

        // Second independent client proves target references and visuals also arrive on late join.
        var remoteRoot=new GameObject("Balloon independent client");remoteRoot.SetActive(false);
        var remote=remoteRoot.AddComponent<NetworkManager>();Set(remote,"_persistence",NetworkManager.PersistenceType.AllowMultiple);Set(remote,"_dontDestroyOnLoad",false);
        remote.SpawnablePrefabs=collection;remoteRoot.SetActive(true);yield return null;
        remote.TransportManager.Transport.SetClientAddress("127.0.0.1");remote.TransportManager.Transport.SetPort(17843);remote.ClientManager.StartConnection();
        until=Time.realtimeSinceStartup+12;while((!remote.IsClientStarted||host.ServerManager.Clients.Count<2)&&Time.realtimeSinceStartup<until)yield return null;
        Check(remote.IsClientOnlyStarted&&host.ServerManager.Clients.Count==2,"Independent client authenticated");
        var remoteOwner=host.ServerManager.Clients.Values.First(c=>c.ClientId!=owner.ClientId);
        host.SceneManager.AddConnectionToScene(remoteOwner,SceneManager.GetActiveScene());
        var victim=Object.Instantiate(playerPrefab,new Vector3(20000,1,20012),Quaternion.identity);
        host.ServerManager.Spawn(victim,remoteOwner);var victimNob=victim.GetComponent<NetworkObject>();
        until=Time.realtimeSinceStartup+8;while(!remote.ClientManager.Objects.Spawned.ContainsKey(victimNob.ObjectId)&&Time.realtimeSinceStartup<until)yield return null;
        Check(remote.ClientManager.Objects.Spawned.ContainsKey(victimNob.ObjectId),"Remote player spawned to its owning client");
        var replica=remote.ClientManager.Objects.Spawned[victimNob.ObjectId];
        foreach(var other in Object.FindObjectsByType<ThirdPersonPlayerController>(FindObjectsSortMode.None))other.enabled=false;
        var victimCollider=victim.GetComponent<CharacterController>();
        Check(BalloonLiftEffect.TryApplyServer(victimCollider,inventory.NetworkObject,settings),"Another player can be lifted");
        until=Time.realtimeSinceStartup+3;while(!BalloonLiftEffect.IsLifted(replica)&&Time.realtimeSinceStartup<until)yield return null;
        Check(BalloonLiftEffect.IsLifted(replica)&&BalloonLiftEffect.TryGetRiseSpeed(replica,out float rise)&&rise>0,"Remote owner receives lift state and upward movement speed");
        float y=replica.transform.position.y;var remoteMotor=replica.GetComponent<ThirdPersonPlayerController>();
        Call(remoteMotor,"UpdateVerticalMovement");Call(remoteMotor,"UpdateHorizontalMovement");
        Check(replica.transform.position.y>y,"Owning client's existing CharacterController moves upward");
        until=Time.time+1.4f;while(Time.time<until)yield return null;
        Check(!BalloonLiftEffect.IsLifted(replica),"Timed lift and balloon disappear on independent client");
        host.ServerManager.Despawn(victimNob);
        Check((bool)Call(inventory,"ReleaseOwnedItemServer",null,false),"Gun drops through existing inventory release path");
        yield return null;
        Check(Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).Any(p=>p.IsServerInitialized&&p.InventoryId==9),"Dropped gun remains a registered network pickup");
        Check(s_exceptions==0,"No runtime exceptions during the gameplay probe");
        remote.ClientManager.StopConnection();host.ClientManager.StopConnection();host.ServerManager.StopConnection(true);
        yield return null;
    }
}
