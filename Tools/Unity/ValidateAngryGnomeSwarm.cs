using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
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
        Directory.CreateDirectory("Logs");File.WriteAllText(Report,"Headless angry gnome forest spawning, attribution, navigation, melee and networking\n");
        try
        {
            settings=AssetDatabase.LoadAssetAtPath<AngryGnomeSettings>(AuthorAngryGnomes.Settings);
            Check(settings&&settings.Prefab&&settings.SpawnCount==new Vector2Int(5,10),"Serialized default wave count is inclusive 5-10");
            Check(AngryGnome.MeleeDamage==2f,"Melee damage is fixed at 2");
            var prefab=settings.Prefab;var s=new SerializedObject(prefab.GetComponent<NetworkTransform>());Check(!s.FindProperty("_clientAuthoritative").boolValue,"Saved movement is server authoritative");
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
        var list=ScriptableObject.CreateInstance<SinglePrefabObjects>();foreach(var p in new[]{settings.Prefab.GetComponent<NetworkObject>(),normal,playerPrefab,thiefPrefab})list.AddObject(p,false,false);
        host=Manager("Swarm host",list);yield return null;host.ServerManager.StartConnection();host.ClientManager.StartConnection();float until=Time.realtimeSinceStartup+20;
        while((!host.IsClientStarted||host.ServerManager.Clients.Count<1)&&Time.realtimeSinceStartup<until)yield return null;
        Check(host.IsServerStarted&&host.IsClientStarted,"Loopback host started");foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());
        remote=Manager("Swarm remote",list);yield return null;remote.ClientManager.StartConnection();until=Time.realtimeSinceStartup+15;while((!remote.IsClientStarted||host.ServerManager.Clients.Count<2)&&Time.realtimeSinceStartup<until)yield return null;
        Check(remote.IsClientStarted,"Second client connected");foreach(var c in host.ServerManager.Clients.Values)host.SceneManager.AddConnectionToScene(c,SceneManager.GetActiveScene());
        var root=new GameObject("Suburbs swarm fixture");generator=root.AddComponent<NeighbourhoodGenerator>();generator.enabled=false;Set(generator,"m_generateOnStart",false);Set(generator,"m_createDeliveryNpc",false);
        Set(generator,"m_gridWidth",2);Set(generator,"m_gridHeight",2);Set(generator,"m_blockWidth",1);Set(generator,"m_blockHeight",1);Set(generator,"m_roadTileSize",10f);Set(generator,"m_minimumLocalX",-2);
        Prop(generator,"IsGenerationReady",true);Prop(generator,"CurrentSeed",27412);var config=Object.Instantiate(settings);Set(generator,"m_angryGnomeSettings",config);
        Rect playable=(Rect)Call(generator,"CalculatePlayableLocalBounds");
        var mesh=new Mesh();mesh.vertices=new[]{new Vector3(-80,0,-80),new Vector3(80,0,-80),new Vector3(-80,0,80),new Vector3(80,0,80)};mesh.triangles=new[]{0,2,1,1,2,3};mesh.RecalculateNormals();mesh.RecalculateBounds();
        var ground=new GameObject("Terrain");var collider=ground.AddComponent<MeshCollider>();collider.sharedMesh=mesh;ground.AddComponent<GeneratedTerrainMesh>().Initialise(mesh,null);Set(generator,"m_generatedTerrainCollider",collider);
        var source=new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=mesh,transform=Matrix4x4.identity,area=0};
        var data=NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0),new System.Collections.Generic.List<NavMeshBuildSource>{source},new Bounds(Vector3.zero,new Vector3(160,10,160)),Vector3.zero,Quaternion.identity);nav=NavMesh.AddNavMeshData(data);
        Check(nav.valid&&NavMesh.SamplePosition(Vector3.zero,out _,1f,NavMesh.AllAreas),"Real navigable terrain is baked headlessly");
        var border=new GameObject("SideForest").AddComponent<NeighbourhoodBorderGenerator>();border.transform.SetParent(root.transform);Prop(generator,"GeneratedBorder",border);
        for(int i=0;i<10;i++)
        {
            var tree=GameObject.CreatePrimitive(PrimitiveType.Cylinder);tree.name=i%2==0?"Forest_Edge1_Test":"Forest_Edge3_Test";tree.transform.SetParent(border.transform);tree.transform.position=new Vector3(i%2==0?playable.xMax+4:playable.xMin-4,1,playable.yMin+(playable.height*(i+1)/11f));tree.transform.localScale=new Vector3(.4f,1,.4f);
        }
        Physics.SyncTransforms();var owner=Spawn(playerPrefab,Vector3.zero).GetComponent<PlayerHealth>();var innocent=Spawn(playerPrefab,new Vector3(3,0,0)).GetComponent<PlayerHealth>();yield return null;
        var ornament=Ornament(new Vector3(0,0,1));var weapon=owner.GetComponent<PlayerWeaponController>();Call(weapon,"ApplyPunchImpactServer",false);
        Check(ornament.IsBroken,"Player punch shatters the ornament and carries attacker attribution");
        int count=ServerGnomes().Length;Check(count>=5&&count<=10,"One shatter produces 5-10 angry gnomes");
        Check(ServerGnomes().All(g=>g.Target==owner.NetworkObject),"Every summoned gnome targets the responsible player, not a nearby innocent");
        var trees=border.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Forest_")).ToArray();
        Check(ServerGnomes().All(g=>trees.Min(t=>Vector3.Distance(t.position,g.transform.position))<=config.MaximumTreeDistance+1),"All spawns come from the side-tree canopy area");
        until=Time.realtimeSinceStartup+8;while(PeerGnomes(remote).Length<count&&Time.realtimeSinceStartup<until)yield return null;
        Check(PeerGnomes(remote).Length==count&&PeerGnomes(remote).All(g=>!g.GetComponent<NavMeshAgent>().enabled),"Swarm replicates once; clients do not run navigation");
        var first=ServerGnomes()[0];float before=Vector3.Distance(first.transform.position,owner.transform.position);until=Time.realtimeSinceStartup+1;while(Time.realtimeSinceStartup<until)yield return null;
        Check(first&&Vector3.Distance(first.transform.position,owner.transform.position)<before-.2f,"Angry gnome navigates toward the responsible player");
        var mirrored=PeerGnomes(remote).First(g=>g.NetworkObject.ObjectId==first.NetworkObject.ObjectId);
        Check(Vector3.Distance(mirrored.transform.position,first.transform.position)<2f,"Clients receive the server's moving gnome transform");
        Check(mirrored.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("AngryCharge_Run"),"Remote client plays the authored angry charge animation");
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
        generator.SummonGnomeSwarm(Vector3.zero,owner);Check(ServerGnomes().Length==0,"No trees means no arbitrary in-street replacement spawns");
        Check(innocent.CurrentHealth==innocent.MaximumHealth,"Uninvolved nearby player is never selected or damaged");
        File.AppendAllText(Report,"PASS: normal destruction, forest wave spawning, thief priority, exact damage, shared audio and networking verified.\n");
    }
}
