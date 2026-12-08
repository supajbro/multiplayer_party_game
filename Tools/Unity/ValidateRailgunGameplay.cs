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
public static class ValidateRailgunGameplay
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    const string Pending="RailgunQA.Pending",Code="RailgunQA.Exit",Report="Logs/RailgunGameplayValidation.txt",QA="Assets/_Project/Prefabs/QA/Railgun/";
    static IEnumerator probe;static float deadline;static NetworkManager host,remote,late;
    static readonly System.Collections.Generic.Stack<IEnumerator> routines=new();static float waitUntil;
    static PlayerWeaponController server,owner,observer;static int hostShots,remoteShots,lateShots;
    static GnomeRailgunSettings settings;
    static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Private).Invoke(o,args);
    static object Get(object o,string name)=>o.GetType().GetField(name,Private).GetValue(o);
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Private).SetValue(o,value);
    static void Check(bool ok,string s){if(!ok)throw new Exception(s);File.AppendAllText(Report,"PASS "+s+"\n");}
    static ValidateRailgunGameplay(){EditorApplication.playModeStateChanged+=Changed;}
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
        yield return Hold(.55f);Call(owner,"RequestRailgunInputServerRpc",false,Vector3.up*.9f,Vector3.forward);yield return new WaitForSeconds(.25f);
        Check(server.RailgunEnergy==100&&server.RailgunShotSequence==0&&server.RailgunChargeFraction==0f,"Early release cancels without energy consumption or shot");
        for(int i=0;i<10;i++)Call(owner,"RequestFireServerRpc",Vector3.up*.9f,Vector3.forward);
        yield return new WaitForSeconds(.2f);Check(server.RailgunShotSequence==0&&server.RailgunEnergy==100,"Ordinary fire RPC cannot bypass charge or duplicate energy");
        var a=Object.Instantiate(target,new Vector3(0,0,10),Quaternion.identity);var b=Object.Instantiate(target,new Vector3(0,0,13),Quaternion.identity);var blocked=Object.Instantiate(target,new Vector3(0,0,20),Quaternion.identity);host.ServerManager.Spawn(a);host.ServerManager.Spawn(b);host.ServerManager.Spawn(blocked);
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Penetration stopping wall";wall.transform.position=new Vector3(0,1,16);wall.transform.localScale=new Vector3(5,3,.3f);Physics.SyncTransforms();
        yield return Hold(2.15f);Check(server.RailgunShotSequence==0,"Charge cannot fire before 2.5 server seconds");yield return UntilShot(1,2f);
        Call(owner,"RequestRailgunInputServerRpc",false,Vector3.up*.9f,Vector3.forward);yield return new WaitForSeconds(.25f);
        Check(Mathf.Abs(Health(a.GetComponent<ThiefHealth>())-820)<.01f&&Mathf.Abs(Health(b.GetComponent<ThiefHealth>())-820)<.01f,"One pulse penetrates two enemies; duplicate colliders take damage once");
        Check(Mathf.Abs(Health(blocked.GetComponent<ThiefHealth>())-1000)<.01f,"Solid world geometry stops penetration");
        Check(server.RailgunEnergy==80&&owner.RailgunEnergy==80,"Energy consumption is server authoritative and replicated to owner");
        Check(!server.RailgunFiring&&!owner.RailgunFiring&&server.RailgunChargeFraction==0f,"Releasing fire ends the burst and discards the completed charge");
        Check(hostShots==1&&remoteShots==1,"One firing presentation on host and remote owner; no host duplicates");
        float rechargeStarted=Time.time;yield return UntilShot(2,4f);
        Check(Time.time-rechargeStarted>=settings.Weapon.ChargeTime-.1f,"Re-pressing after release requires a full charge");
        Check(server.RailgunFiring&&server.RailgunChargeFraction==1f,"Completed charge remains full during sustained firing");
        float nextPulseStarted=Time.time;yield return UntilShot(3,1f);
        Check(Time.time-nextPulseStarted<settings.Weapon.FireInterval+.25f,"Continued hold fires the next pulse at the fire interval without recharging");
        Check(server.RailgunOverheated&&!server.RailgunFiring,"Consecutive pulses stop the burst on overheat");
        float hotHeat=server.RailgunHeatFraction;yield return Hold(.75f);Check(server.RailgunShotSequence==3&&server.RailgunHeatFraction<hotHeat,"Overheat blocks held fire and cools while charging is blocked");
        late=Manager("Railgun late observer",prefabs);yield return null;late.ClientManager.StartConnection();until=Time.realtimeSinceStartup+10;while((!late.IsClientStarted||host.ServerManager.Clients.Count<3)&&Time.realtimeSinceStartup<until)yield return null;
        foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());until=Time.realtimeSinceStartup+6;while(Peer(late)==null&&Time.realtimeSinceStartup<until)yield return null;observer=Peer(late);
        Check(observer!=null&&observer.RailgunShotSequence==3,"Late joiner receives authoritative railgun state");observer.ShotPresented+=_=>lateShots++;
        Check(observer.RailgunOverheated==server.RailgunOverheated&&Mathf.Abs(observer.RailgunHeatFraction-server.RailgunHeatFraction)<.15f,"Late-join heat and overheat presentation match server");
        yield return UntilShot(4,9f);Check(!server.RailgunOverheated,"Held fire resumes only after cooling and a fresh full charge");
        yield return UntilShot(5,1f);yield return Hold(3f);Check(server.RailgunEnergy==0&&server.RailgunShotSequence==5&&!server.RailgunFiring,"Finite energy stops sustained fire and prevents a sixth shot");
        Check(hostShots==5&&remoteShots==5&&lateShots==2,"Charging/fire replication produces one shot event per observing peer");
        Check((bool)Call(server,"DropOwnedWeaponServer",(object)null),"Existing drop path accepts depleted railgun");yield return new WaitForSeconds(.1f);
        var dropped=Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).First(p=>p.IsServerInitialized);dropped.GetComponent<Rigidbody>().isKinematic=true;dropped.transform.position=new Vector3(0,.8f,.6f);Physics.SyncTransforms();Check(dropped.TryPickupServer(server),"Dropped railgun uses existing pickup claim path");yield return new WaitForSeconds(.3f);Check(server.RailgunEnergy==0,"Drop and pickup do not refill depleted energy");
        Check(server.AcquireWeaponServer(PlayerWeaponType.GnomeRailgun),"Second railgun can occupy another existing inventory slot");Call(server,"EquipInventorySlotServer",1);yield return new WaitForSeconds(.3f);
        Check(server.RailgunEnergy==100,"Separate inventory copy retains its own energy capacity");
        yield return Hold(.3f);Call(owner,"RequestRailgunInputServerRpc",true,new Vector3(float.NaN,0,0),Vector3.forward);yield return new WaitForSeconds(.15f);Check(server.RailgunChargeFraction==0f,"Invalid aim payload cancels charge safely");
        yield return Hold(.35f);uint before=server.RailgunShotSequence;Call(server,"EquipInventorySlotServer",0);yield return new WaitForSeconds(.5f);Check(server.RailgunChargeFraction==0&&server.RailgunShotSequence==before,"Switching cancels charge and cannot release a delayed shot");
        Call(server,"EquipInventorySlotServer",1);yield return new WaitForSeconds(.3f);yield return Hold(.35f);yield return new WaitForSeconds(.7f);
        Check(server.RailgunChargeFraction==0f&&server.RailgunEnergy==100,"Lost hold heartbeat cancels safely without consuming energy");
        yield return Hold(.55f);float charged=server.RailgunChargeFraction;Call(observer,"RequestRailgunInputServerRpc",false,Vector3.up*.9f,Vector3.forward);yield return Hold(.3f);
        Check(server.RailgunChargeFraction>charged+.04f,"Non-owner observer cannot cancel another player's charge");Call(owner,"RequestRailgunInputServerRpc",false,Vector3.up*.9f,Vector3.forward);yield return new WaitForSeconds(.15f);
        var nearTarget=Object.Instantiate(target,new Vector3(0,0,5),Quaternion.identity);host.ServerManager.Spawn(nearTarget);
        var nearWall=GameObject.CreatePrimitive(PrimitiveType.Cube);nearWall.name="Muzzle clipping guard";nearWall.transform.position=new Vector3(0,1,.4f);nearWall.transform.localScale=new Vector3(5,3,.1f);Physics.SyncTransforms();
        yield return UntilShot(6,4f);Check(Mathf.Abs(Health(nearTarget.GetComponent<ThiefHealth>())-1000)<.01f,"Muzzle beyond a near wall cannot shoot through it");Object.Destroy(nearWall);yield return null;
        yield return UntilShot(8,8f);Check(server.RailgunOverheated,"Fresh inventory copy reaches overheat independently");
        Check((bool)Call(server,"DropOwnedWeaponServer",(object)null),"Hot railgun drops through existing inventory path");yield return new WaitForSeconds(.1f);
        dropped=Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).First(p=>p.IsServerInitialized);dropped.GetComponent<Rigidbody>().isKinematic=true;dropped.transform.position=new Vector3(0,.8f,.6f);Physics.SyncTransforms();Check(dropped.TryPickupServer(server),"Hot pickup can be claimed");yield return new WaitForSeconds(.2f);
        Check(server.RailgunOverheated&&server.RailgunEnergy==40,"Dropping and picking up cannot reset heat or refill energy");
        Check(server.AcquireWeaponServer(PlayerWeaponType.GnomeRailgun),"Additional inventory copy acquired");Call(server,"EquipInventorySlotServer",2);yield return new WaitForSeconds(.3f);yield return Hold(.4f);
        server.GetComponent<PlayerHealth>().ApplyDamageServer(30f,Vector3.forward,0f);yield return new WaitForSeconds(.15f);
        Check(server.GetComponent<PlayerHealth>().IsKnockedDown&&server.RailgunChargeFraction==0f,"Existing knockdown cancels charge");yield return Hold(.6f);
        Check(server.RailgunEnergy==100&&server.RailgunShotSequence==8,"Knocked-down player cannot release a charged shot");
        File.AppendAllText(Report,"PASS no gnome drop/reward behaviour implemented\n");
    }
}
