// Run only in isolated headless Unity projects. Host + a separate client, including a late reconnect.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using FishNet;
using FishNet.Managing;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateJetpackFlyer
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static IEnumerator probe;static double deadline;static double resumeAt;
    static bool Client=>Environment.GetCommandLineArgs().Contains("-jetpackFlyerClient");
    static bool RecoveryProbe=>Environment.GetCommandLineArgs().Contains("-jetpackFlyerRecovery");
    static string Root=>Path.GetFullPath("../..");
    static string Signals=>Path.Combine(Root,RecoveryProbe?"Tools/JetpackFlyerRecoveryProbe":"Tools/JetpackFlyerProbe");
    static string Results=>Path.Combine(Root,RecoveryProbe ?
        (Client?"Tools/JetpackFlyerRecoveryClientValidation.txt":"Tools/JetpackFlyerRecoveryHostValidation.txt") :
        (Client?"Tools/JetpackFlyerClientValidation.txt":"Tools/JetpackFlyerHostValidation.txt"));
    static ValidateJetpackFlyer()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("JetpackFlyer.Validate",false))return;
            SessionState.SetBool("JetpackFlyer.Validate",false);probe=Client?ClientProbe():HostProbe();
            deadline=EditorApplication.timeSinceStartup+240;EditorApplication.update+=Tick;
        };
    }
    public static void Run()
    {
        Directory.CreateDirectory(Signals);File.WriteAllText(Results,"Jetpack flyer "+(Client?"client":"host")+" validation\n");
        SessionState.SetBool("JetpackFlyer.Validate",true);EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException();
            if(EditorApplication.timeSinceStartup<resumeAt)return;
            if(probe.MoveNext())
            {
                if(probe.Current is WaitForSeconds wait)
                    resumeAt=EditorApplication.timeSinceStartup+(float)typeof(WaitForSeconds).GetField("m_Seconds",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(wait);
                return;
            }
            File.AppendAllText(Results,"SUCCESS\n");EditorApplication.update-=Tick;EditorApplication.Exit(0);
        }
        catch(Exception ex){File.AppendAllText(Results,"FAIL: "+ex+"\n");Debug.LogException(ex);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);File.AppendAllText(Results,"PASS: "+message+"\n");}
    static void Set(object target,string field,object value)=>target.GetType().GetField(field,Private).SetValue(target,value);
    static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Private).Invoke(target,args);
    static void Mark(string name)=>File.WriteAllText(Path.Combine(Signals,name),"ready");
    static bool Seen(string name)=>File.Exists(Path.Combine(Signals,name));
    static JetpackFlyerController Flyer()=>Object.FindObjectsByType<JetpackFlyerController>(FindObjectsSortMode.None).FirstOrDefault(f=>f.IsSpawned);
    static NetworkManager CreateNetwork()
    {
        Application.runInBackground=true;
        foreach(var old in Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))Object.DestroyImmediate(old.gameObject);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab");
        var bootstrap=Object.Instantiate(prefab);var network=bootstrap.GetComponentInChildren<NetworkManager>();
        new GameObject("ProbeAudioListener").AddComponent<AudioListener>();
        Object.DestroyImmediate(network.GetComponent<CouchGuys.Networking.NeighbourhoodPlayerSpawner>());
        network.TransportManager.Transport.SetPort(17859);network.TransportManager.Transport.SetMaximumClients(4);
        return network;
    }
    static PlayerWeaponController SpawnPlayer(NetworkManager network,FishNet.Connection.NetworkConnection owner)
    {
        network.SceneManager.AddConnectionToScene(owner,SceneManager.GetActiveScene());
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
        var player=Object.Instantiate(prefab,new Vector3(5000,100,5000),Quaternion.identity);
        network.ServerManager.Spawn(player,owner);player.GetComponent<ThirdPersonPlayerController>().enabled=false;
        return player.GetComponent<PlayerWeaponController>();
    }
    static IEnumerator HostProbe()
    {
        var settings=Resources.Load<JetpackFlyerSettings>(JetpackFlyerSettings.ResourcesPath);
        Check(settings!=null&&settings.Prefab!=null,"Configured saved flyer prefab exists");
        Check(settings.CleanupSeconds==30f&&settings.RegionId=="suburbs","Production cleanup is 30 seconds and region is Suburbs");
        var prefab=settings.Prefab;
        Check(prefab.NetworkBehaviours.Count==3&&prefab.GetComponent<WeaponPickup>()!=null,"Serialized FishNet movement, AI and pickup behaviours");
        Check(prefab.GetComponent<PlayerWeaponController>()==null,"AI has no player inventory/input controller");
        Check(prefab.GetComponentsInChildren<MeshFilter>(true).Any(f=>f.sharedMesh!=null&&f.sharedMesh.name=="Thruster_L"),"AI uses reviewed jetpack model");
        var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Equipment/Jetpack/JetpackCube.prefab");
        Check(model.GetComponentsInChildren<MeshFilter>(true).All(f=>f.sharedMesh!=null&&f.sharedMesh.name!="Cube"),"Existing jetpack prefab uses new FBX, no cube mesh");
        var network=CreateNetwork();yield return null;
        network.ServerManager.StartConnection();network.ClientManager.StartConnection();
        float until=Time.realtimeSinceStartup+15;
        while((!network.IsClientStarted||network.ServerManager.Clients.Count<1)&&Time.realtimeSinceStartup<until)yield return null;
        Check(network.IsClientStarted,"Host network authenticated");
        network.SceneManager.AddConnectionToScene(network.ClientManager.Connection,SceneManager.GetActiveScene());
        Mark("HostReady");
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=new Vector3(0,-.5f,0);floor.transform.localScale=new Vector3(500,1,500);
        Physics.SyncTransforms();
        var tuning=Object.Instantiate(settings);Set(tuning,"m_initialDelay",new Vector2(.1f,.1f));Set(tuning,"m_spawnInterval",new Vector2(.2f,.2f));
        Set(tuning,"m_spawnChance",1f);Set(tuning,"m_maximumFlying",1);Set(tuning,"m_maximumBodies",1);
        Set(tuning,"m_altitude",new Vector2(8,8));Set(tuning,"m_settleSeconds",.2f);Set(tuning,"m_cleanupSeconds",1.8f);Set(tuning,"m_recoveredFuelSeconds",12f);
        var world=new GameObject("ValidationSuburbs");var generator=world.AddComponent<NeighbourhoodGenerator>();generator.enabled=false;
        typeof(NeighbourhoodGenerator).GetProperty("IsGenerationReady").SetValue(generator,true);
        typeof(NeighbourhoodGenerator).GetProperty("PlayableWorldBounds").SetValue(generator,new Bounds(Vector3.zero,new Vector3(180,2,180)));
        var spawner=world.AddComponent<JetpackFlyerSpawner>();Set(spawner,"m_settings",tuning);
        until=Time.realtimeSinceStartup+10;
        while(Flyer()==null&&Time.realtimeSinceStartup<until)yield return null;
        var flyer=Flyer();Check(flyer!=null&&flyer.IsFlying,"Server automatically spawns an airborne flyer in Suburbs");
        var flightHitbox=(Collider)new SerializedObject(flyer).FindProperty("m_flightHitCollider").objectReferenceValue;
        Check(flightHitbox!=null&&flightHitbox.enabled,"Airborne target uses the enlarged saved hitbox");
        Check(!flyer.GetComponent<WeaponPickup>().CanBePickedUp,"Flying robot cannot be looted");
        Vector3 first=flyer.transform.position;yield return new WaitForSeconds(.6f);
        Check(Vector3.Distance(first,flyer.transform.position)>1f,"Server continuously flies between waypoints");
        yield return new WaitForSeconds(.3f);Check(Object.FindObjectsByType<JetpackFlyerController>(FindObjectsSortMode.None).Length==1,"Configured population cap prevents duplicate spawns");
        // Many samples must span the whole playable region rather than a player-local circle.
        var sample=typeof(JetpackFlyerSpawner).GetMethod("TrySampleAirPosition",BindingFlags.Static|BindingFlags.NonPublic);
        float minX=1000,maxX=-1000,minZ=1000,maxZ=-1000;
        for(int i=0;i<150;i++)
        {
            object[] args={generator.PlayableWorldBounds,tuning,Vector3.zero};if(!(bool)sample.Invoke(null,args))continue;
            var p=(Vector3)args[2];minX=Mathf.Min(minX,p.x);maxX=Mathf.Max(maxX,p.x);minZ=Mathf.Min(minZ,p.z);maxZ=Mathf.Max(maxZ,p.z);
        }
        Check(maxX-minX>140f&&maxZ-minZ>140f,"Air sampling covers the entire Suburbs bounds");
        while(network.ServerManager.Clients.Count<2)yield return null;
        var remote=network.ServerManager.Clients.Values.First(c=>c.ClientId!=network.ClientManager.Connection.ClientId);
        while(!remote.IsAuthenticated || !remote.LoadedStartScenes(true))yield return null;
        var shooter=SpawnPlayer(network,remote);
        while(!Seen("ClientSawFlying"))yield return null;
        Check(shooter.AcquireWeaponServer(PlayerWeaponType.Pistol),"Remote player receives a real pistol");
        var weapon=(WeaponDefinition)Call(shooter,"GetWeapon",(int)PlayerWeaponType.Pistol);
        var collider=flyer.GetComponent<Collider>();Vector3 aim=collider.bounds.center;
        Call(shooter,"ResolveHitsServer",aim-Vector3.forward*8f,Vector3.forward,weapon,null,null,null);
        Check(flyer.State==JetpackFlyerController.FlightState.Falling,"Actual server hitscan shoots the flyer down");
        Check(!flightHitbox.enabled&&collider.enabled,"Shootdown immediately removes enlarged hitbox while retaining crash collider");
        Check(RocketProjectile.FindDamageTarget(collider)==flyer,"Rocket damage routing recognises flyer");
        Check(!flyer.GetComponent<WeaponPickup>().TryPickupServer(shooter),"Airborne crash cannot be looted");
        until=Time.realtimeSinceStartup+20;
        while(!flyer.CanRecover&&Time.realtimeSinceStartup<until)yield return null;
        Check(flyer.CanRecover,"Physics crash lands and settles before enabling recovery");
        Check(flyer.IsSpawned,"Uncollected body stays spawned after landing");
        Mark("Landed");
        while(!Seen("ClientReconnecting"))yield return null;
        while(network.ServerManager.Clients.Count>1)yield return null;
        Mark("HostSawDisconnect");
        while(network.ServerManager.Clients.Count<2)yield return null;
        remote=network.ServerManager.Clients.Values.First(c=>c.ClientId!=network.ClientManager.Connection.ClientId);
        while(!remote.IsAuthenticated || !remote.LoadedStartScenes(true))yield return null;
        shooter=SpawnPlayer(network,remote);
        while(!Seen("ClientLateJoinReady"))yield return null;
        Mark("Recover");
        until=Time.realtimeSinceStartup+15;
        while(flyer.State!=JetpackFlyerController.FlightState.Recovered&&Time.realtimeSinceStartup<until)yield return null;
        Check(flyer.State==JetpackFlyerController.FlightState.Recovered&&shooter.HasJetpack,"Remote E interaction transfers jetpack through server inventory");
        Check(Mathf.Abs(shooter.JetpackFuelSeconds-12f)<.01f,"Configured recoverable fuel is preserved");
        Check(!flyer.GetComponent<WeaponPickup>().TryPickupServer(shooter),"Recovered corpse cannot grant a second jetpack");
        yield return new WaitForSeconds(.5f);Check(flyer!=null&&flyer.IsSpawned,"Body remains during configured post-recovery delay");
        until=Time.realtimeSinceStartup+5;while(flyer!=null&&flyer.IsSpawned&&Time.realtimeSinceStartup<until)yield return null;
        Check(flyer==null||!flyer.IsSpawned,"Server despawns body after configured delay (production 30s)");
        Mark("HostComplete");while(!Seen("ClientComplete"))yield return null;
        Object.Destroy(world);network.ServerManager.StopConnection(true);
    }
    static IEnumerator ClientProbe()
    {
        while(!Seen("HostReady"))yield return null;
        var network=CreateNetwork();yield return null;network.ClientManager.StartConnection();
        float until=Time.realtimeSinceStartup+30;
        while((!network.IsClientStarted||Flyer()==null)&&Time.realtimeSinceStartup<until)yield return null;
        var flyer=Flyer();Check(network.IsClientStarted&&flyer!=null,"Independent client observes network-spawned flyer");
        Check(flyer.IsFlying&&!flyer.GetComponent<WeaponPickup>().CanBePickedUp,"Client receives flying state and locked loot");
        var voice=flyer.GetComponentInChildren<AudioSource>(true);
        Check(voice!=null&&voice.loop&&voice.clip.name=="sfxmint-jetpack-04"&&voice.isPlaying,"Remote flyer plays requested continuous jetpack audio");
        Vector3 first=flyer.transform.position;yield return new WaitForSeconds(.6f);
        Check(Vector3.Distance(first,flyer.transform.position)>.5f,"Remote flight movement is synchronized");Mark("ClientSawFlying");
        bool sawFalling=false;
        while(!Seen("Landed")){if(flyer.State==JetpackFlyerController.FlightState.Falling)sawFalling=true;yield return null;}
        until=Time.realtimeSinceStartup+5;while(!flyer.CanRecover&&Time.realtimeSinceStartup<until)yield return null;
        Check(sawFalling&&flyer.CanRecover,"Client observes crash and landed recovery state");
        Check(!((Collider)new SerializedObject(flyer).FindProperty("m_flightHitCollider").objectReferenceValue).enabled,
            "Remote client disables the enlarged hitbox after a crash");
        Check(!voice.isPlaying,"Crash stops jetpack sound on remote client");
        Mark("ClientReconnecting");network.ClientManager.StopConnection();
        while(!Seen("HostSawDisconnect"))yield return null;
        network.ClientManager.StartConnection();until=Time.realtimeSinceStartup+20;
        while((!network.IsClientStarted||Flyer()==null||!Flyer().CanRecover)&&Time.realtimeSinceStartup<until)yield return null;
        flyer=Flyer();Check(flyer!=null&&flyer.CanRecover,"Late reconnect receives settled crash and available jetpack");
        Check(!((Collider)new SerializedObject(flyer).FindProperty("m_flightHitCollider").objectReferenceValue).enabled,
            "Late join keeps the enlarged hitbox disabled");
        Mark("ClientLateJoinReady");while(!Seen("Recover"))yield return null;
        PlayerWeaponController owner=null;until=Time.realtimeSinceStartup+10;
        while(owner==null&&Time.realtimeSinceStartup<until)
        {
            owner=Object.FindObjectsByType<PlayerWeaponController>(FindObjectsSortMode.None).FirstOrDefault(p=>p.IsOwner&&p.IsClientInitialized);yield return null;
        }
        Check(owner!=null,"Late client owns a networked player");owner.GetComponent<ThirdPersonPlayerController>().enabled=false;
        Bounds bodyBounds=flyer.GetComponent<Collider>().bounds;
        owner.transform.position=new Vector3(bodyBounds.max.x+.45f,bodyBounds.min.y+.02f,bodyBounds.center.z);
        yield return new WaitForSeconds(.5f);
        var carrier=owner.GetComponent<PlayerCouchCarrier>();until=Time.realtimeSinceStartup+8;
        object[] targets={null,null,null,null,false,true};
        Call(carrier,"FindNearestInteraction",targets);
        Check(targets[3] as WeaponPickup==flyer.GetComponent<WeaponPickup>(),
            "Normal interaction selection reaches the fallen body from outside its collider");
        while(!owner.HasJetpack&&Time.realtimeSinceStartup<until)
        {
            Call(carrier,"TryRequestNearestInteraction");yield return new WaitForSeconds(.25f);
        }
        Check(owner.HasJetpack,"Remote pickup RPC grants a jetpack");
        until=Time.realtimeSinceStartup+3;while(flyer.State!=JetpackFlyerController.FlightState.Recovered&&Time.realtimeSinceStartup<until)yield return null;
        Check(flyer.State==JetpackFlyerController.FlightState.Recovered&&!flyer.GetComponent<WeaponPickup>().CanBePickedUp,"Pack removal and exhausted pickup replicate");
        until=Time.realtimeSinceStartup+6;while(Flyer()!=null&&Time.realtimeSinceStartup<until)yield return null;
        Check(Flyer()==null,"Body cleanup despawns on remote client");
        while(!Seen("HostComplete"))yield return null;Mark("ClientComplete");network.ClientManager.StopConnection();
    }
}
