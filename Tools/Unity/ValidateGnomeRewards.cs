using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateGnomeRewards
{
    const string Pending="GnomeReward.Pending",Exit="GnomeReward.Exit",Report="Logs/GnomeRewardsValidation.txt";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static IEnumerator probe;static float deadline;static NetworkManager host,remote,late,afterDeath;
    static GardenGnomeSettings settings;static NeighbourhoodGenerator generator;static NavMeshDataInstance nav;static Scene rewardScene;
    static void Set(object o,string name,object value)=>o.GetType().GetField(name,Private).SetValue(o,value);
    static void Prop(object o,string name,object value)=>o.GetType().GetProperty(name).SetValue(o,value);
    static object Call(object o,string name,params object[] values)=>o.GetType().GetMethod(name,Private).Invoke(o,values);
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);File.AppendAllText(Report,"PASS "+message+"\n");}
    static ValidateGnomeRewards(){EditorApplication.playModeStateChanged+=Changed;}
    public static void Run()
    {
        File.WriteAllText(Report,"Gnome shatter outcome: authoritative railgun pickup or existing angry swarm\n");
        try
        {
            settings=AssetDatabase.LoadAssetAtPath<GardenGnomeSettings>("Assets/_Project/Resources/GardenGnomeSettings.asset");
            Check(settings&&Mathf.Approximately(settings.RailgunDropChance,.05f),"Serialized default railgun chance is 5%");
            Check(AssetDatabase.LoadAssetAtPath<GnomeRailgunSettings>("Assets/_Project/Resources/Weapons/GnomeRailgun.asset").PickupPrefab!=null,"Existing saved railgun pickup resolves");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);AssetDatabase.DisallowAutoRefresh();SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){EditorApplication.LockReloadAssemblies();probe=Probe();deadline=Time.realtimeSinceStartup+100;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Pending,false);EditorApplication.Exit(SessionState.GetInt(Exit,1));}
    }
    static void Tick()
    {
        try
        {
            if(host)foreach(var o in Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))if(o.IsSpawned&&o.NetworkManager!=host)foreach(var c in o.GetComponentsInChildren<Collider>())c.enabled=false;
            if(Time.realtimeSinceStartup>deadline)throw new Exception("Reward probe timed out");
            if(!probe.MoveNext())Finish(0);
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL "+e+"\n");Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code)
    {
        EditorApplication.update-=Tick;if(generator)Call(generator,"ClearAngryGnomes");
        if(afterDeath)afterDeath.ClientManager.StopConnection();if(late)late.ClientManager.StopConnection();if(remote)remote.ClientManager.StopConnection();if(host){host.ClientManager.StopConnection();host.ServerManager.StopConnection(false);}
        if(nav.valid)nav.Remove();SessionState.SetInt(Exit,code);AssetDatabase.AllowAutoRefresh();EditorApplication.UnlockReloadAssemblies();EditorApplication.ExitPlaymode();
    }
    static NetworkManager Manager(string name,PrefabObjects prefabs)
    {var go=new GameObject(name);go.SetActive(false);var m=go.AddComponent<NetworkManager>();Set(m,"_persistence",NetworkManager.PersistenceType.AllowMultiple);Set(m,"_dontDestroyOnLoad",false);m.SpawnablePrefabs=prefabs;go.SetActive(true);m.TransportManager.Transport.SetPort(7876);return m;}
    static WeaponPickup[] Pickups(NetworkManager m)=>Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).Where(p=>p.IsSpawned&&p.NetworkManager==m).ToArray();
    static GardenGnome[] Gnomes(NetworkManager m)=>Object.FindObjectsByType<GardenGnome>(FindObjectsSortMode.None).Where(p=>p.IsSpawned&&p.NetworkManager==m).ToArray();
    static int SwarmCount=>generator.SpawnedAngryGnomes.Count(g=>g&&g.IsSpawned);
    static GardenGnome Spawn(Vector3 position,bool additive=false,bool attach=true)
    {var g=Object.Instantiate(settings.Prefab,position,Quaternion.identity);Set(g,"m_settings",settings);if(attach)g.SetGenerator(generator);if(additive)SceneManager.MoveGameObjectToScene(g.gameObject,rewardScene);host.ServerManager.Spawn(g.SpawnObject);return g;}
    static int Seed(bool win)
    {for(int i=0;i<10000;i++){UnityEngine.Random.InitState(i);if((UnityEngine.Random.value<.05f)==win)return i;}throw new Exception("No seed found");}
    static IEnumerator Probe()
    {
        Application.runInBackground=true;new GameObject("QA listener").AddComponent<AudioListener>();
        settings=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GardenGnomeSettings>("Assets/_Project/Resources/GardenGnomeSettings.asset"));
        Set(settings,"m_railgunDropChance",-1f);Check(settings.RailgunDropChance==0,"Chance clamps below zero");Set(settings,"m_railgunDropChance",2f);Check(settings.RailgunDropChance==1,"Chance clamps above one");
        var angry=Object.Instantiate(AssetDatabase.LoadAssetAtPath<AngryGnomeSettings>("Assets/_Project/Resources/AngryGnomeSettings.asset"));Set(angry,"m_spawnCount",Vector2Int.one);Set(angry,"m_maximumActive",6);
        var railgun=AssetDatabase.LoadAssetAtPath<GnomeRailgunSettings>("Assets/_Project/Resources/Weapons/GnomeRailgun.asset");
        var caster=AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/QA/Railgun/Caster.prefab");
        var prefabs=ScriptableObject.CreateInstance<SinglePrefabObjects>();foreach(var p in new[]{settings.Prefab.SpawnObject,angry.Prefab.GetComponent<NetworkObject>(),railgun.PickupPrefab.GetComponent<NetworkObject>(),caster})prefabs.AddObject(p,false,false);
        host=Manager("Reward host",prefabs);yield return null;host.ServerManager.StartConnection();host.ClientManager.StartConnection();float until=Time.realtimeSinceStartup+15;
        while((!host.IsClientStarted||host.ServerManager.Clients.Count<1)&&Time.realtimeSinceStartup<until)yield return null;Check(host.IsServerStarted&&host.IsClientStarted,"Loopback host started");
        rewardScene=SceneManager.CreateScene("GnomeRewardAdditive");foreach(var c in host.ServerManager.Clients.Values){host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());host.SceneManager.AddConnectionToScene(c,rewardScene);}
        remote=Manager("Reward remote",prefabs);yield return null;remote.ClientManager.StartConnection();until=Time.realtimeSinceStartup+15;while((!remote.IsClientStarted||host.ServerManager.Clients.Count<2)&&Time.realtimeSinceStartup<until)yield return null;
        Check(remote.IsClientStarted,"Remote client connected");foreach(var c in host.ServerManager.Clients.Values){host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());host.SceneManager.AddConnectionToScene(c,rewardScene);}
        var owner=Object.Instantiate(caster).GetComponent<PlayerWeaponController>();host.ServerManager.Spawn(owner.NetworkObject,host.ServerManager.Clients.Values.First());yield return null;
        var root=new GameObject("Reward swarm fixture");generator=root.AddComponent<NeighbourhoodGenerator>();generator.enabled=false;Set(generator,"m_generateOnStart",false);Set(generator,"m_createDeliveryNpc",false);Set(generator,"m_gridWidth",2);Set(generator,"m_gridHeight",2);Set(generator,"m_blockWidth",1);Set(generator,"m_blockHeight",1);Set(generator,"m_roadTileSize",10f);Set(generator,"m_minimumLocalX",-2);Prop(generator,"IsGenerationReady",true);Prop(generator,"CurrentSeed",27412);Set(generator,"m_angryGnomeSettings",angry);
        var mesh=new Mesh();mesh.vertices=new[]{new Vector3(-80,0,-80),new Vector3(80,0,-80),new Vector3(-80,0,80),new Vector3(80,0,80)};mesh.triangles=new[]{0,2,1,1,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();var terrain=new GameObject("Terrain");var collider=terrain.AddComponent<MeshCollider>();collider.sharedMesh=mesh;terrain.AddComponent<GeneratedTerrainMesh>().Initialise(mesh,null);Set(generator,"m_generatedTerrainCollider",collider);
        var source=new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=mesh,transform=Matrix4x4.identity,area=0};nav=NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0),new System.Collections.Generic.List<NavMeshBuildSource>{source},new Bounds(Vector3.zero,new Vector3(160,10,160)),Vector3.zero,Quaternion.identity));Check(nav.valid,"Navigable terrain baked for existing swarm path");
        var border=new GameObject("SideForest").AddComponent<NeighbourhoodBorderGenerator>();border.transform.SetParent(root.transform);Prop(generator,"GeneratedBorder",border);Rect playable=(Rect)Call(generator,"CalculatePlayableLocalBounds");
        for(int i=0;i<10;i++){var tree=new GameObject("Forest_RewardTest_"+i);tree.transform.SetParent(border.transform);tree.transform.position=new Vector3(i%2==0?playable.xMax+4:playable.xMin-4,0,playable.yMin+playable.height*(i+1)/11f);}
        Physics.SyncTransforms();Set(settings,"m_railgunDropChance",0f);var normal=Spawn(new Vector3(0,0,2));normal.ApplyDamageServer(1,Vector3.forward,owner);normal.ApplyDamageServer(1,Vector3.forward,owner);
        Check(SwarmCount==1&&Pickups(host).Length==0,"Zero drop chance preserves one existing angry swarm, without a pickup or duplicate wave");
        Check(generator.SpawnedAngryGnomes.First(g=>g&&g.IsSpawned).Target==owner.NetworkObject,"Existing angry gnome targets the player who shattered it");Call(generator,"ClearAngryGnomes");yield return null;
        Set(settings,"m_railgunDropChance",1f);Vector3 at=new Vector3(1,0,2);var winner=Spawn(at,true);until=Time.realtimeSinceStartup+5;while(!Gnomes(remote).Any(g=>g.NetworkObject.ObjectId==winner.NetworkObject.ObjectId)&&Time.realtimeSinceStartup<until)yield return null;
        var clientCopy=Gnomes(remote).First(g=>g.NetworkObject.ObjectId==winner.NetworkObject.ObjectId);clientCopy.ApplyDamageServer(1,Vector3.forward);Check(!winner.IsBroken&&Pickups(host).Length==0,"Client-side damage cannot roll a reward");
        winner.ApplyImpactServer(settings.MinimumImpactSpeed+1,Vector3.forward,owner);winner.ApplyDamageServer(1,Vector3.forward,owner);
        Check(Pickups(host).Length==1&&SwarmCount==0,"Guaranteed reward produces exactly one railgun instead of a swarm");var drop=Pickups(host).Single();
        Check(Vector3.Distance(drop.transform.position,at+Vector3.up*settings.RailgunDropHeight)<.001f,"Railgun spawns at the shattered position with ground clearance");Check(drop.gameObject.scene==rewardScene,"Pickup is spawned in the shattered gnome's additive scene");drop.GetComponent<Rigidbody>().isKinematic=true;
        until=Time.realtimeSinceStartup+5;while(Pickups(remote).Length!=1&&Time.realtimeSinceStartup<until)yield return null;Check(Pickups(remote).Length==1,"Remote client sees one authoritative pickup");
        late=Manager("Reward late joiner",prefabs);yield return null;late.ClientManager.StartConnection();until=Time.realtimeSinceStartup+10;while((!late.IsClientStarted||host.ServerManager.Clients.Count<3)&&Time.realtimeSinceStartup<until)yield return null;
        foreach(var c in host.ServerManager.Clients.Values){host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());host.SceneManager.AddConnectionToScene(c,rewardScene);}until=Time.realtimeSinceStartup+5;while(Pickups(late).Length!=1&&Time.realtimeSinceStartup<until)yield return null;
        Check(Pickups(late).Length==1&&Gnomes(late).Length==0,"Late joiner receives the existing railgun without replaying the destroyed gnome or reward");
        drop.transform.position=new Vector3(0,.8f,.6f);Physics.SyncTransforms();Check(drop.TryPickupServer(owner),"Reward uses the normal weapon pickup and inventory path");yield return null;until=Time.realtimeSinceStartup+.3f;while(Time.realtimeSinceStartup<until)yield return null;Check(owner.RailgunEquipped&&owner.RailgunEnergy==railgun.Weapon.EnergyCapacity,"Dropped reward equips a full-energy Gnome Railgun");
        Set(settings,"m_railgunDropChance",.05f);var rollWin=Spawn(new Vector3(2,0,3));UnityEngine.Random.InitState(Seed(true));rollWin.ApplyDamageServer(1,Vector3.forward,owner);Check(Pickups(host).Length==1&&SwarmCount==0,"A roll below the configured 5% selects only a railgun");
        var rollLose=Spawn(new Vector3(-2,0,3));UnityEngine.Random.InitState(Seed(false));rollLose.ApplyDamageServer(1,Vector3.forward,owner);Check(Pickups(host).Length==1&&SwarmCount==1,"A roll above the configured 5% selects only the existing swarm");Call(generator,"ClearAngryGnomes");
        Set(settings,"m_railgunDropChance",1f);var detached=Spawn(new Vector3(3,0,4),false,false);detached.ApplyDamageServer(1,Vector3.forward,owner);Check(Pickups(host).Length==2,"Railgun rewards also work for a normal gnome without a generator reference");
        File.AppendAllText(Report,"Angry gnome ceramic shatter on lethal damage\n");
        Check(angry.ShatterSettings!=null&&angry.ShatterSettings.FracturedPrefab==settings.FracturedPrefab,"Angry gnome settings reference the regular saved fracture effect");
        until=Time.realtimeSinceStartup+.4f;while(Time.realtimeSinceStartup<until)yield return null;
        foreach(var old in Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None))Object.Destroy(old.gameObject);yield return null;
        Set(angry,"m_shatterSettings",settings);
        var enemy=Object.Instantiate(angry.Prefab,new Vector3(5,0,5),Quaternion.Euler(0,37,0));enemy.transform.localScale=Vector3.one*.72f;
        enemy.ConfigureServer(angry,owner.GetComponent<PlayerHealth>());SceneManager.MoveGameObjectToScene(enemy.gameObject,rewardScene);host.ServerManager.Spawn(enemy.NetworkObject);int id=enemy.NetworkObject.ObjectId;
        until=Time.realtimeSinceStartup+5;while(Object.FindObjectsByType<AngryGnome>(FindObjectsSortMode.None).Count(g=>g.IsSpawned&&g.NetworkObject.ObjectId==id)<3&&Time.realtimeSinceStartup<until)yield return null;
        Check(Object.FindObjectsByType<AngryGnome>(FindObjectsSortMode.None).Count(g=>g.IsSpawned&&g.NetworkObject.ObjectId==id)==3,"Living angry gnome is present on host and both clients");
        var replica=Object.FindObjectsByType<AngryGnome>(FindObjectsSortMode.None).First(g=>g.IsSpawned&&g.NetworkManager==remote&&g.NetworkObject.ObjectId==id);
        replica.ApplyDamageServer(999,Vector3.forward);enemy.ApplyDamageServer(float.NaN,Vector3.forward);Check(enemy.CurrentHealth==angry.Health,"Client damage and invalid server damage cannot shatter an angry gnome");
        enemy.ApplyDamageServer(1,Vector3.forward);Check(enemy.IsAlive&&Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None).Length==0,"Nonlethal damage retains hit reaction without shattering");
        var observerScenes=Object.FindObjectsByType<AngryGnome>(FindObjectsSortMode.None).Where(g=>g.IsSpawned&&g.NetworkObject.ObjectId==id).Select(g=>g.gameObject.scene.name).OrderBy(n=>n,StringComparer.Ordinal).ToArray();
        Vector3 deathPosition=enemy.transform.position,deathScale=enemy.transform.lossyScale;Quaternion deathRotation=enemy.transform.rotation;int rewardsBefore=Pickups(host).Length,swarmBefore=SwarmCount;
        enemy.ApplyDamageServer(999,Vector3.forward);enemy.ApplyDamageServer(999,Vector3.forward);
        Check(!enemy||!enemy.IsSpawned,"Lethal damage despawns immediately instead of playing the falling death clip");
        if(enemy)Check(enemy.GetComponentsInChildren<Collider>(true).All(c=>!c.enabled)&&enemy.GetComponentsInChildren<Renderer>(true).All(r=>!r.enabled),"Intact body and colliders are hidden immediately");
        until=Time.realtimeSinceStartup+5;while(Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None).Length<3&&Time.realtimeSinceStartup<until)yield return null;
        var effects=Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None);Check(effects.Length==3,"Repeated lethal hits produce exactly one shatter per observing client");
        Check(effects.All(e=>Vector3.Distance(e.transform.position,deathPosition)<.001f&&Quaternion.Angle(e.transform.rotation,deathRotation)<.1f&&Vector3.Distance(e.transform.localScale,deathScale)<.001f),"All clients use the authoritative death position, rotation and scale");
        Check(effects.Select(e=>e.gameObject.scene.name).OrderBy(n=>n,StringComparer.Ordinal).SequenceEqual(observerScenes),"Each shatter uses its observing gnome's scene, matching regular gnome debris");
        Check(effects.All(e=>e.GetComponentsInChildren<Collider>().Length==0&&e.GetComponentsInChildren<MeshFilter>().Length==settings.FracturedPrefab.GetComponentsInChildren<MeshFilter>().Length),"Saved ceramic pieces stay cosmetic with no gameplay colliders");
        Check(Pickups(host).Length==rewardsBefore&&SwarmCount==swarmBefore,"Angry gnome deaths do not roll railgun rewards or summon more gnomes");
        var effectIds=effects.Select(e=>e.GetInstanceID()).ToArray();afterDeath=Manager("After-death observer",prefabs);yield return null;afterDeath.ClientManager.StartConnection();until=Time.realtimeSinceStartup+10;
        while((!afterDeath.IsClientStarted||host.ServerManager.Clients.Count<4)&&Time.realtimeSinceStartup<until)yield return null;
        foreach(var c in host.ServerManager.Clients.Values){host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());host.SceneManager.AddConnectionToScene(c,rewardScene);}
        until=Time.realtimeSinceStartup+.5f;while(Time.realtimeSinceStartup<until)yield return null;
        Check(afterDeath.IsClientStarted&&!Object.FindObjectsByType<AngryGnome>(FindObjectsSortMode.None).Any(g=>g.IsSpawned&&g.NetworkManager==afterDeath&&g.NetworkObject.ObjectId==id)&&Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None).All(e=>effectIds.Contains(e.GetInstanceID())),"Joining after death receives neither a corpse nor a replayed shatter");
        until=Time.realtimeSinceStartup+settings.DebrisLifetime+2;while(Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None).Length>0&&Time.realtimeSinceStartup<until)yield return null;
        Check(Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None).Length==0,"Angry gnome shards clean themselves up using regular gnome debris lifetime");
    }
}
