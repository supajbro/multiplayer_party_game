using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateRailgunBeam
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    const string Pending="RailgunBeamQA.Pending",Code="RailgunBeamQA.Exit",Report="Logs/RailgunBeamValidation.txt",QA="Assets/_Project/Prefabs/QA/Railgun/";
    static IEnumerator probe;static float deadline;static NetworkManager host,remote,late;
    static readonly System.Collections.Generic.Stack<IEnumerator> routines=new();static float waitUntil;
    static PlayerWeaponController server,owner,observer;static int hostShots,remoteShots,lateShots;
    static GnomeRailgunSettings settings;
    static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Private).Invoke(o,args);
    static object Get(object o,string name)=>o.GetType().GetField(name,Private).GetValue(o);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Private).SetValue(o,value);
    static void Check(bool ok,string s){if(!ok)throw new Exception(s);File.AppendAllText(Report,"PASS "+s+"\n");}
    static ValidateRailgunBeam(){EditorApplication.playModeStateChanged+=Changed;}
    public static void Run()
    {
        File.WriteAllText(Report,"Railgun authoritative controller / host + remote owner + late observer\n");
        settings=AssetDatabase.LoadAssetAtPath<GnomeRailgunSettings>(AuthorRailgunGameplay.Settings);
        Check(settings&&settings.EquippedPrefab&&settings.PickupPrefab&&settings.PulsePrefab,"Saved configuration, model, pickup and VFX references");
        Check(Mathf.Abs(settings.Weapon.ChargeTime-2.5f)<.001f,"Configured default charge time is 2.5 seconds");
        Check(settings.EquippedPrefab.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="MuzzleSocket"),"Existing Variant 1 muzzle retained");
        Check(settings.PickupPrefab.GetComponent<WeaponPickup>()&&settings.PickupPrefab.GetComponent<NetworkObject>(),"Existing pickup and network architecture");
        Check(settings.EquippedPrefab.GetComponentsInChildren<RailgunVisual>(true).Length==1,"One saved charging presenter; no runtime hierarchy builder");
        Check(settings.Weapon.ReticleSettings!=null&&settings.SlotIcon!=null,"Existing reticle and hotbar have saved railgun assets");
        var entries=(string[])typeof(CouchGuys.Networking.PlayerDebugMenu).GetField("SpawnNames",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);Check(entries.Last()=="Gnome Railgun","Debug menu includes Gnome Railgun");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);AssetDatabase.DisallowAutoRefresh();SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){EditorApplication.LockReloadAssemblies();probe=Probe();routines.Clear();routines.Push(probe);waitUntil=0;deadline=Time.realtimeSinceStartup+150;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Pending,false);EditorApplication.Exit(SessionState.GetInt(Code,1));}
    }
    static void Tick()
    {
        try
        {
            if(host)foreach(var obj in Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
                if(obj.IsSpawned&&obj.NetworkManager!=host)foreach(var c in obj.GetComponentsInChildren<Collider>())c.enabled=false;
            if(Time.realtimeSinceStartup>deadline)throw new Exception("Railgun loopback probe timed out");
            if(Time.time<waitUntil)return;
            while(routines.Count>0)
            {
                var current=routines.Peek();if(!current.MoveNext()){routines.Pop();continue;}
                if(current.Current is IEnumerator child){routines.Push(child);continue;}
                if(current.Current is WaitForSeconds pause)waitUntil=Time.time+(float)typeof(WaitForSeconds).GetField("m_Seconds",Private).GetValue(pause);
                return;
            }
            Finish(0);
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL "+e+"\n");Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code)
    {EditorApplication.update-=Tick;if(late)late.ClientManager.StopConnection();if(remote)remote.ClientManager.StopConnection();if(host){host.ClientManager.StopConnection();host.ServerManager.StopConnection(false);}SessionState.SetInt(Code,code);AssetDatabase.AllowAutoRefresh();EditorApplication.UnlockReloadAssemblies();EditorApplication.ExitPlaymode();}
    static NetworkManager Manager(string name,PrefabObjects prefabs)
    {
        var go=new GameObject(name);go.SetActive(false);var nm=go.AddComponent<NetworkManager>();Set(nm,"_persistence",NetworkManager.PersistenceType.AllowMultiple);Set(nm,"_dontDestroyOnLoad",false);nm.SpawnablePrefabs=prefabs;go.SetActive(true);nm.TransportManager.Transport.SetPort(7869);return nm;
    }
    static PlayerWeaponController Peer(NetworkManager manager)=>Object.FindObjectsByType<PlayerWeaponController>(FindObjectsSortMode.None).FirstOrDefault(w=>w.IsSpawned&&w.NetworkManager==manager);
    static IEnumerator Hold(float seconds)
    {float until=Time.realtimeSinceStartup+seconds,next=0;while(Time.realtimeSinceStartup<until){if(Time.realtimeSinceStartup>=next){Call(owner,"RequestRailgunInputServerRpc",true,Vector3.up*.9f,Vector3.forward);next=Time.realtimeSinceStartup+.075f;}yield return null;}}
    static IEnumerator UntilShot(uint sequence,float timeout)
    {float until=Time.realtimeSinceStartup+timeout;while(server.RailgunShotSequence<sequence&&Time.realtimeSinceStartup<until){yield return Hold(.1f);}Check(server.RailgunShotSequence==sequence,"Server committed expected shot sequence "+sequence);}
    static float Health(ThiefHealth t)=>t.CurrentHealth;
    static IEnumerator Probe()
    {
        Application.runInBackground=true;settings=AssetDatabase.LoadAssetAtPath<GnomeRailgunSettings>(AuthorRailgunGameplay.Settings);
        var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.name="QA Ground";ground.transform.position=new Vector3(0,-.1f,10);ground.transform.localScale=new Vector3(30,.2f,40);
        new GameObject("QA audio listener").AddComponent<AudioListener>();
        var caster=AssetDatabase.LoadAssetAtPath<NetworkObject>(QA+"Caster.prefab");var target=AssetDatabase.LoadAssetAtPath<NetworkObject>(QA+"Target.prefab");
        var prefabs=ScriptableObject.CreateInstance<SinglePrefabObjects>();foreach(var p in new[]{caster,target,settings.PickupPrefab.GetComponent<NetworkObject>()})prefabs.AddObject(p,false,false);
        host=Manager("Railgun host",prefabs);yield return null;host.ServerManager.StartConnection();host.ClientManager.StartConnection();
        float until=Time.realtimeSinceStartup+15;while((!host.IsClientStarted||host.ServerManager.Clients.Count<1)&&Time.realtimeSinceStartup<until)yield return null;
        Check(host.IsServerStarted&&host.IsClientStarted,"Loopback host started");foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());
        remote=Manager("Railgun remote owner",prefabs);yield return null;remote.ClientManager.StartConnection();until=Time.realtimeSinceStartup+15;while((!remote.IsClientStarted||host.ServerManager.Clients.Count<2)&&Time.realtimeSinceStartup<until)yield return null;
        Check(remote.IsClientStarted&&host.ServerManager.Clients.Count==2,"Remote owner connected");foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());
        var go=Object.Instantiate(caster);host.ServerManager.Spawn(go,host.ServerManager.Clients.Values.OrderBy(c=>c.ClientId).Last());server=go.GetComponent<PlayerWeaponController>();
        until=Time.realtimeSinceStartup+8;while(Peer(remote)==null&&Time.realtimeSinceStartup<until)yield return null;owner=Peer(remote);Check(owner!=null&&owner.IsOwner,"Remote owns authoritative player controller");
        server.ShotPresented+=_=>hostShots++;owner.ShotPresented+=_=>remoteShots++;
        Check(server.AcquireWeaponServer(PlayerWeaponType.GnomeRailgun),"Railgun acquired through existing inventory");
        yield return Hold(2f);
        Check(!server.RailgunFiring && server.RailgunEnergy == 100,"Charge does not consume energy or fire early");
        yield return UntilShot(1,2f);
        yield return Hold(.65f);
        Check(server.RailgunFiring && server.RailgunShotSequence == 1,"Beam stays active without repeated shot events");
        Check(server.RailgunEnergy < 100 && server.RailgunEnergy > 75,"Energy drains gradually during beam");
        Check(hostShots == 1 && remoteShots == 1,"Only one firing animation/audio event per beam on host and remote");
        Check(Peer(host).GetComponentsInChildren<RailgunPulse>().Length == 1,"Observer maintains one saved beam instance");
        Call(owner,"RequestRailgunInputServerRpc",false,Vector3.up*.9f,Vector3.forward);
        yield return new WaitForSeconds(.15f);
        Check(!server.RailgunFiring && !owner.RailgunFiring,"Release stops beam on server and owner");
        Check(Peer(host).GetComponentsInChildren<RailgunPulse>().Length == 0,"Release removes beam visual");
        int remaining=server.RailgunEnergy;
        yield return Hold(.5f);
        Check(!server.RailgunFiring && server.RailgunEnergy == remaining,"Restart requires a new full charge");
        yield return UntilShot(2,3f);
        yield return Hold(3f);
        Check(server.RailgunOverheated && !server.RailgunFiring,"Continuous heat stops beam at maximum heat");
        Check(hostShots == 2 && remoteShots == 2,"No repeated firing presentation while sustained");
        Call(owner,"RequestRailgunInputServerRpc",false,Vector3.up*.9f,Vector3.forward);
        Check(server.AcquireWeaponServer(PlayerWeaponType.GnomeRailgun,1),"Low-energy railgun acquired");
        Call(server,"EquipInventorySlotServer",1);
        yield return new WaitForSeconds(.3f);
        yield return UntilShot(3,4f);
        yield return Hold(.3f);
        Check(server.RailgunEnergy == 0 && !server.RailgunFiring,"Beam consumes final partial energy and stops at zero");
    }
}
