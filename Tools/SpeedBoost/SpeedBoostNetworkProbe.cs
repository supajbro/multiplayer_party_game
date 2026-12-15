using System;
using System.Collections;
using System.IO;
using System.Reflection;
using CouchGuys.Networking;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

// Non-interactive test harness. Uses the saved bootstrap, player and orb prefabs.
[InitializeOnLoad]
public static class SpeedBoostNetworkProbe
{
    const string Pending="SpeedBoostNetworkProbe.Pending";
    const string Player="Assets/_Project/Prefabs/Players/Player.prefab";
    const string Orb="Assets/_Project/Prefabs/AI/SpeedBoostOrb.prefab";
    static IEnumerator test;
    static float deadline;
    static NetworkManager host,guest,lateJoiner;
    static string Report=>Path.GetFullPath("../../Artifacts/SpeedBoostVFX/NetworkProbe.txt");
    static SpeedBoostNetworkProbe(){if(SessionState.GetBool(Pending,false))EditorApplication.update+=Tick;}
    public static void Run()
    {
        if(!Directory.GetCurrentDirectory().Contains("speed-boost-validation"))throw new Exception("Use isolated validation project.");
        Directory.CreateDirectory(Path.GetDirectoryName(Report));File.WriteAllText(Report,"Real FishNet host and remote client speed-orb probe\n");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool(Pending,true);EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            if(test==null){test=Probe();deadline=Time.realtimeSinceStartup+60f;SessionState.SetBool(Pending,false);}
            if(Time.realtimeSinceStartup>deadline)throw new Exception("Timed out");
            if(!test.MoveNext())Finish(0);
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e+"\n");Finish(1);}
    }
    static void Finish(int code)
    {
        EditorApplication.update-=Tick;SessionState.SetBool(Pending,false);
        lateJoiner?.ClientManager.StopConnection();guest?.ClientManager.StopConnection();host?.ClientManager.StopConnection();host?.ServerManager.StopConnection(true);
        EditorApplication.Exit(code);
    }
    static void Check(bool condition,string message)
    {if(!condition)throw new Exception(message);File.AppendAllText(Report,"PASS: "+message+"\n");}
    static NetworkManager Manager(string name)
    {
        var parent=new GameObject(name);parent.SetActive(false);
        var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab"),parent.transform);
        Object.DestroyImmediate(root.GetComponent<NeighbourhoodPlayerSpawner>());
        Object.DestroyImmediate(root.GetComponent<GameplaySessionController>());
        var manager=root.GetComponent<NetworkManager>();var data=new SerializedObject(manager);
        data.FindProperty("_persistence").intValue=(int)NetworkManager.PersistenceType.AllowMultiple;
        data.FindProperty("_dontDestroyOnLoad").boolValue=false;data.ApplyModifiedPropertiesWithoutUndo();
        var registry=ScriptableObject.CreateInstance<SinglePrefabObjects>();
        registry.AddObject(AssetDatabase.LoadAssetAtPath<NetworkObject>(Player));registry.AddObject(AssetDatabase.LoadAssetAtPath<NetworkObject>(Orb));manager.SpawnablePrefabs=registry;
        var transport=root.GetComponent<FishNet.Transporting.Tugboat.Tugboat>();data=new SerializedObject(transport);
        data.FindProperty("_maximumClients").intValue=3;data.FindProperty("_port").intValue=22583;data.ApplyModifiedPropertiesWithoutUndo();
        parent.SetActive(true);return manager;
    }
    static IEnumerator Probe()
    {
        host=Manager("Boost host");host.ServerManager.StartConnection();host.ClientManager.StartConnection();
        guest=Manager("Boost guest");guest.ClientManager.StartConnection();
        while(host.ServerManager.Clients.Count<2||!guest.IsClientStarted||!guest.ClientManager.Connection.IsValid)yield return null;
        var player=Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>(Player),new Vector3(0,10,0),Quaternion.identity);
        host.ServerManager.Spawn(player,host.ServerManager.Clients[guest.ClientManager.Connection.ClientId]);
        while(!guest.ClientManager.Objects.Spawned.ContainsKey(player.ObjectId))yield return null;
        var remote=guest.ClientManager.Objects.Spawned[player.ObjectId];
        player.GetComponent<ThirdPersonPlayerController>().enabled=false;remote.GetComponent<ThirdPersonPlayerController>().enabled=false;
        var boost=player.GetComponent<PlayerSpeedBoost>();var remoteBoost=remote.GetComponent<PlayerSpeedBoost>();
        var settings=Object.Instantiate(boost.Settings);
        typeof(PlayerSpeedBoostSettings).GetField("m_duration",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(settings,6f);
        var settingsField=typeof(PlayerSpeedBoost).GetField("m_settings",BindingFlags.Instance|BindingFlags.NonPublic);
        settingsField.SetValue(boost,settings);settingsField.SetValue(remoteBoost,settings);
        var orb=Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>(Orb),new Vector3(100,10,0),Quaternion.identity);host.ServerManager.Spawn(orb);
        var pickup=orb.GetComponent<SpeedBoostOrb>();
        bool collected=(bool)typeof(SpeedBoostOrb).GetMethod("TryCollectServer",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(pickup,new object[]{player.GetComponent<Collider>()});
        Check(collected&&boost.SpeedMultiplier==2f&&boost.JumpHeightMultiplier==2f,"Remote-owned human collects on server and receives both 2x multipliers");
        while(remoteBoost.Remaining<=0f)yield return null;
        Check(remoteBoost.SpeedMultiplier==2f&&remoteBoost.JumpHeightMultiplier==2f,"Boost replicates to actual remote owner");
        yield return null;
        var hostVfx=player.GetComponentInChildren<PlayerSpeedBoostVfx>();
        var guestVfx=remote.GetComponentInChildren<PlayerSpeedBoostVfx>();
        Check(hostVfx!=null&&guestVfx!=null&&hostVfx.IsVisible&&guestVfx.IsVisible,"Stationary owner and observing host both show locally simulated lightning");
        lateJoiner=Manager("Boost late joiner");lateJoiner.ClientManager.StartConnection();
        while(!lateJoiner.IsClientStarted||!lateJoiner.ClientManager.Objects.Spawned.ContainsKey(player.ObjectId))yield return null;
        var latePlayer=lateJoiner.ClientManager.Objects.Spawned[player.ObjectId];
        latePlayer.GetComponent<ThirdPersonPlayerController>().enabled=false;
        var lateVfx=latePlayer.GetComponentInChildren<PlayerSpeedBoostVfx>();
        while(!lateVfx.IsVisible)yield return null;
        Check(latePlayer.GetComponent<PlayerSpeedBoost>().Remaining>0f&&lateVfx.IsVisible,"Late joiner sees existing active boost without replaying a pickup RPC");
        while(boost.Remaining>1f)yield return null;
        boost.GrantServer();Check(boost.Remaining>5.9f&&boost.SpeedMultiplier==2f&&guestVfx.IsVisible,"Recollection refreshes duration without stacking or restarting the effect");
        while(boost.Remaining>0f||remoteBoost.Remaining>0f)yield return null;
        Check(boost.SpeedMultiplier==1f&&remoteBoost.SpeedMultiplier==1f&&remoteBoost.JumpHeightMultiplier==1f,"Server and remote owner restore normal movement at expiry");
        Check(orb==null||!orb.IsSpawned,"Collected orb despawns");
        while(hostVfx.IsVisible||guestVfx.IsVisible||lateVfx.IsVisible)yield return null;
        Check(!hostVfx.IsVisible&&!guestVfx.IsVisible&&!lateVfx.IsVisible,"Expiry clears lightning on host, owner and late observer");
        boost.GrantServer();while(!guestVfx.IsVisible)yield return null;
        player.GetComponent<PlayerHealth>().ApplyDamageServer(10000f,Vector3.zero,0f);
        while(guestVfx.IsVisible||lateVfx.IsVisible||hostVfx.IsVisible)yield return null;
        Check(!player.GetComponent<PlayerHealth>().IsAlive,"Death immediately clears the active lightning on every replica");
        host.ServerManager.Despawn(player);yield return null;yield return null;
        Check(guestVfx==null||!guestVfx.IsVisible,"Despawn leaves no orphaned effect");
        File.AppendAllText(Report,"ALL NETWORK CHECKS PASSED\n");
    }
}
