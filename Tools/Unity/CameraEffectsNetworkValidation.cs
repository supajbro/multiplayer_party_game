using System;
using System.Collections;
using System.IO;
using CouchGuys.Feedback;
using CouchGuys.Networking;
using CouchGuys.Player;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.UI;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class CameraEffectsValidation
{
    static NetworkManager Host,Guest;
    static IEnumerator Probe;
    static double Deadline;
    public static void Network()
    {
        Setup();
        EditorSettings.enterPlayModeOptionsEnabled=true;
        EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=NetworkState;
        EditorApplication.EnterPlaymode();
    }
    static void NetworkState(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        Deadline=EditorApplication.timeSinceStartup+60;
        Probe=NetworkProbe();EditorApplication.update+=NetworkTick;
    }
    static void NetworkTick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>Deadline)throw new Exception("Network probe timed out");
            if(!Probe.MoveNext()) NetworkFinish(0);
        }
        catch(Exception e){Results.Add("FAIL: "+e);Debug.LogException(e);NetworkFinish(1);}
    }
    static void NetworkFinish(int code)
    {
        EditorApplication.update-=NetworkTick;
        File.WriteAllLines(Path.Combine(Output,"NetworkValidation.txt"),Results);
        Guest?.ClientManager.StopConnection();Host?.ClientManager.StopConnection();Host?.ServerManager.StopConnection(true);
        EditorApplication.Exit(code);
    }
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
        registry.AddObject(AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Players/Player.prefab"));manager.SpawnablePrefabs=registry;
        var transport=root.GetComponent<FishNet.Transporting.Tugboat.Tugboat>();data=new SerializedObject(transport);
        data.FindProperty("_maximumClients").intValue=3;data.FindProperty("_port").intValue=22587;data.ApplyModifiedPropertiesWithoutUndo();
        parent.SetActive(true);return manager;
    }
    static IEnumerator NetworkProbe()
    {
        Time.timeScale=1;
        GameSettings.Preview(GameSettings.Defaults());
        Host=Manager("Camera host");Host.ServerManager.StartConnection();Host.ClientManager.StartConnection();
        Guest=Manager("Camera guest");Guest.ClientManager.StartConnection();
        while(Host.ServerManager.Clients.Count<2||!Guest.IsClientStarted||!Guest.ClientManager.Connection.IsValid)yield return null;
        var player=Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Players/Player.prefab"),new Vector3(0,2,0),Quaternion.identity);
        Host.ServerManager.Spawn(player,Host.ServerManager.Clients[Guest.ClientManager.Connection.ClientId]);
        while(!Guest.ClientManager.Objects.Spawned.ContainsKey(player.ObjectId))yield return null;
        var remote=Guest.ClientManager.Objects.Spawned[player.ObjectId];
        player.GetComponent<ThirdPersonPlayerController>().enabled=false;remote.GetComponent<ThirdPersonPlayerController>().enabled=false;
        var hostFeel=player.GetComponent<PlayerGameFeel>();var ownerFeel=remote.GetComponent<PlayerGameFeel>();
        var camera=Get<Camera>(ownerFeel,"m_camera");
        Check(remote.IsOwner && !player.IsOwner && camera.enabled,"Real remote owner alone has the gameplay camera");
        Call(hostFeel,"ResetMotion");Call(ownerFeel,"ResetMotion");
        var weapon=new WeaponDefinition();
        hostFeel.WeaponShot(weapon);ownerFeel.WeaponShot(weapon);
        Check(Get<Vector3>(ownerFeel,"m_angleVelocity").sqrMagnitude>0 && Get<Vector3>(hostFeel,"m_angleVelocity")==Vector3.zero,"Weapon impulse applies only to the owning replica");
        yield return null;
        Check(Get<Transform>(ownerFeel,"m_cameraMotion").localPosition.magnitude>0,"Owner camera animates through runtime LateUpdate");
        Call(ownerFeel,"ResetMotion");
        player.GetComponent<PlayerHealth>().ApplyDamageServer(5,Vector3.right,0);
        while(Get<Vector3>(ownerFeel,"m_angleVelocity").sqrMagnitude<.0001f)yield return null;
        Check(Get<Vector3>(hostFeel,"m_angleVelocity")==Vector3.zero,"Server damage TargetRpc animates only the remote owner");
        Call(ownerFeel,"ResetMotion");
        PlayerGameFeel.CouchImpact(remote.transform.position,1);
        float first=Get<float>(ownerFeel,"m_liftVelocity");PlayerGameFeel.CouchImpact(remote.transform.position,1);
        Check(first<0 && Get<float>(ownerFeel,"m_liftVelocity")==first,"Nearby couch impact is felt once within cooldown");
        Call(ownerFeel,"ResetMotion");
        PlayerGameFeel.Explosion(remote.transform.position+Vector3.right*1000,5);
        Check(Get<Vector3>(ownerFeel,"m_bumpVelocity")==Vector3.zero,"Distant explosions do not move local camera");
        PlayerGameFeel.Explosion(remote.transform.position+Vector3.right*2,5);
        Check(Get<Vector3>(ownerFeel,"m_bumpVelocity").sqrMagnitude>0,"Nearby explosion generates directional local impulse");
        PlayerGameFeel.DeliverySuccess(remote.transform.position);
        Check(Get<float>(ownerFeel,"m_deliveryAge")==0,"Nearby accepted delivery starts celebration");
        Call(ownerFeel,"RemoveFov"); Set(ownerFeel,"m_driveIntensity",1f); Call(ownerFeel,"LateUpdate");
        Check(Mathf.Abs(camera.fieldOfView-69)<.01f,"Full driving intensity adds four degrees through runtime camera controller");
        Call(ownerFeel,"RemoveFov");
        var draft=GameSettings.Current.Copy();draft[SettingKey.CameraShake]=0;draft[SettingKey.DynamicFov]=0;GameSettings.Preview(draft);
        yield return null;
        Check(Get<Transform>(ownerFeel,"m_cameraMotion").localPosition==Vector3.zero,"Shake slider zero suppresses runtime camera motion");
        Check(Mathf.Abs(camera.fieldOfView-65)<.01f,"Dynamic FOV off preserves saved camera FOV");
        draft[SettingKey.CameraShake]=1;draft[SettingKey.DynamicFov]=1;draft[SettingKey.ReducedMotion]=1;GameSettings.Preview(draft);
        PlayerGameFeel.Explosion(remote.transform.position,5);yield return null;
        Check(Get<Transform>(ownerFeel,"m_cameraMotion").localPosition==Vector3.zero,"Reduced motion overrides enabled effect preferences");
        draft[SettingKey.ReducedMotion]=0;GameSettings.Preview(draft);
        ownerFeel.ResetTraversal();
        Check(Get<Vector3>(ownerFeel,"m_bumpVelocity")==Vector3.zero && Get<float>(ownerFeel,"m_deliveryAge")>1,"Traversal reset clears pending impacts and celebration");
        ownerFeel.WeaponShot(weapon);yield return null;
        Check(Get<Transform>(ownerFeel,"m_cameraMotion").localPosition.magnitude>0,"Re-enabling comfort preferences restores fresh feedback");
        Host.ServerManager.Despawn(player);
        while(remote!=null && remote.IsSpawned)yield return null;
        yield return null;yield return null;
        Check(ownerFeel==null || !ownerFeel.isActiveAndEnabled &&
            Get<Transform>(ownerFeel,"m_cameraMotion").localPosition==Vector3.zero,
            "Despawn disables pooled camera feedback and clears cosmetic offsets");
    }
}
