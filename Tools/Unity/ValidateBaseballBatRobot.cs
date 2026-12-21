using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateBaseballBatRobot
{
    const string Pending="BatRobotQA.Pending",Exit="BatRobotQA.Exit",QA="Assets/_Project/Prefabs/QA/BaseballBatRobot/";
    const string Report="Logs/BaseballBatRobotValidation.txt";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static NetworkManager host,remote,late;
    static IEnumerator probe;
    static float deadline,waitUntil;
    static NeighbourhoodGenerator generator;
    static NavMeshDataInstance nav;
    static BaseballBatRobotSettings settings;
    static SinglePrefabObjects list;
    static object Get(object o,string n)
    {
        if(o==null)throw new Exception("Missing fixture object for "+n);
        var field=o.GetType().GetField(n,Private);
        if(field==null)throw new Exception("Missing field "+o.GetType().Name+"."+n+"; fields: "+string.Join(",",o.GetType().GetFields(Private).Select(f=>f.Name)));
        return field.GetValue(o);
    }
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,Private).SetValue(o,v);
    static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,Private).Invoke(o,args);
    static void Prop(object o,string n,object v)=>o.GetType().GetProperty(n).SetValue(o,v);
    static void Check(bool ok,string s){if(!ok)throw new Exception(s);File.AppendAllText(Report,"PASS "+s+"\n");}
    static ValidateBaseballBatRobot(){EditorApplication.playModeStateChanged+=Changed;}
    public static void Run()
    {
        Directory.CreateDirectory("Logs");File.WriteAllText(Report,"BaseballBat_Robot headless gameplay / host, observer, late join\n");
        var config=AssetDatabase.LoadAssetAtPath<BaseballBatRobotSettings>(AuthorBaseballBatRobotGameplay.Settings);
        Check(config&&config.Prefab&&config.Bat,"Serialized configuration resolves the saved enemy and existing bat assets");
        Check(config.RollInterval>0&&config.SpawnChancePercent>=0&&config.SpawnChancePercent<=100,"Serialized spawn timing/chance are valid and Inspector tuning is preserved");
        float threshold=config.SpawnChancePercent/100f;
        Check(config.ShouldSpawn(Mathf.Max(0,threshold-.00001f))== (config.SpawnChancePercent>0)&&!config.ShouldSpawn(threshold+.00001f),"Probability uses the configured percent threshold");
        var clone=Object.Instantiate(config);Set(clone,"m_spawnChancePercent",0f);Check(!clone.ShouldSpawn(0),"Zero percent disables spawning");Set(clone,"m_spawnChancePercent",100f);Check(clone.ShouldSpawn(.99999f),"100 percent succeeds for every valid unit roll");Object.DestroyImmediate(clone);
        Check(config.Prefab.GetComponent<ThiefHealth>()&&config.Prefab.GetComponent<NavMeshAgent>(),"Enemy has existing damageable health and navigation");
        var animator=config.Prefab.GetComponentInChildren<Animator>();
        Check(animator.runtimeAnimatorController.animationClips.Any(c=>c.name=="Bat_Swing"),"Existing authored bat swing is saved in its independent controller");
        Check(config.Prefab.GetComponentInChildren<BaseballBatPresentation>(true),"Saved original bat presenter supplies trail and sound");
        Directory.CreateDirectory(QA);AssetDatabase.Refresh();
        var player=new GameObject("BatRobotQAPlayer");player.AddComponent<NetworkObject>();player.AddComponent<PlayerHealth>();player.AddComponent<PlayerTruckInteractor>();
        var capsule=player.AddComponent<CapsuleCollider>();capsule.center=Vector3.up*.9f;capsule.height=1.8f;capsule.radius=.3f;
        AuthorBaseballBatRobotGameplay.SerializeNetwork(player);PrefabUtility.SaveAsPrefabAsset(player,QA+"Player.prefab");Object.DestroyImmediate(player);
        var truck=new GameObject("BatRobotQATruck");truck.AddComponent<NetworkObject>();truck.AddComponent<Rigidbody>();var box=truck.AddComponent<BoxCollider>();box.center=Vector3.up;box.size=new Vector3(2,1.8f,4);
        var motor=truck.AddComponent<TruckController>();Set(motor,"m_rigidbody",truck.GetComponent<Rigidbody>());Set(motor,"m_settings",Get(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Truck.prefab").GetComponent<TruckController>(),"m_settings"));motor.enabled=false;
        AuthorBaseballBatRobotGameplay.SerializeNetwork(truck);PrefabUtility.SaveAsPrefabAsset(truck,QA+"Truck.prefab");Object.DestroyImmediate(truck);
        AssetDatabase.SaveAssets();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange s)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(s==PlayModeStateChange.EnteredPlayMode){EditorApplication.LockReloadAssemblies();probe=Probe();deadline=Time.realtimeSinceStartup+120;waitUntil=0;EditorApplication.update+=Tick;}
        if(s==PlayModeStateChange.EnteredEditMode){EditorApplication.UnlockReloadAssemblies();SessionState.SetBool(Pending,false);EditorApplication.Exit(SessionState.GetInt(Exit,1));}
    }
    static void Tick()
    {
        try
        {
            // Fixture players are positioned explicitly; their input movement is unnecessary.
            foreach(var controller in Object.FindObjectsByType<ThirdPersonPlayerController>(FindObjectsSortMode.None))
                controller.enabled=false;
            // Each simulated peer lives in the same process; keep its duplicate colliders out of server physics.
            if(host)foreach(var obj in Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
                if(obj.IsSpawned&&obj.NetworkManager!=host)
                {foreach(var c in obj.GetComponentsInChildren<Collider>())c.enabled=false;foreach(var a in obj.GetComponentsInChildren<NavMeshAgent>())a.enabled=false;}
            if(Time.realtimeSinceStartup>deadline)throw new Exception("Bat robot probe timed out");
            if(Time.realtimeSinceStartup<waitUntil)return;
            if(!probe.MoveNext()){Finish(0);return;}
            if(probe.Current is WaitForSeconds seconds)waitUntil=Time.realtimeSinceStartup+(float)typeof(WaitForSeconds).GetField("m_Seconds",Private).GetValue(seconds);
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL "+e+"\n");Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code)
    {
        EditorApplication.update-=Tick;
        if(generator)Call(generator,"ClearBaseballBatRobots");
        if(late)late.ClientManager.StopConnection();if(remote)remote.ClientManager.StopConnection();
        if(host){host.ClientManager.StopConnection();host.ServerManager.StopConnection(false);}
        if(nav.valid)nav.Remove();SessionState.SetInt(Exit,code);EditorApplication.ExitPlaymode();
    }
    static NetworkManager Manager(string name)
    {
        var go=new GameObject(name);go.SetActive(false);var m=go.AddComponent<NetworkManager>();Set(m,"_persistence",NetworkManager.PersistenceType.AllowMultiple);Set(m,"_dontDestroyOnLoad",false);m.SpawnablePrefabs=list;go.SetActive(true);m.TransportManager.Transport.SetPort(7894);return m;
    }
    static void Scenes(){foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());}
    static NetworkObject Spawn(NetworkObject p,Vector3 pos){var o=Object.Instantiate(p,pos,Quaternion.identity);host.ServerManager.Spawn(o);return o;}
    static BaseballBatRobot[] Robots(NetworkManager m)=>Object.FindObjectsByType<BaseballBatRobot>(FindObjectsSortMode.None).Where(r=>r.IsSpawned&&r.NetworkManager==m).ToArray();
    static WeaponPickup[] Bats(NetworkManager m)=>Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None).Where(p=>p.IsSpawned&&p.NetworkManager==m&&(PlayerWeaponType)Get(p,"m_weaponType")==PlayerWeaponType.BaseballBat).ToArray();
    static IEnumerator Probe()
    {
        Application.runInBackground=true;
        var production=AssetDatabase.LoadAssetAtPath<BaseballBatRobotSettings>(AuthorBaseballBatRobotGameplay.Settings);float savedChance=production.SpawnChancePercent;float savedInterval=production.RollInterval;
        settings=Object.Instantiate(production);Set(settings,"m_spawnChancePercent",100f);Set(settings,"m_rollInterval",30f);
        var playerPrefab=AssetDatabase.LoadAssetAtPath<NetworkObject>(QA+"Player.prefab");var truckPrefab=AssetDatabase.LoadAssetAtPath<NetworkObject>(QA+"Truck.prefab");
        var batPickup=Resources.Load<BaseballBatAssets>(BaseballBatAssets.ResourcesPath).PickupPrefab.GetComponent<NetworkObject>();
        list=ScriptableObject.CreateInstance<SinglePrefabObjects>();foreach(var p in new[]{settings.Prefab.NetworkObject,playerPrefab,truckPrefab,batPickup})list.AddObject(p,false,false);
        host=Manager("Bat robot host");yield return null;host.ServerManager.StartConnection();host.ClientManager.StartConnection();float until=Time.realtimeSinceStartup+15;
        while((!host.IsClientStarted||host.ServerManager.Clients.Count<1)&&Time.realtimeSinceStartup<until)yield return null;
        Check(host.IsServerStarted&&host.IsClientStarted,"Loopback authoritative host connected");Scenes();
        remote=Manager("Bat robot observer");yield return null;remote.ClientManager.StartConnection();until=Time.realtimeSinceStartup+15;
        while((!remote.IsClientStarted||host.ServerManager.Clients.Count<2)&&Time.realtimeSinceStartup<until)yield return null;
        Check(remote.IsClientStarted,"Remote observer connected");Scenes();
        var floor=new GameObject("Fixture generated terrain");var mesh=new Mesh();mesh.vertices=new[]{new Vector3(-100,0,-100),new Vector3(-100,0,180),new Vector3(100,0,180),new Vector3(100,0,-100)};mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();var ground=floor.AddComponent<MeshCollider>();ground.sharedMesh=mesh;
        var source=new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,size=new Vector3(200,.2f,280),transform=Matrix4x4.TRS(new Vector3(0,-.1f,40),Quaternion.identity,Vector3.one),area=0};
        var data=NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0),new List<NavMeshBuildSource>{source},new Bounds(new Vector3(0,0,40),new Vector3(200,10,280)),Vector3.zero,Quaternion.identity);nav=NavMesh.AddNavMeshData(data);
        Check(nav.valid,"Real headless NavMesh baked for pursuit and clear spawn routes");
        var root=new GameObject("Suburbs encounter fixture");generator=root.AddComponent<NeighbourhoodGenerator>();generator.enabled=false;Set(generator,"m_generateOnStart",false);Set(generator,"m_createDeliveryNpc",false);Set(generator,"m_generatedTerrainCollider",ground);Set(generator,"m_baseballBatRobotSettings",settings);
        Prop(generator,"IsGenerationReady",true);Prop(generator,"IsNavMeshReady",true);
        Set(generator,"m_minimumLocalX",-20);Set(generator,"m_gridWidth",40);Set(generator,"m_blockWidth",0);Set(generator,"m_roadTileSize",5f);Set(generator,"m_gridHeight",40);Set(generator,"m_blockHeight",0);
        var target=Spawn(playerPrefab,new Vector3(0,0,55)).GetComponent<PlayerHealth>();var innocent=Spawn(playerPrefab,new Vector3(0,0,41)).GetComponent<PlayerHealth>();yield return null;Physics.SyncTransforms();
        Call(generator,"TickBaseballBatRobots",100f);Check(generator.SpawnedBaseballBatRobots.Count==0&&(float)Get(generator,"m_nextBatRobotRoll")==130f,"First roll waits the full 30 seconds after region readiness");
        Call(generator,"TickBaseballBatRobots",129.99f);Check(generator.SpawnedBaseballBatRobots.Count==0,"No early roll before the configured interval");
        Call(generator,"TickBaseballBatRobots",130f);Check(generator.SpawnedBaseballBatRobots.Count==1,"Guaranteed roll spawns exactly one robot in the Suburbs");
        var random=generator.SpawnedBaseballBatRobots[0];Check(random.Target==target||random.Target==innocent,"Spawn locks one eligible player");
        Check(Vector3.Distance(random.transform.position,BaseballBatRobot.ResolveTargetBody(random.Target).transform.position)>=settings.SpawnDistance.x-.5f,"Spawn is at the configured distance on clear terrain");
        Call(generator,"TickBaseballBatRobots",130f);Check(generator.SpawnedBaseballBatRobots.Count==1,"Same-frame tick cannot spawn a second enemy");
        Call(generator,"TickBaseballBatRobots",160f);Call(generator,"TickBaseballBatRobots",190f);
        Check(generator.SpawnedBaseballBatRobots.Count==1,"Later guaranteed rolls cannot exceed one spawned robot");
        random.GetComponent<ThiefHealth>().ApplyDamageServer(200,Vector3.back,0);
        Call(generator,"TickBaseballBatRobots",220f);
        Check(generator.SpawnedBaseballBatRobots.Count==1,"A dead robot still occupies the slot until it despawns");
        Call(generator,"ClearBaseballBatRobots");yield return null;
        Set(generator,"m_generatedTerrainCollider",null);
        Call(generator,"TickBaseballBatRobots",300f);Call(generator,"TickBaseballBatRobots",330f);
        var pending=(PlayerHealth)Get(generator,"m_pendingBatRobotTarget");
        Check(pending&&generator.SpawnedBaseballBatRobots.Count==0,"Blocked terrain leaves a successful roll pending");
        Set(settings,"m_spawnChancePercent",0f);
        for(int i=0;i<50;i++)Call(generator,"TickBaseballBatRobots",330.01f+i*.01f);
        Check((PlayerHealth)Get(generator,"m_pendingBatRobotTarget")==pending,"Failed position samples keep retrying beyond the former attempt limit without rerolling or changing target");
        Set(generator,"m_generatedTerrainCollider",ground);
        Call(generator,"TickBaseballBatRobots",331f);
        Check(generator.SpawnedBaseballBatRobots.Count==1&&generator.SpawnedBaseballBatRobots[0].Target==pending,"Pending spawn succeeds as soon as terrain becomes available, even with new rolls disabled");
        Call(generator,"ClearBaseballBatRobots");yield return null;
        Check(Get(generator,"m_pendingBatRobotTarget")==null,"Region clearing cancels any pending spawn");
        Set(settings,"m_spawnChancePercent",0f);Call(generator,"TickBaseballBatRobots",200f);Call(generator,"TickBaseballBatRobots",230f);Check(generator.SpawnedBaseballBatRobots.Count==0,"Zero percent blocks actual scheduled spawning");
        Prop(generator,"IsNavMeshReady",false);Set(generator,"m_nextBatRobotRoll",0f);Call(generator,"TickBaseballBatRobots",300f);Check(float.IsPositiveInfinity((float)Get(generator,"m_nextBatRobotRoll")),"Unready navigation suspends and resets the schedule");Prop(generator,"IsNavMeshReady",true);
        var nonSuburbs=ScriptableObject.CreateInstance<RegionDefinition>();Set(nonSuburbs,"m_regionId","warehouse");Set(generator,"m_selectedRegion",nonSuburbs);Set(generator,"m_nextBatRobotRoll",0f);Call(generator,"TickBaseballBatRobots",330f);Check(generator.SpawnedBaseballBatRobots.Count==0&&float.IsPositiveInfinity((float)Get(generator,"m_nextBatRobotRoll")),"Other regions do not roll or spawn");Set(generator,"m_selectedRegion",null);
        var arcAttacker=new GameObject("Shared bat window probe");arcAttacker.transform.position=new Vector3(30,0,40);
        target.transform.position=new Vector3(30,0,41.5f);Physics.SyncTransforms();
        var arcVictims=new HashSet<Component>();int arcHits=0;
        foreach(float t in new[]{0f,.32f,.58f,BaseballBatAssets.ActiveStart-.001f,BaseballBatAssets.ActiveEnd+.001f,BaseballBatAssets.SwingDuration})
            BaseballBatCombat.Sweep(arcAttacker.transform.position+Vector3.up*1.05f,arcAttacker.transform,Vector3.forward,t,settings.Bat,~0,arcVictims,(victim,direction,point)=>arcHits++,target);
        Check(arcHits==0,"Shared player/enemy bat physics cannot hit during warning, wind-up, follow-through or recovery");
        for(int i=0;i<3;i++)BaseballBatCombat.Sweep(arcAttacker.transform.position+Vector3.up*1.05f,arcAttacker.transform,Vector3.forward,BaseballBatAssets.ImpactTime,settings.Bat,~0,arcVictims,(victim,direction,point)=>arcHits++,target);
        Check(arcHits==1,"Authored strike arc hits at contact and deduplicates repeated samples/compound colliders");
        Object.Destroy(arcAttacker);target.transform.position=new Vector3(0,0,55);Physics.SyncTransforms();
        var robot=Object.Instantiate(settings.Prefab,new Vector3(0,0,40),Quaternion.identity);robot.ConfigureServer(settings,target);host.ServerManager.Spawn(robot.NetworkObject);
        float initial=Vector3.Distance(robot.transform.position,target.transform.position);yield return new WaitForSeconds(1);
        Check(robot.Target==target&&Vector3.Distance(robot.transform.position,target.transform.position)<initial-1,"Robot pursues its chosen player despite a much closer bystander");
        until=Time.realtimeSinceStartup+8;while(robot.SwingSequence==0&&Time.realtimeSinceStartup<until)yield return null;
        float attackStarted=(float)Get(robot,"m_attackStarted");
        while(Time.time<attackStarted+BaseballBatAssets.ActiveStart-.02f){if(target.CurrentHealth!=target.MaximumHealth)throw new Exception("Enemy damaged its target during the warning hold");yield return null;}
        Check(target.CurrentHealth==target.MaximumHealth,"Network enemy's visible anticipation is a damage-free escape warning");
        until=Time.realtimeSinceStartup+8;while(target.CurrentHealth==target.MaximumHealth&&Time.realtimeSinceStartup<until)yield return null;
        Check(Mathf.Approximately(target.CurrentHealth,target.MaximumHealth-settings.Bat.Damage),"Existing active sweep hits the locked player once for the bat's configured damage");
        Check(innocent.CurrentHealth==innocent.MaximumHealth,"Nearby unselected player takes no bat damage");
        Check(robot.SwingSequence==1,"Only one swing before the shared two-second cooldown");
        yield return new WaitForSeconds(.15f);
        var peer=Robots(remote).FirstOrDefault(r=>r.NetworkObject.ObjectId==robot.NetworkObject.ObjectId);
        Check(peer&&peer.Target&&peer.Target.NetworkObject.ObjectId==target.NetworkObject.ObjectId&&!peer.GetComponent<NavMeshAgent>().enabled,"Observer receives the locked target and leaves movement to the server");
        Check(peer.SwingSequence==robot.SwingSequence,"Observer receives the authoritative swing sequence");
        var health=robot.GetComponent<ThiefHealth>();health.ApplyDamageServer(200,Vector3.back,0,innocent);yield return null;Check(!health.IsAlive,"Player weapons can kill the robot through existing enemy health");
        // Occupied vehicle target: lock the same player identity, then swap only its physical attack body.
        var truck=Spawn(truckPrefab,new Vector3(15,0,55)).GetComponent<TruckController>();truck.enabled=false;var body=truck.GetComponent<Rigidbody>();body.useGravity=false;
        ((SyncVar<NetworkObject>)Get(target.GetComponent<PlayerTruckInteractor>(),"m_currentTruckObject")).Value=truck.NetworkObject;
        ((SyncVar<bool>)Get(target,"m_knockedDown")).Value=false;
        target.transform.position=truck.transform.position+Vector3.up;
        var vehicleRobot=Object.Instantiate(settings.Prefab,new Vector3(12.5f,0,55),Quaternion.LookRotation(Vector3.right));vehicleRobot.ConfigureServer(settings,target);host.ServerManager.Spawn(vehicleRobot.NetworkObject);yield return null;Physics.SyncTransforms();
        Check(vehicleRobot.Target==target&&vehicleRobot.TargetBody==truck,"Entering a truck preserves the target player and resolves its occupied vehicle");
        until=Time.realtimeSinceStartup+5;while(body.linearVelocity.y<1&&Time.realtimeSinceStartup<until)yield return null;
        Check(body.linearVelocity.y>1&&vehicleRobot.SwingSequence>0,"Robot's existing bat mechanic launches the occupied truck");
        Check(vehicleRobot.Target==target,"Vehicle impact never retargets to a bystander");
        ((SyncVar<NetworkObject>)Get(target.GetComponent<PlayerTruckInteractor>(),"m_currentTruckObject")).Value=null;
        Check(vehicleRobot.TargetBody==target,"Exiting the truck resumes attacks against the same player");
        vehicleRobot.enabled=false; // Keep the original combat fixture from interrupting the drop checks.
        var zone=new GameObject("Depot boundary regression");
        zone.transform.position=new Vector3(32,0,55);
        zone.AddComponent<Unity.AI.Navigation.NavMeshModifierVolume>().size=new Vector3(6,6,6);
        zone.AddComponent<DepotSafeZone>();
        var trapped=Object.Instantiate(settings.Prefab,zone.transform.position-Vector3.right*2,Quaternion.identity);
        trapped.ConfigureServer(settings,target);host.ServerManager.Spawn(trapped.NetworkObject);
        var agent=trapped.GetComponent<NavMeshAgent>();
        Check((agent.areaMask & (1<<DepotSafeZone.NavigationArea))==0,"Robot excludes depot navigation area");
        yield return new WaitForSeconds(.6f);
        Check(!DepotSafeZone.ContainsExpanded(trapped.transform.position,agent.radius)&&agent.isOnNavMesh&&agent.hasPath,
            "Robot displaced inside depot clears the boundary and resumes pursuit");
        host.ServerManager.Despawn(trapped.NetworkObject);Object.Destroy(zone);
        var dropRobot=Object.Instantiate(settings.Prefab,new Vector3(25,0,70),Quaternion.identity);dropRobot.ConfigureServer(settings,target);host.ServerManager.Spawn(dropRobot.NetworkObject);dropRobot.enabled=false;
        var dropHealth=dropRobot.GetComponent<ThiefHealth>();
        int batsBeforeDeath=Bats(host).Length;
        dropHealth.ApplyDamageServer(1,Vector3.back,0);
        Check(Bats(host).Length==batsBeforeDeath,"Nonlethal damage never drops the robot's bat");
        var shotgun=WeaponDefinition.CreateDefaults().First(w=>w.Type==PlayerWeaponType.Shotgun);
        Vector3 batDeathPosition=dropRobot.transform.position;
        dropHealth.ApplyBulletDamageServer(200,Vector3.back,shotgun.Knockback,dropRobot.transform.position+Vector3.up,target);
        var droppedBat=Bats(host).OrderBy(p=>(p.transform.position-(batDeathPosition+Vector3.up)).sqrMagnitude).First();
        Check(Bats(host).Length==batsBeforeDeath+1&&Vector3.Distance(droppedBat.transform.position,batDeathPosition+Vector3.up)<.01f&&droppedBat.CanBePickedUp&&droppedBat.gameObject.scene==dropRobot.gameObject.scene,"Death guarantees one collectible baseball bat at the death location in the enemy's scene");
        dropHealth.ApplyDamageServer(200,Vector3.back,0);
        Check(Bats(host).Length==batsBeforeDeath+1,"Further damage to the corpse cannot create duplicate bat drops");
        yield return new WaitForSeconds(.3f);
        var visual=dropRobot.GetComponentInChildren<Animator>(true);
        Check(!visual.enabled&&!dropRobot.GetComponentInChildren<BaseballBatPresentation>(true).gameObject.activeSelf&&
            visual.transform.position.y>batDeathPosition.y+1.5f&&Vector3.Distance(dropRobot.transform.position,batDeathPosition)<.01f,
            "Unarmed robot tumbles above the stationary death point");
        Check(Object.FindObjectsByType<RocketExplosionVfx>(FindObjectsSortMode.None).Any(v=>Vector3.Distance(v.transform.position,batDeathPosition)<1.5f),
            "Death explosion plays at the robot");
        var observer=Robots(remote).First(r=>r.ObjectId==dropRobot.ObjectId);
        Check(!observer.GetComponentInChildren<Animator>(true).enabled&&!observer.GetComponentInChildren<BaseballBatPresentation>(true).gameObject.activeSelf,
            "Observer sees the unarmed tumbling robot");
        Check(Bats(remote).Any(p=>p.NetworkObject.ObjectId==droppedBat.NetworkObject.ObjectId),"Remote observer receives the single networked bat drop" );
        float low=visual.transform.position.y;
        until=Time.realtimeSinceStartup+1.5f;
        while(visual&&visual.gameObject.activeSelf&&Time.realtimeSinceStartup<until)
        {
            low=Mathf.Min(low,visual.transform.position.y);
            if(visual.transform.position.y>low+.35f)break;
            yield return null;
        }
        Check(visual&&visual.transform.position.y>low+.35f&&low<batDeathPosition.y+1f,
            "Robot rebounds from the floor after its initial launch");
        late=Manager("Bat robot late observer");yield return null;late.ClientManager.StartConnection();until=Time.realtimeSinceStartup+12;while((!late.IsClientStarted||host.ServerManager.Clients.Count<3)&&Time.realtimeSinceStartup<until)yield return null;Scenes();yield return new WaitForSeconds(.3f);
        Check(late.IsClientStarted&&Robots(late).Any(r=>r.Target&&r.Target.NetworkObject.ObjectId==target.NetworkObject.ObjectId),"Late observer receives the live robot and fixed target");
        Check(Bats(late).Any(p=>p.NetworkObject.ObjectId==droppedBat.NetworkObject.ObjectId),"Late joiner receives the existing collectible bat drop");
        yield return new WaitForSeconds(3f);
        Check(!dropRobot||!dropRobot.IsSpawned,"Dead enemy still despawns using existing enemy death cleanup");
        Check(droppedBat&&droppedBat.IsSpawned&&droppedBat.CanBePickedUp,"Bat pickup remains collectible after the corpse despawns");
        Check(Vector3.ProjectOnPlane(droppedBat.transform.position-batDeathPosition,Vector3.up).magnitude<.75f,
            "Bat settles at the death spot independently of the robot bounce");
        vehicleRobot.enabled=true;
        // Isolate target invalidation from the full game's game-over scene transition.
        ((SyncVar<float>)Get(target,"m_currentHealth")).Value=0;
        yield return new WaitForSeconds(settings.LostTargetLifetime+.3f);Check(!vehicleRobot||!vehicleRobot.IsSpawned,"Dead target cleans up its pursuer instead of switching players");
        Check(production.SpawnChancePercent==savedChance&&production.RollInterval==savedInterval,"Validation overrides preserve production Inspector settings");
        File.AppendAllText(Report,"PASS Completed gameplay and guaranteed-drop checks\n");
    }
}
