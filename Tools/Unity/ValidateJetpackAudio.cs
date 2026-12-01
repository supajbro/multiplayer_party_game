// Offline validation only: copy into the isolated Unity project's Assets/Editor.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Object.Synchronizing;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateJetpackAudio
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static IEnumerator probe;
    static double deadline;
    static double resumeAt;
    static string Results => Path.GetFullPath("../../Tools/JetpackAudioValidation.txt");
    static ValidateJetpackAudio()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("JetpackAudio.Validate",false))return;
            SessionState.SetBool("JetpackAudio.Validate",false);
            probe=Probe(); deadline=EditorApplication.timeSinceStartup+65;
            EditorApplication.update+=Tick;
        };
    }
    public static void Run()
    {
        File.WriteAllText(Results,"Jetpack audio headless validation\n");
        SessionState.SetBool("JetpackAudio.Validate",true);
        EditorApplication.EnterPlaymode();
    }
    static void Check(bool value,string text)
    {
        if(!value)throw new Exception(text);
        File.AppendAllText(Results,"PASS: "+text+"\n");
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
        catch(Exception ex)
        {
            File.AppendAllText(Results,"FAIL: "+ex+"\n");Debug.LogException(ex);EditorApplication.update-=Tick;EditorApplication.Exit(1);
        }
    }
    static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,Private).Invoke(target,args);
    static void Set(object target,string name,object value)=>target.GetType().GetField(name,Private).SetValue(target,value);
    static AudioSource Voice(PlayerWeaponController player)=>(AudioSource)typeof(PlayerWeaponController).GetField("m_jetpackAudio",Private).GetValue(player);
    static void ActivateForAudioProbe(PlayerWeaponController player)
    {
        // Exercise repeat presentation transitions independently of input/grounding/cooldown rules.
        ((SyncVar<float>)typeof(PlayerWeaponController).GetField("m_jetpackFlightRemaining",Private).GetValue(player)).Value=.7f;
        ((SyncVar<bool>)typeof(PlayerWeaponController).GetField("m_jetpackActive",Private).GetValue(player)).Value=true;
    }
    static IEnumerator Probe()
    {
        Application.runInBackground=true;
        var settings=Resources.Load<JetpackSettings>(JetpackSettings.ResourcesPath);
        Check(settings!=null && settings.FlightAudioPrefab!=null,"Settings reference a saved audio prefab");
        var saved=settings.FlightAudioPrefab;
        Check(saved.clip!=null && saved.clip.name=="sfxmint-jetpack-04","Requested sound is assigned");
        Check(saved.loop && !saved.playOnAwake && saved.spatialBlend==1f && saved.dopplerLevel==0f,"Voice loops in 3D and stays silent until activated");
        foreach(var old in Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))Object.DestroyImmediate(old.gameObject);
        var bootstrap=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath("64e03b333ee845f5bff4d89fa9a228c4")));
        var network=bootstrap.GetComponentInChildren<NetworkManager>();
        Object.DestroyImmediate(network.GetComponent<CouchGuys.Networking.NeighbourhoodPlayerSpawner>());
        yield return null;
        network.TransportManager.Transport.SetPort(17849);network.TransportManager.Transport.SetMaximumClients(4);
        network.ServerManager.StartConnection();network.ClientManager.StartConnection();
        float until=Time.realtimeSinceStartup+15;
        while((!network.IsClientStarted || network.ServerManager.Clients.Count==0)&&Time.realtimeSinceStartup<until)yield return null;
        Check(network.IsClientStarted,"FishNet host initialized");
        var owner=network.ServerManager.Clients.Values.First();network.SceneManager.AddConnectionToScene(owner,SceneManager.GetActiveScene());
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
        var obj=Object.Instantiate(prefab,new Vector3(20000,100,20000),Quaternion.identity);
        network.ServerManager.Spawn(obj,owner);
        var player=obj.GetComponent<PlayerWeaponController>();obj.GetComponent<ThirdPersonPlayerController>().enabled=false;
        until=Time.realtimeSinceStartup+8;
        while(!player.IsClientInitialized&&Time.realtimeSinceStartup<until)yield return null;
        Check(player.IsOwner && player.IsServerInitialized,"Networked jetpack player initialized");
        var tuning=Object.Instantiate(settings);Set(tuning,"m_flightSeconds",.7f);Set(tuning,"m_cooldownSeconds",.1f);Set(tuning,"m_totalUsageSeconds",5f);Set(player,"m_jetpackSettings",tuning);
        Check(player.AcquireJetpackServer(),"Jetpack acquired");yield return null;
        Check(Voice(player)==null,"Idle inventory does not allocate or play a voice");
        player.TryActivateJetpackInAir();until=Time.realtimeSinceStartup+2;
        while((Voice(player)==null || !Voice(player).isPlaying)&&Time.realtimeSinceStartup<until)yield return null;
        var voice=Voice(player);
        Check(player.JetpackActive && voice!=null && voice.isPlaying,"Active flight starts requested sound");
        Check(voice.clip==saved.clip && voice.loop && voice.transform.IsChildOf(obj.transform),"Loop follows player mount");
        yield return new WaitForSeconds(.1f);
        Check(Voice(player)==voice && voice.isPlaying,"Active updates reuse the same playing voice");
        until=Time.realtimeSinceStartup+2;
        while(player.JetpackActive&&Time.realtimeSinceStartup<until)yield return null;
        yield return null;Check(!voice.isPlaying,"Flight expiry stops sound");
        yield return new WaitForSeconds(.2f);ActivateForAudioProbe(player);until=Time.realtimeSinceStartup+2;
        while((!player.JetpackActive || !voice.isPlaying)&&Time.realtimeSinceStartup<until)yield return null;
        Check(player.JetpackActive && Voice(player)==voice && voice.isPlaying,"Next activation reuses and restarts the loop: active="+player.JetpackActive+", canFly="+player.CanFlyWithJetpack+", grounded="+obj.GetComponent<ThirdPersonPlayerController>().IsGrounded+", cooldown="+player.JetpackCooldownSeconds+", fuel="+player.JetpackFuelSeconds+", client="+player.IsClientInitialized+", voice="+voice.isPlaying+", same="+(Voice(player)==voice));
        Call(player,"ReleaseJetpackServer",obj.transform.position+Vector3.right,Quaternion.identity,Vector3.zero,null,false);
        yield return null;yield return null;
        Check(!player.HasJetpack && !voice.isPlaying,"Dropping an active jetpack stops sound");
        Check(player.AcquireJetpackServer(),"Jetpack reacquired for teardown check");
        ActivateForAudioProbe(player);until=Time.realtimeSinceStartup+2;
        while(!voice.isPlaying&&Time.realtimeSinceStartup<until)yield return null;
        Check(voice.isPlaying,"Sound playing before disable");
        player.enabled=false;Check(!voice.isPlaying,"Component disable immediately stops loop");
        player.enabled=true;yield return new WaitForSeconds(.2f);ActivateForAudioProbe(player);until=Time.realtimeSinceStartup+2;
        while(!voice.isPlaying&&Time.realtimeSinceStartup<until)yield return null;
        Check(voice.isPlaying,"Sound playing before client teardown");
        player.OnStopClient();Check(!voice.isPlaying,"Client teardown immediately stops loop");
        network.ServerManager.Despawn(obj);yield return null;
        Check(voice==null || !voice.isPlaying,"Despawn leaves no playing loop");
    }
}
