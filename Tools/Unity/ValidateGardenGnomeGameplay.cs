using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.ShoppingTrolley;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.ProceduralGeneration;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateGardenGnomeGameplay
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    const string Pending="GardenGnome.Probe.Pending", Code="GardenGnome.Probe.Code";
    const string Report="Logs/GnomeGameplayValidation.txt", QA="Assets/_Project/Prefabs/QA/Gnomes/";
    static IEnumerator probe;
    static float deadline;
    static NetworkManager host,remote,late;
    static GardenGnomeSettings settings;
    static void Check(bool ok,string text){if(!ok)throw new Exception(text);File.AppendAllText(Report,"PASS: "+text+"\n");}
    static void Set(object obj,string field,object value)=>obj.GetType().GetField(field,Private).SetValue(obj,value);
    static object Get(object obj,string field)=>obj.GetType().GetField(field,Private).GetValue(obj);
    static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,Private).Invoke(obj,args);
    static void Prop(object obj,string name,object value)=>obj.GetType().GetProperty(name).SetValue(obj,value);
    static ValidateGardenGnomeGameplay(){EditorApplication.playModeStateChanged+=Changed;}
    static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;Folder(Path.GetDirectoryName(p).Replace('\\','/'));AssetDatabase.CreateFolder(Path.GetDirectoryName(p).Replace('\\','/'),Path.GetFileName(p));}
    public static void Run()
    {
        Directory.CreateDirectory("Logs");File.WriteAllText(Report,"Normal garden gnome: isolated headless runtime and loopback checks\n");
        try
        {
            settings=AssetDatabase.LoadAssetAtPath<GardenGnomeSettings>(AuthorGardenGnomes.Settings);
            Check(settings&&settings.Prefab&&settings.FracturedPrefab,"Saved config resolves both editable prefabs");
            Check(settings.Prefab.GetComponent<Rigidbody>().isKinematic&&settings.Prefab.GetComponentsInChildren<Collider>().Length>0,"Stationary ornament has saved collision geometry");
            Check(settings.Prefab.GetComponentsInChildren<Animator>().Length==0,"Only the stationary normal gnome is used");
            Check(settings.FracturedPrefab.GetComponentsInChildren<MeshFilter>().Length==42&&settings.FracturedPrefab.GetComponentsInChildren<Collider>().Length==0,"42 saved cosmetic shards cannot block gameplay");
            Folder(QA.TrimEnd('/'));
            if(!File.Exists(QA+"Caster.prefab"))
            {
                var caster=new GameObject("GnomeDamageProbe");caster.AddComponent<NetworkObject>();var weapon=caster.AddComponent<PlayerWeaponController>();weapon.enabled=false;caster.GetComponent<CouchGuys.Player.PlayerHealth>().enabled=false;
                PrefabUtility.SaveAsPrefabAsset(caster,QA+"Caster.prefab");Object.DestroyImmediate(caster);
            }
            if(!File.Exists(QA+"Vehicle.prefab"))
            {
                var vehicle=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Truck.prefab"));
                PrefabUtility.UnpackPrefabInstance(vehicle,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                foreach(var c in vehicle.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
                var box=vehicle.AddComponent<BoxCollider>();box.center=Vector3.up*.35f;box.size=Vector3.one*.5f;vehicle.GetComponent<TruckController>().enabled=false;
                PrefabUtility.SaveAsPrefabAsset(vehicle,QA+"Vehicle.prefab");Object.DestroyImmediate(vehicle);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e+"\n");Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){probe=Probe();deadline=Time.realtimeSinceStartup+150;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Pending,false);EditorApplication.Exit(SessionState.GetInt(Code,1));}
    }
    static void Tick()
    {
        try
        {
            // Peers share this QA process/physics scene; suppress the remote collider copies only.
            if(host)foreach(var obj in Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
                if(obj.IsSpawned&&obj.NetworkManager!=host)foreach(var c in obj.GetComponentsInChildren<Collider>())c.enabled=false;
            if(Time.realtimeSinceStartup>deadline)throw new Exception("Runtime probe timed out");
            if(!probe.MoveNext())Finish(0);
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e+"\n");Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code)
    {
        EditorApplication.update-=Tick;
        if(late)late.ClientManager.StopConnection();if(remote)remote.ClientManager.StopConnection();
        if(host){host.ClientManager.StopConnection();host.ServerManager.StopConnection(false);}
        SessionState.SetInt(Code,code);EditorApplication.ExitPlaymode();
    }
    static NetworkManager Manager(string name,PrefabObjects prefabs)
    {
        var go=new GameObject(name);go.SetActive(false);var manager=go.AddComponent<NetworkManager>();
        Set(manager,"_persistence",NetworkManager.PersistenceType.AllowMultiple);Set(manager,"_dontDestroyOnLoad",false);
        manager.SpawnablePrefabs=prefabs;go.SetActive(true);manager.TransportManager.Transport.SetPort(7864);return manager;
    }
    static GardenGnome Spawn(Vector3 p)
    {
        var g=Object.Instantiate(settings.Prefab,p,Quaternion.identity);Set(g,"m_settings",settings);g.transform.localScale=Vector3.one*.7f;host.ServerManager.Spawn(g.SpawnObject);return g;
    }
    static GardenGnome[] Peer(NetworkManager manager)=>Object.FindObjectsByType<GardenGnome>(FindObjectsSortMode.None).Where(g=>g.IsSpawned&&g.NetworkManager==manager).ToArray();
    static IEnumerator Probe()
    {
        Application.runInBackground=true;
        new GameObject("QA audio listener").AddComponent<AudioListener>();
        settings=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GardenGnomeSettings>(AuthorGardenGnomes.Settings));
        Set(settings,"m_railgunDropChance",0f); // Destruction-only regression; reward odds have a separate probe.
        // Real generator placement code against deterministic house footprints and a terrain mesh.
        var fixture=new GameObject("Gnome placement fixture");var generator=fixture.AddComponent<NeighbourhoodGenerator>();generator.enabled=false;
        Set(generator,"m_generateOnStart",false);Set(generator,"m_createDeliveryNpc",false);
        var config=Object.Instantiate(settings);Set(config,"m_houseSpawnChance",1f);Set(config,"m_maximumCount",8);Set(generator,"m_gardenGnomeSettings",config);
        Prop(generator,"CurrentSeed",77123);Prop(generator,"LastValidationSucceeded",true);Prop(generator,"PlayableWorldBounds",new Bounds(Vector3.zero,new Vector3(180,200,180)));
        var props=new GameObject("Props");props.transform.SetParent(fixture.transform);Set(generator,"m_propsRoot",props.transform);
        var ground=new GameObject("Terrain");ground.transform.SetParent(fixture.transform);var mesh=new Mesh();
        mesh.vertices=new[]{new Vector3(-100,0,-100),new Vector3(100,0,-100),new Vector3(-100,0,100),new Vector3(100,0,100)};mesh.triangles=new[]{0,2,1,1,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
        var terrain=ground.AddComponent<MeshCollider>();terrain.sharedMesh=mesh;ground.AddComponent<GeneratedTerrainMesh>().Initialise(mesh,null);Set(generator,"m_generatedTerrainCollider",terrain);
        var footprints=(IList)Get(generator,"m_placedHouseFootprints");var fp=typeof(NeighbourhoodGenerator).GetNestedType("OrientedFootprint",BindingFlags.NonPublic);
        for(int i=0;i<12;i++)
        {
            var centre=new Vector2(-60+(i%6)*24,-22+(i/6)*44);float angle=i%2==0?0f:Mathf.PI*.25f;
            var right=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));var forward=new Vector2(-right.y,right.x);var half=new Vector2(3,4);
            footprints.Add(Activator.CreateInstance(fp,new object[]{centre,right,forward,half}));
            var house=GameObject.CreatePrimitive(PrimitiveType.Cube);house.name="House";house.transform.SetParent(fixture.transform);house.transform.position=new Vector3(centre.x,2,centre.y);house.transform.rotation=Quaternion.LookRotation(new Vector3(forward.x,0,forward.y));house.transform.localScale=new Vector3(6,4,8);
        }
        Physics.SyncTransforms();Call(generator,"SpawnGardenGnomes");
        Check(generator.SpawnedGardenGnomes.Count==8,"Configured cap limits suburbs placement across randomly selected houses");
        var first=generator.SpawnedGardenGnomes.Select(g=>g.transform.position).ToArray();
        foreach(var g in generator.SpawnedGardenGnomes)
        {
            float nearest=float.PositiveInfinity;
            foreach(var f in footprints)
            {var c=(Vector2)fp.GetField("Centre").GetValue(f);var r=(Vector2)fp.GetField("Right").GetValue(f);var fw=(Vector2)fp.GetField("Forward").GetValue(f);var half=(Vector2)fp.GetField("HalfSize").GetValue(f);var d=new Vector2(g.transform.position.x,g.transform.position.z)-c;nearest=Mathf.Min(nearest,new Vector2(Mathf.Max(0,Mathf.Abs(Vector2.Dot(d,r))-half.x),Mathf.Max(0,Mathf.Abs(Vector2.Dot(d,fw))-half.y)).magnitude);}
            Check(nearest>=config.HouseDistance.x&&nearest<config.HouseDistance.y+.5f,"Gnome stays close to a rendered house boundary");
            Check(Mathf.Abs(g.GetComponent<Collider>().bounds.min.y)<.02f,"Visible gnome and collider are grounded");
        }
        Call(generator,"SpawnGardenGnomes");Check(generator.SpawnedGardenGnomes.Count==8,"Completion hook cannot duplicate the batch");
        Call(generator,"ClearGardenGnomes");yield return null;
        Physics.SyncTransforms();Call(generator,"SpawnGardenGnomes");Check(first.SequenceEqual(generator.SpawnedGardenGnomes.Select(g=>g.transform.position)),"Same seed reproduces placement without changing world-generation random streams");
        Call(generator,"ClearGardenGnomes");yield return null;
        Set(config,"m_houseSpawnChance",0f);Call(generator,"SpawnGardenGnomes");Check(generator.SpawnedGardenGnomes.Count==0,"Zero density disables spawning");Set(config,"m_houseSpawnChance",1f);
        var region=ScriptableObject.CreateInstance<RegionDefinition>();Set(region,"m_regionId","industrial");Set(generator,"m_selectedRegion",region);Call(generator,"SpawnGardenGnomes");Check(generator.SpawnedGardenGnomes.Count==0,"Non-suburbs regions spawn no gnomes");Set(generator,"m_selectedRegion",null);
        ground.transform.rotation=Quaternion.Euler(25,0,0);Physics.SyncTransforms();Call(generator,"SpawnGardenGnomes");Check(generator.SpawnedGardenGnomes.Count==0,"Steep terrain is rejected");ground.transform.rotation=Quaternion.identity;
        var obstacle=GameObject.CreatePrimitive(PrimitiveType.Cube);obstacle.transform.position=Vector3.up*3;obstacle.transform.localScale=new Vector3(180,6,180);Physics.SyncTransforms();Call(generator,"SpawnGardenGnomes");Check(generator.SpawnedGardenGnomes.Count==0,"Occupied sites are rejected rather than forced inside props");Object.Destroy(obstacle);
        Object.Destroy(fixture);Object.Destroy(config);Object.Destroy(region);yield return null;

        var trolley=AssetDatabase.LoadAssetAtPath<ShoppingTrolleySpawnSettings>("Assets/_Project/Resources/ShoppingTrolleySpawnSettings.asset").Prefab.GetComponent<NetworkObject>();
        var casterPrefab=AssetDatabase.LoadAssetAtPath<NetworkObject>(QA+"Caster.prefab");var vehiclePrefab=AssetDatabase.LoadAssetAtPath<NetworkObject>(QA+"Vehicle.prefab");
        var prefabs=ScriptableObject.CreateInstance<SinglePrefabObjects>();foreach(var p in new[]{settings.Prefab.SpawnObject,trolley,casterPrefab,vehiclePrefab})prefabs.AddObject(p,false,false);
        host=Manager("Gnome host",prefabs);yield return null;host.ServerManager.StartConnection();host.ClientManager.StartConnection();
        float until=Time.realtimeSinceStartup+20;while((!host.IsClientStarted||host.ServerManager.Clients.Count!=1)&&Time.realtimeSinceStartup<until)yield return null;
        Check(host.IsServerStarted&&host.IsClientStarted,"Loopback server and host client started");host.SceneManager.AddConnectionToScene(host.ServerManager.Clients.Values.First(),SceneManager.GetActiveScene());
        remote=Manager("Gnome remote",prefabs);yield return null;remote.ClientManager.StartConnection();until=Time.realtimeSinceStartup+20;while((!remote.IsClientStarted||host.ServerManager.Clients.Count<2)&&Time.realtimeSinceStartup<until)yield return null;
        Check(remote.IsClientStarted&&host.ServerManager.Clients.Count==2,"Second client connected");foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());
        var target=Spawn(new Vector3(100,0,0));until=Time.realtimeSinceStartup+10;while(Peer(remote).Length<1&&Time.realtimeSinceStartup<until)yield return null;
        Check(Peer(remote).Length==1&&Vector3.Distance(Peer(remote)[0].transform.position,target.transform.position)<.01f&&Mathf.Abs(Peer(remote)[0].transform.localScale.x-.7f)<.001f,"Server position and random scale replicate once to clients");
        var clientTarget=Peer(remote)[0];clientTarget.ApplyDamageServer(20,Vector3.forward);Check(!clientTarget.IsBroken&&!target.IsBroken,"Client cannot destroy an authoritative gnome");
        target.ApplyDamageServer(0,Vector3.forward);target.ApplyDamageServer(float.NaN,Vector3.forward);Check(!target.IsBroken,"Invalid and non-damaging hits do not break ornaments");
        int debrisBefore=Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None).Length;
        target.ApplyDamageServer(1,Vector3.forward);target.ApplyDamageServer(1,Vector3.forward);
        until=Time.realtimeSinceStartup+5;while((Peer(remote).Length>0||Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None).Length<debrisBefore+2)&&Time.realtimeSinceStartup<until)yield return null;
        Check(Peer(remote).Length==0&&Peer(host).Length==0,"Destroyed ornament despawns on server and remote client");
        Check(Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None).Length==debrisBefore+2,"One break effect per observing client despite duplicate damage");
        var caster=Object.Instantiate(casterPrefab,new Vector3(110,0,-1.1f),Quaternion.identity);host.ServerManager.Spawn(caster);var weapon=caster.GetComponent<PlayerWeaponController>();weapon.enabled=false;
        var punched=Spawn(new Vector3(110,0,0));Physics.SyncTransforms();Call(weapon,"ApplyPunchImpactServer",false);Check(punched.IsBroken,"Existing punch target selection and impact destroy a gnome");yield return null;
        var shot=Spawn(new Vector3(120,0,0));Physics.SyncTransforms();var definition=new WeaponDefinition();
        Call(weapon,"ResolveHitsServer",new Vector3(120,.4f,-2),Vector3.forward,definition,null,null,null);Check(shot.IsBroken,"Existing hitscan firearm destroys a gnome");yield return null;
        var low=Spawn(new Vector3(130,0,0));Check(!low.ApplyImpactServer(settings.MinimumImpactSpeed*.5f,Vector3.forward)&&!low.IsBroken,"Below-threshold vehicle/trolley contact leaves the ornament intact");low.ApplyImpactServer(settings.MinimumImpactSpeed+1,Vector3.forward);Check(low.IsBroken,"Configured impact threshold breaks an ornament");yield return null;
        var swept=Spawn(new Vector3(140,0,0));var trolleyObj=Object.Instantiate(trolley,new Vector3(140,.15f,-2),Quaternion.identity);host.ServerManager.Spawn(trolleyObj);var controller=trolleyObj.GetComponent<ShoppingTrolleyController>();controller.enabled=false;Set(controller,"m_velocity",Vector3.forward*3);
        Physics.SyncTransforms();Call(controller,"ClearSweep",new Vector3(140,.15f,-2),new Vector3(140,.15f,1),Quaternion.identity);Check(swept.IsBroken,"Authoritative kinematic trolley sweep shatters gnome without relying on collision callbacks");host.ServerManager.Despawn(trolleyObj);yield return null;
        // Actual dynamic contact with the real TruckController classification.
        var ground2=GameObject.CreatePrimitive(PrimitiveType.Cube);ground2.transform.position=new Vector3(0,-.1f,0);ground2.transform.localScale=new Vector3(20,.2f,20);
        var hitByTruck=Spawn(Vector3.zero);var vehicle=Object.Instantiate(vehiclePrefab,new Vector3(0,0,-1.3f),Quaternion.identity);host.ServerManager.Spawn(vehicle);vehicle.GetComponent<TruckController>().enabled=false;
        var rb=vehicle.GetComponent<Rigidbody>();rb.useGravity=false;rb.constraints=RigidbodyConstraints.FreezeRotation;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;rb.linearVelocity=Vector3.forward*5;
        until=Time.realtimeSinceStartup+5;while(hitByTruck&&!hitByTruck.IsBroken&&Time.realtimeSinceStartup<until)yield return null;Check(!hitByTruck||hitByTruck.IsBroken,"Dynamic vehicle contact shatters the ornament");host.ServerManager.Despawn(vehicle);Object.Destroy(ground2);yield return null;
        var survivor=Spawn(new Vector3(150,0,0));until=Time.realtimeSinceStartup+3;while(Peer(remote).Length<1&&Time.realtimeSinceStartup<until)yield return null;
        late=Manager("Gnome late joiner",prefabs);yield return null;late.ClientManager.StartConnection();until=Time.realtimeSinceStartup+15;while((!late.IsClientStarted||host.ServerManager.Clients.Count<3)&&Time.realtimeSinceStartup<until)yield return null;
        foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());
        until=Time.realtimeSinceStartup+8;while(Peer(late).Length<1&&Time.realtimeSinceStartup<until)yield return null;
        Check(Peer(late).Length==1&&Vector3.Distance(Peer(late)[0].transform.position,survivor.transform.position)<.01f,"Late joiner receives surviving gnome only; broken ornaments stay destroyed");
        until=Time.realtimeSinceStartup+settings.DebrisLifetime+1;while(Time.realtimeSinceStartup<until)yield return null;
        Check(Object.FindObjectsByType<GardenGnomeDebris>(FindObjectsSortMode.None).Length==0,"Cosmetic fracture instances clean themselves up");
        File.AppendAllText(Report,"PASS: normal-only spawning and destruction complete; no angry AI or swarm behavior.\n");
    }
}
