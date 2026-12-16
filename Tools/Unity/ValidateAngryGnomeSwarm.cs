using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using CouchGuys.Networking;
using CouchGuys.ProceduralGeneration;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using FishNet.Component.Transforming;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateAngryGnomeSwarm
{
    const string Pending="AngryGnome.Probe",Exit="AngryGnome.Exit",Report="Logs/AngryGnomeValidation.txt";
    const string QA="Assets/_Project/Prefabs/QA/Gnomes/";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static IEnumerator probe;static float deadline;static NetworkManager host,remote,late;
    static NeighbourhoodGenerator generator;static AngryGnomeSettings settings;static NavMeshDataInstance nav;
    static GardenGnomeSettings ornamentSettings;
    static void Check(bool ok,string text){if(!ok)throw new Exception(text);File.AppendAllText(Report,"PASS: "+text+"\n");}
    static void Set(object o,string field,object value)=>o.GetType().GetField(field,Private).SetValue(o,value);
    static object Get(object o,string field)=>o.GetType().GetField(field,Private).GetValue(o);
    static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Private).Invoke(o,args);
    static void Prop(object o,string field,object value)=>o.GetType().GetProperty(field).SetValue(o,value);
    static ValidateAngryGnomeSwarm(){EditorApplication.playModeStateChanged+=Changed;}
    static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;Folder(Path.GetDirectoryName(p).Replace('\\','/'));AssetDatabase.CreateFolder(Path.GetDirectoryName(p).Replace('\\','/'),Path.GetFileName(p));}
    public static void Run()
    {
        Directory.CreateDirectory("Logs");File.WriteAllText(Report,"Headless nearby gnome line spawning, attribution, navigation, melee and networking\n");
        try
        {
            settings=AssetDatabase.LoadAssetAtPath<AngryGnomeSettings>(AuthorAngryGnomes.Settings);
            Check(settings&&settings.Prefab&&settings.SpawnCount==new Vector2Int(5,10),"Serialized default wave count is inclusive 5-10");
            Check(AngryGnome.MeleeDamage==2f,"Melee damage is fixed at 2");
            var prefab=settings.Prefab;var s=new SerializedObject(prefab.GetComponent<NetworkTransform>());Check(!s.FindProperty("_clientAuthoritative").boolValue,"Saved movement is server authoritative");
            var runSmoke=(GnomeRunSmoke)Get(prefab,"m_runSmoke");
            Check(runSmoke&&runSmoke.transform.IsChildOf(prefab.transform),"Saved gnome prefab contains its configured running smoke");
            var smokeParticles=runSmoke.GetComponent<ParticleSystem>();
            Check(smokeParticles.main.simulationSpace==ParticleSystemSimulationSpace.World&&!smokeParticles.main.playOnAwake&&!smokeParticles.emission.enabled&&smokeParticles.main.maxParticles==24,"Running smoke uses world space, controlled emission and a 24-particle cap");
            var animator=prefab.GetComponentInChildren<Animator>();var controller=(AnimatorController)animator.runtimeAnimatorController;
            Check(controller.layers[0].stateMachine.states.Length==5&&controller.animationClips.All(c=>c),"Saved idle, charge, melee, hit and death clips resolve");
            var audio=AssetDatabase.LoadAssetAtPath<WeaponAudioSettings>("Assets/_Project/Resources/WeaponAudio/WeaponAudioSettings.asset");
            Check(audio&&audio.VoicePrefab&&audio.GetPunchClip(false,true)&&prefab.GetComponent<WeaponAudioEmitter>(),"Gnome uses the player's existing saved punch sound and voice prefab");
            Folder(QA.TrimEnd('/'));
            if(!File.Exists(QA+"SwarmPlayer.prefab"))
            {
                var player=new GameObject("SwarmPlayer");player.AddComponent<NetworkObject>();player.AddComponent<PlayerHealth>();var weapon=player.AddComponent<PlayerWeaponController>();weapon.enabled=false;
                var c=player.AddComponent<CapsuleCollider>();c.height=1.8f;c.radius=.3f;c.center=Vector3.up*.9f;
                PrefabUtility.SaveAsPrefabAsset(player,QA+"SwarmPlayer.prefab");Object.DestroyImmediate(player);
            }
            if(!File.Exists(QA+"SwarmThief.prefab"))
            {
                var thief=new GameObject("SwarmThief");thief.AddComponent<NetworkObject>();var agent=thief.AddComponent<NavMeshAgent>();agent.height=1.8f;agent.radius=.3f;agent.speed=4f;agent.enabled=false;
                var c=thief.AddComponent<CapsuleCollider>();c.height=1.8f;c.radius=.3f;c.center=Vector3.up*.9f;
                thief.AddComponent<ThiefHealth>();var body=thief.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
                PrefabUtility.SaveAsPrefabAsset(thief,QA+"SwarmThief.prefab");Object.DestroyImmediate(thief);
            }
            if(!File.Exists(QA+"SwarmViewPlayer.prefab"))
            {
                var player=new GameObject("SwarmViewPlayer");player.AddComponent<NetworkObject>();
                player.AddComponent<PlayerHealth>();player.AddComponent<NetworkPlayerOwnership>();
                PrefabUtility.SaveAsPrefabAsset(player,QA+"SwarmViewPlayer.prefab");Object.DestroyImmediate(player);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Changed(PlayModeStateChange s)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(s==PlayModeStateChange.EnteredPlayMode){probe=Probe();deadline=Time.realtimeSinceStartup+150;EditorApplication.update+=Tick;}
        if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Pending,false);EditorApplication.Exit(SessionState.GetInt(Exit,1));}
    }
    static void Tick()
    {
        try
        {
            if(host)foreach(var obj in Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
                if(obj.IsSpawned&&obj.NetworkManager!=host)
                {foreach(var c in obj.GetComponentsInChildren<Collider>())c.enabled=false;foreach(var a in obj.GetComponentsInChildren<NavMeshAgent>())a.enabled=false;}
            if(Time.realtimeSinceStartup>deadline)throw new Exception("Swarm probe timed out");
            if(!probe.MoveNext())Finish(0);
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e+"\n");Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code)
    {
        EditorApplication.update-=Tick;if(generator)Call(generator,"ClearAngryGnomes");
        if(late)late.ClientManager.StopConnection();if(remote)remote.ClientManager.StopConnection();if(host){host.ClientManager.StopConnection();host.ServerManager.StopConnection(false);}
        if(nav.valid)nav.Remove();SessionState.SetInt(Exit,code);EditorApplication.ExitPlaymode();
    }
    static NetworkManager Manager(string name,PrefabObjects list)
    {
        var go=new GameObject(name);go.SetActive(false);var m=go.AddComponent<NetworkManager>();Set(m,"_persistence",NetworkManager.PersistenceType.AllowMultiple);Set(m,"_dontDestroyOnLoad",false);m.SpawnablePrefabs=list;go.SetActive(true);m.TransportManager.Transport.SetPort(7872);return m;
    }
    static AngryGnome[] ServerGnomes()=>generator.SpawnedAngryGnomes.Where(g=>g&&g.IsSpawned&&g.IsAlive).ToArray();
    static AngryGnome[] PeerGnomes(NetworkManager m)=>Object.FindObjectsByType<AngryGnome>(FindObjectsSortMode.None).Where(g=>g.IsSpawned&&g.NetworkManager==m).ToArray();
    static NetworkObject Spawn(NetworkObject prefab,Vector3 position){var o=Object.Instantiate(prefab,position,Quaternion.identity);host.ServerManager.Spawn(o);return o;}
    static GardenGnome Ornament(Vector3 pos)
    {
        var g=Object.Instantiate(ornamentSettings.Prefab,pos,Quaternion.identity);Set(g,"m_settings",ornamentSettings);g.SetGenerator(generator);host.ServerManager.Spawn(g.SpawnObject);return g;
    }
    static IEnumerator Probe()
    {
        Application.runInBackground=true;settings=AssetDatabase.LoadAssetAtPath<AngryGnomeSettings>(AuthorAngryGnomes.Settings);
        ornamentSettings=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GardenGnomeSettings>(AuthorGardenGnomes.Settings));
        Set(ornamentSettings,"m_railgunDropChance",0f); // Force the swarm branch; reward selection has a separate probe.
        new GameObject("QA audio listener").AddComponent<AudioListener>();
        var playerPrefab=AssetDatabase.LoadAssetAtPath<NetworkObject>(QA+"SwarmPlayer.prefab");var thiefPrefab=AssetDatabase.LoadAssetAtPath<NetworkObject>(QA+"SwarmThief.prefab");var normal=AssetDatabase.LoadAssetAtPath<GardenGnomeSettings>(AuthorGardenGnomes.Settings).Prefab.SpawnObject;
        var viewPrefab=AssetDatabase.LoadAssetAtPath<NetworkObject>(QA+"SwarmViewPlayer.prefab");
        var list=ScriptableObject.CreateInstance<SinglePrefabObjects>();foreach(var p in new[]{settings.Prefab.GetComponent<NetworkObject>(),normal,playerPrefab,thiefPrefab,viewPrefab})list.AddObject(p,false,false);
        host=Manager("Swarm host",list);yield return null;host.ServerManager.StartConnection();host.ClientManager.StartConnection();float until=Time.realtimeSinceStartup+20;
        while((!host.IsClientStarted||host.ServerManager.Clients.Count<1)&&Time.realtimeSinceStartup<until)yield return null;
        Check(host.IsServerStarted&&host.IsClientStarted,"Loopback host started");foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());
        remote=Manager("Swarm remote",list);yield return null;remote.ClientManager.StartConnection();until=Time.realtimeSinceStartup+15;while((!remote.IsClientStarted||host.ServerManager.Clients.Count<2)&&Time.realtimeSinceStartup<until)yield return null;
        Check(remote.IsClientStarted,"Second client connected");foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());
        var root=new GameObject("Suburbs swarm fixture");generator=root.AddComponent<NeighbourhoodGenerator>();generator.enabled=false;Set(generator,"m_generateOnStart",false);Set(generator,"m_createDeliveryNpc",false);
        Set(generator,"m_gridWidth",4);Set(generator,"m_gridHeight",4);Set(generator,"m_blockWidth",1);Set(generator,"m_blockHeight",1);Set(generator,"m_roadTileSize",10f);Set(generator,"m_minimumLocalX",-2);
        Prop(generator,"IsGenerationReady",true);Prop(generator,"CurrentSeed",27412);var config=Object.Instantiate(settings);Set(generator,"m_angryGnomeSettings",config);
        Rect playable=(Rect)Call(generator,"CalculatePlayableLocalBounds");
        var mesh=new Mesh();mesh.vertices=new[]{new Vector3(-200,0,-200),new Vector3(200,0,-200),new Vector3(-200,0,200),new Vector3(200,0,200)};mesh.triangles=new[]{0,2,1,1,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
        var ground=new GameObject("Terrain");var collider=ground.AddComponent<MeshCollider>();collider.sharedMesh=mesh;ground.AddComponent<GeneratedTerrainMesh>().Initialise(mesh,null);Set(generator,"m_generatedTerrainCollider",collider);
        var source=new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=mesh,transform=Matrix4x4.identity,area=0};
        // Match the reported failure: walkable woodland islands beyond an impassable perimeter.
        var sources=new System.Collections.Generic.List<NavMeshBuildSource>{source};
        foreach(float x in new[]{playable.xMin-1f,playable.xMax+1f})
        {
            var perimeterWall=GameObject.CreatePrimitive(PrimitiveType.Cube);perimeterWall.name="Woodland containment regression";perimeterWall.transform.position=new Vector3(x,2,0);perimeterWall.transform.localScale=new Vector3(.8f,4,400);
            sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=Matrix4x4.TRS(perimeterWall.transform.position,Quaternion.identity,Vector3.one),size=perimeterWall.transform.localScale,area=1});
        }
        var data=NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0),sources,new Bounds(Vector3.zero,new Vector3(400,10,400)),Vector3.zero,Quaternion.identity);nav=NavMesh.AddNavMeshData(data);
        Check(nav.valid&&NavMesh.SamplePosition(Vector3.zero,out _,1f,NavMesh.AllAreas),"Real navigable terrain is baked headlessly");
        foreach(float x in new[]{playable.xMin-30f,playable.xMax+30f})
        {
            Check(NavMesh.SamplePosition(new Vector3(x,0,0),out var outside,2f,NavMesh.AllAreas),"Forest side remains a walkable island behind the barrier");
            var blockedPath=new NavMeshPath();
            Check(!NavMesh.CalculatePath(outside.position,Vector3.zero,NavMesh.AllAreas,blockedPath)||blockedPath.status!=NavMeshPathStatus.PathComplete,"Containment prevents entry from the old forest spawn area");
        }
        var border=new GameObject("SideForest").AddComponent<NeighbourhoodBorderGenerator>();border.transform.SetParent(root.transform);Prop(generator,"GeneratedBorder",border);
        for(int i=0;i<10;i++)
        {
            var tree=GameObject.CreatePrimitive(PrimitiveType.Cylinder);tree.name=i%2==0?"Forest_Edge1_Test":"Forest_Edge3_Test";tree.transform.SetParent(border.transform);tree.transform.position=new Vector3(i%2==0?playable.xMax+30:playable.xMin-30,1,playable.yMin+(playable.height*(i+1)/11f));tree.transform.localScale=new Vector3(.4f,1,.4f);
        }
        Physics.SyncTransforms();var owner=Spawn(playerPrefab,Vector3.zero).GetComponent<PlayerHealth>();var innocent=Spawn(playerPrefab,new Vector3(3,0,0)).GetComponent<PlayerHealth>();yield return null;
        var views=Call(generator,"CaptureGnomeSpawnViews");
        bool Safe(Vector3 p,object snapshot)=> (bool)Call(generator,"IsGnomeSpawnPlayerSafe",p,.27f,.9f,owner,config,snapshot);
        Check(Safe(new Vector3(0,0,-20),views),"A distant position behind the target is accepted");
        Check(!Safe(new Vector3(0,0,20),views),"A position in front of the target is rejected");
        Check(!Safe(new Vector3(0,0,-14.9f),views),"Direct player clearance rejects a short distance even when a navigation route could be long");
        Check(!Safe(new Vector3(20,0,-2),views),"A bent line cannot put a follower outside the rear cone");
        innocent.transform.position=new Vector3(0,0,-19);
        Check(!Safe(new Vector3(0,0,-20),Call(generator,"CaptureGnomeSpawnViews")),"Clearance protects an uninvolved player beside the spawn");
        innocent.transform.position=new Vector3(3,0,0);

        // Exercise the real ownership RPC from the second client, independently of body facing.
        var viewer=Spawn(viewPrefab,new Vector3(3,0,0));
        var viewOwner=viewer.GetComponent<NetworkPlayerOwnership>();
        Check(!viewOwner.TryGetServerSpawnView(out _,out _,out _),"Missing remote camera data is unavailable");
        Check(Call(generator,"CaptureGnomeSpawnViews")==null,"Unknown camera data blocks the entire summon");
        viewer.GiveOwnership(host.ServerManager.Clients.Values.First(c=>c.ClientId!=host.ClientManager.Connection.ClientId));
        NetworkPlayerOwnership remoteView=null;
        until=Time.realtimeSinceStartup+8;
        while(remoteView==null&&Time.realtimeSinceStartup<until)
        {
            remoteView=Object.FindObjectsByType<NetworkPlayerOwnership>(FindObjectsSortMode.None)
                .FirstOrDefault(v=>v.IsSpawned&&v.NetworkManager==remote&&v.ObjectId==viewer.ObjectId&&v.IsOwner);
            yield return null;
        }
        Check(remoteView!=null,"Remote owner received the camera reporting fixture");
        Vector3 eye=new Vector3(3,1.5f,0);
        Call(remoteView,"ReportSpawnViewServerRpc",eye,Quaternion.Euler(0,180,0),60f,16f/9f,1000f);
        until=Time.realtimeSinceStartup+3;
        while(!viewOwner.TryGetServerSpawnView(out _,out _,out _)&&Time.realtimeSinceStartup<until)yield return null;
        Check(viewOwner.TryGetServerSpawnView(out var reportedEye,out var reportedForward,out var planes)&&
            Vector3.Distance(eye,reportedEye)<.01f&&reportedForward.z<-.99f,"Camera pose arrives through the owning client's RPC");
        Check(GeometryUtility.TestPlanesAABB(planes,new Bounds(new Vector3(0,.45f,-20),Vector3.one)),"Reported camera frustum faces backward independently of the body");
        Check(!Safe(new Vector3(0,0,-20),Call(generator,"CaptureGnomeSpawnViews")),"A rear spawn visible to another player's camera is rejected");
        float received=(float)Get(viewOwner,"m_spawnViewReceivedAt");
        Call(remoteView,"ReportSpawnViewServerRpc",eye,Quaternion.identity,float.NaN,1f,1000f);
        yield return null;yield return null;
        Check((float)Get(viewOwner,"m_spawnViewReceivedAt")==received,"Invalid camera reports cannot refresh the safe-spawn snapshot");
        Set(viewOwner,"m_spawnViewReceivedAt",Time.unscaledTime-1f);
        Check(Call(generator,"CaptureGnomeSpawnViews")==null,"Stale camera data blocks summons instead of using body facing");
        host.ServerManager.Despawn(viewer);yield return null;

        innocent.transform.rotation=Quaternion.Euler(0,180,0);
        generator.SummonGnomeSwarm(Vector3.zero,owner);
        Check(ServerGnomes().Length==0,"Conflicting player views skip the whole wave without an unsafe fallback");
        innocent.transform.rotation=Quaternion.identity;
        var ornament=Ornament(new Vector3(0,0,1));var weapon=owner.GetComponent<PlayerWeaponController>();Call(weapon,"ApplyPunchImpactServer",false);
        Check(ornament.IsBroken,"Player punch shatters the ornament and carries attacker attribution");
        int count=ServerGnomes().Length;Check(count>=5&&count<=10,"One shatter produces 5-10 angry gnomes");
        Check(ServerGnomes().All(g=>g.Target==owner.NetworkObject),"Every summoned gnome targets the responsible player, not a nearby innocent");
        var trees=border.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Forest_")).ToArray();
        Check(ServerGnomes().All(g=>
        {
            Vector3 point=generator.WorldToMapLocal(g.transform.position);
            float edge=Mathf.Min(point.x-playable.xMin,playable.xMax-point.x);
            return edge>=config.SuburbsEdgeInset-.01f&&
                point.z>=playable.yMin+config.SuburbsEdgeInset-.01f&&point.z<=playable.yMax-config.SuburbsEdgeInset+.01f;
        }),"Every line member spawns inside the playable boundary, in front of the barrier");
        var wave=ServerGnomes();
        var initialPositions=wave.Select(g=>g.transform.position).ToArray();
        float leadDistance=Vector3.Distance(wave[0].transform.position,owner.transform.position);
        Check(leadDistance>=config.ArrivalDistance.x-.1f&&leadDistance<=config.ArrivalDistance.y+.1f,"Leader spawns at the configured arrival distance on open terrain");
        Check(wave.All(g=>Safe(g.transform.position,Call(generator,"CaptureGnomeSpawnViews"))),"Every spawned line member satisfies direct clearance and rear-view rules");
        Check(wave.All(g=>Mathf.Approximately(g.GetComponent<NavMeshAgent>().speed,4.2f)),"Every gnome retains the existing 4.2 m/s running speed");
        for(int i=1;i<wave.Length;i++)
        {
            Check(Mathf.Abs(Vector3.Distance(wave[i-1].transform.position,wave[i].transform.position)-config.LineSpacing)<.1f,"Wave is placed in single file with configured spacing");
            var args=new object[]{owner,Vector3.zero};
            Check((bool)typeof(AngryGnome).GetMethod("TryLineDestination",Private).Invoke(wave[i],args),"Follower uses its predecessor's route");
            Check(Vector3.Distance((Vector3)args[1],wave[i].transform.position)<.15f,"Seeded breadcrumbs preserve the initial queue spacing");
        }
        Check(ServerGnomes().All(g=>{var p=new NavMeshPath();return NavMesh.CalculatePath(g.transform.position,owner.transform.position,NavMesh.AllAreas,p)&&p.status==NavMeshPathStatus.PathComplete;}),"All gnomes have a complete path into the suburbs despite disconnected woodland islands");
        until=Time.realtimeSinceStartup+8;while(PeerGnomes(remote).Length<count&&Time.realtimeSinceStartup<until)yield return null;
        Check(PeerGnomes(remote).Length==count&&PeerGnomes(remote).All(g=>!g.GetComponent<NavMeshAgent>().enabled),"Swarm replicates once; clients do not run navigation");
        var first=ServerGnomes()[0];float before=Vector3.Distance(first.transform.position,owner.transform.position);until=Time.realtimeSinceStartup+1;while(Time.realtimeSinceStartup<until)yield return null;
        Check(first&&Vector3.Distance(first.transform.position,owner.transform.position)<before-.2f,"Angry gnome navigates toward the responsible player");
        bool FollowersAdvanced()=>ServerGnomes().Skip(1).All(g=>Vector3.Distance(g.transform.position,owner.transform.position)<Vector3.Distance(initialPositions[Array.IndexOf(wave,g)],owner.transform.position)-.2f);
        // Let movement propagate through the whole queue rather than requiring every tail member to move in one second.
        until=Time.realtimeSinceStartup+4;while(!FollowersAdvanced()&&Time.realtimeSinceStartup<until)yield return null;
        Check(FollowersAdvanced(),"All followers advance with the leader; movement="+string.Join(",",wave.Select(g=>(Vector3.Distance(initialPositions[Array.IndexOf(wave,g)],owner.transform.position)-Vector3.Distance(g.transform.position,owner.transform.position)).ToString("F2"))));
        var mirrored=PeerGnomes(remote).First(g=>g.NetworkObject.ObjectId==first.NetworkObject.ObjectId);
        Check(Vector3.Distance(mirrored.transform.position,first.transform.position)<2f,"Clients receive the server's moving gnome transform");
        Check(mirrored.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("AngryCharge_Run"),"Remote client plays the authored angry charge animation");
        Check(first.GetComponentInChildren<GnomeRunSmoke>().GetComponent<ParticleSystem>().particleCount>0,"Running host gnomes produce smoke");
        Check(mirrored.GetComponentInChildren<GnomeRunSmoke>().GetComponent<ParticleSystem>().particleCount>0,"Remote clients produce smoke from replicated running movement");
        foreach(var g in ServerGnomes().Skip(1))g.GetComponent<NavMeshAgent>().isStopped=true;
        // Freeze the rest during the exact-damage probe without changing production damage rules.
        foreach(var g in ServerGnomes().Skip(1))g.enabled=false;
        first.GetComponent<NavMeshAgent>().Warp(owner.transform.position+Vector3.forward*.9f);Physics.SyncTransforms();float health=owner.CurrentHealth;
        until=Time.realtimeSinceStartup+5;while(owner.CurrentHealth==health&&Time.realtimeSinceStartup<until)yield return null;
        Check(Mathf.Abs(owner.CurrentHealth-(health-2f))<.001f,"Successful melee impact removes exactly 2 player health");
        first.enabled=false;
        until=Time.realtimeSinceStartup+2;while(!Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(a=>a.name.Contains("PunchVoice"))&&Time.realtimeSinceStartup<until)yield return null;
        Check(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(a=>a.name.Contains("PunchVoice")),"Gnome melee emits the existing player's PunchVoice audio");
        Call(generator,"ClearAngryGnomes");yield return null;

        var smokeFixture=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/VFX/GnomeRunSmoke.prefab"));
        var effect=smokeFixture.GetComponent<GnomeRunSmoke>();var particles=smokeFixture.GetComponent<ParticleSystem>();
        effect.Present(true);int smokeFrame=Time.frameCount;while(Time.frameCount==smokeFrame)yield return null;
        for(int i=0;i<8;i++){smokeFixture.transform.position+=Vector3.right*.15f;smokeFrame=Time.frameCount;while(Time.frameCount==smokeFrame)yield return null;}
        Check(particles.particleCount>0,"Distance-based emission produces puffs while running");
        particles.Pause(false);var puffBuffer=new ParticleSystem.Particle[24];particles.GetParticles(puffBuffer);var puffPosition=puffBuffer[0].position;
        smokeFixture.transform.position+=Vector3.right;particles.GetParticles(puffBuffer);
        Check(Vector3.Distance(puffPosition,puffBuffer[0].position)<.0001f,"Moving the emitter leaves existing puffs behind in world space");
        particles.Play(false);effect.Present(false);smokeFrame=Time.frameCount;while(Time.frameCount==smokeFrame)yield return null;int stoppedCount=particles.particleCount;
        for(int i=0;i<3;i++){smokeFixture.transform.position+=Vector3.right*.4f;smokeFrame=Time.frameCount;while(Time.frameCount==smokeFrame)yield return null;}
        Check(particles.particleCount<=stoppedCount,"Idle or attacking gnomes stop producing new smoke");
        particles.Simulate(1f,false,false);Check(particles.particleCount==0,"Existing smoke fades completely after stopping");
        effect.Present(true);smokeFixture.transform.position+=Vector3.right*10f;smokeFrame=Time.frameCount;while(Time.frameCount==smokeFrame)yield return null;
        Check(particles.particleCount==0,"Teleporting does not create a smoke streak");
        effect.Present(true);smokeFixture.transform.position+=Vector3.right*.5f;smokeFrame=Time.frameCount;while(Time.frameCount==smokeFrame)yield return null;
        smokeFixture.SetActive(false);Check(particles.particleCount==0,"Disabling or despawning clears smoke");Object.Destroy(smokeFixture);

        generator.SummonGnomeSwarm(Vector3.zero,owner);
        var replacementWave=ServerGnomes();
        Check(replacementWave.Length>=5,"Replacement wave is available for formation recovery checks");
        replacementWave[0].ApplyDamageServer(100,Vector3.forward);
        var promotionArgs=new object[]{owner,Vector3.zero};
        Check(!(bool)typeof(AngryGnome).GetMethod("TryLineDestination",Private).Invoke(replacementWave[1],promotionArgs),"First surviving follower takes the lead after leader destruction");
        promotionArgs=new object[]{owner,Vector3.zero};
        Check((bool)typeof(AngryGnome).GetMethod("TryLineDestination",Private).Invoke(replacementWave[2],promotionArgs),"Remaining followers reconnect to the surviving leader");
        replacementWave[2].GetComponent<NavMeshAgent>().Warp(owner.transform.position+Vector3.forward*3f);
        promotionArgs=new object[]{owner,Vector3.zero};
        Check(!(bool)typeof(AngryGnome).GetMethod("TryLineDestination",Private).Invoke(replacementWave[2],promotionArgs),"Gnomes leave the line within four metres to attack freely");
        Call(generator,"ClearAngryGnomes");yield return null;

        var breaker=Spawn(thiefPrefab,new Vector3(0,0,8)).GetComponent<ThiefHealth>();var nearby=Spawn(thiefPrefab,new Vector3(0,0,6)).GetComponent<ThiefHealth>();yield return null;
        var broken=Ornament(new Vector3(0,0,9));var agent=breaker.GetComponent<NavMeshAgent>();agent.enabled=true;agent.Warp(new Vector3(0,0,7.7f));agent.SetDestination(new Vector3(0,0,12));
        until=Time.realtimeSinceStartup+5;while(broken&&!broken.IsBroken&&Time.realtimeSinceStartup<until)yield return null;
        Check(!broken||broken.IsBroken,"Running NavMesh thief physically shatters a normal gnome");
        agent.isStopped=true;
        Check(ServerGnomes().Length>=5&&ServerGnomes().All(g=>g.Target==breaker.NetworkObject&&g.HuntsThieves),"Thief collision summons a thief-hunting wave locked to the breaker");
        var hunter=ServerGnomes()[0];foreach(var g in ServerGnomes().Skip(1))g.enabled=false;
        hunter.GetComponent<NavMeshAgent>().Warp(breaker.transform.position+Vector3.right*.9f);Physics.SyncTransforms();float thiefHealth=breaker.CurrentHealth;
        until=Time.realtimeSinceStartup+5;while(breaker.CurrentHealth==thiefHealth&&Time.realtimeSinceStartup<until)yield return null;
        Check(Mathf.Abs(breaker.CurrentHealth-(thiefHealth-2f))<.001f,"Melee removes exactly 2 thief health");
        host.ServerManager.Despawn(breaker.NetworkObject);until=Time.realtimeSinceStartup+3;while(hunter.Target!=nearby.NetworkObject&&Time.realtimeSinceStartup<until)yield return null;
        Check(hunter.Target==nearby.NetworkObject,"After the breaker disappears, hunters select a nearby thief instead of a player");
        // A wall must prevent melee damage during the authored wind-up.
        hunter.GetComponent<NavMeshAgent>().Warp(nearby.transform.position+Vector3.right*.9f);var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=nearby.transform.position+new Vector3(.45f,.8f,0);wall.transform.localScale=new Vector3(.1f,1.6f,2);
        hunter.GetComponent<NavMeshAgent>().isStopped=true;nearby.enabled=false;float safe=nearby.CurrentHealth;
        Physics.SyncTransforms();Check(!(bool)Call(hunter,"HasLineOfSight",nearby),"Melee line of sight rejects intervening walls");Object.Destroy(wall);
        hunter.ApplyDamageServer(100,Vector3.forward);Check(!hunter||!hunter.IsSpawned,"Player attacks immediately shatter and despawn angry gnomes");
        Call(generator,"ClearAngryGnomes");yield return null;
        Set(config,"m_maximumActive",6);generator.SummonGnomeSwarm(Vector3.zero,owner);generator.SummonGnomeSwarm(Vector3.zero,owner);Check(ServerGnomes().Length==6,"Global active cap prevents repeated shatters from flooding the map");
        late=Manager("Swarm late joiner",list);yield return null;late.ClientManager.StartConnection();until=Time.realtimeSinceStartup+15;while((!late.IsClientStarted||host.ServerManager.Clients.Count<3)&&Time.realtimeSinceStartup<until)yield return null;
        foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());until=Time.realtimeSinceStartup+8;while(PeerGnomes(late).Length<6&&Time.realtimeSinceStartup<until)yield return null;
        Check(PeerGnomes(late).Length==6&&PeerGnomes(late).All(g=>g.Target!=null),"Late joiner receives live swarm and target state without replaying shatters");
        Call(generator,"ClearAngryGnomes");yield return null;
        Set(config,"m_spawnCount",Vector2Int.zero);generator.SummonGnomeSwarm(Vector3.zero,owner);Check(ServerGnomes().Length==0,"Zero configured count disables summons");
        Set(config,"m_spawnCount",new Vector2Int(5,10));Call(generator,"ClearAngryGnomes");foreach(var t in trees)Object.Destroy(t.gameObject);yield return null;
        generator.SummonGnomeSwarm(Vector3.zero,owner);Check(ServerGnomes().Length>=5,"Nearby line spawning works without distant woodland trees");
        Check(innocent.CurrentHealth==innocent.MaximumHealth,"Uninvolved nearby player is never selected or damaged");
        File.AppendAllText(Report,"PASS: nearby single-file arrivals, formation recovery, thief priority, exact damage, shared audio and networking verified.\n");
    }
}
