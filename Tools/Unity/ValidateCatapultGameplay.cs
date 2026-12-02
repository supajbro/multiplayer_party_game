using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.ProceduralGeneration;
using CouchGuys.Player;
using CouchGuys.Gameplay.Couch;
using FishNet.Managing;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateCatapultGameplay
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const string Result="Logs/CatapultGameplayValidation.txt",Pending="CatapultGameplay.Pending";
    static IEnumerator routine;static double deadline;static NetworkManager host;static bool failed;
    static ValidateCatapultGameplay(){EditorApplication.playModeStateChanged+=State;}
    static void Check(bool ok,string text){File.AppendAllText(Result,(ok?"PASS ":"FAIL ")+text+"\n");if(!ok)throw new Exception(text);}
    static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,Flags).Invoke(obj,args);
    static void Field(object obj,string name,object value)=>obj.GetType().GetField(name,Flags).SetValue(obj,value);
    static IEnumerator Wait(float seconds){float end=Time.time+seconds;while(Time.time<end)yield return null;}
    public static void Terrain()
    {
        try
        {
            File.WriteAllText(Result,"Golden Couch Catapult integration validation\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Suburbs QA");var generator=root.AddComponent<NeighbourhoodGenerator>();Field(generator,"m_generateOnStart",false);
            var region=AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AuthorGoldenCouchCatapultGameplay.PrefabPath);
            Check(prefab!=null && prefab.GetComponent<GoldenCouchCatapult>()!=null,"saved prefab resolves");
            Check(prefab.GetComponentsInChildren<Collider>().Count(c=>!c.isTrigger)>=15,"saved boarding, base, stairs and jump colliders");
            Check(Resources.Load<GoldenCouchCatapultSettings>("GoldenCouchCatapultSettings").Prefab==prefab,"resource configuration references saved prefab");
            Vector3? previous=null;bool varied=false;
            foreach(int seed in new[]{72139,38107,95123})
            {
                generator.Generate(region,seed);
                Check(generator.LastValidationSucceeded && generator.IsGenerationReady,"suburbs layout validated for seed "+seed);
                var catapults=root.GetComponentsInChildren<GoldenCouchCatapult>();
                Check(catapults.Length==1,"exactly one catapult for seed "+seed);
                var cat=catapults[0];var zone=generator.GetProgressionZone(cat.transform.position);
                Check(zone==SuburbZone.Easy || zone==SuburbZone.Medium,"easy/medium zone: "+zone);
                foreach(var lot in generator.GeneratedLots)
                    Check(!generator.IsInCatapultBlock(lot.transform.position),"lot outside reserved block");
                var other=root.GetComponentsInChildren<Renderer>().Where(r=>!r.transform.IsChildOf(cat.transform) &&
                    !r.GetComponentInParent<GeneratedTerrainMesh>() && !r.name.Contains("Ground") && !r.name.Contains("GrassChunk") &&
                    !r.name.Contains("Distant") && !r.name.Contains("Border"));
                Check(!other.Any(r=>generator.IsInCatapultBlock(r.bounds.center)),"no houses, parks or other rendered objects inside reserved block");
                if(previous.HasValue && Vector3.Distance(previous.Value,cat.transform.position)>2)varied=true;
                previous=cat.transform.position;
                File.AppendAllText(Result,$"SITE requested={seed} actual={generator.CurrentSeed} position={cat.transform.position} zone={zone}\n");
            }
            Check(varied,"different seeds select different catapult blocks");
            var final=generator.SpawnedCatapult;Physics.SyncTransforms();
            for(int i=1;i<=5;i++)
            {
                var step=final.transform.Find("Jump step "+i);Check(step!=null,"saved jump step "+i);
                float top=step.localPosition.y+step.localScale.y*.5f;
                Check(i==1?top<=1.2f:top-(final.transform.Find("Jump step "+(i-1)).localPosition.y+final.transform.Find("Jump step "+(i-1)).localScale.y*.5f)<=1.2f,"step rise reachable with standard jump");
            }
            foreach(float heading in new[]{0f,91f,217f})
            {
                Vector3 velocity=GoldenCouchCatapultSettings.CalculateVelocity(30,45,heading,-25);
                Check(Mathf.Abs(Vector3.ProjectOnPlane(velocity,Vector3.up).magnitude*(2*velocity.y/25)-30)<.001f,"30m level-ground ballistics at heading "+heading);
            }
            var camera=new GameObject("Suburbs screenshot camera").AddComponent<Camera>();camera.fieldOfView=48;camera.farClipPlane=1500;camera.clearFlags=CameraClearFlags.Skybox;
            ShaderUtil.allowAsyncCompilation=false;
            Capture(camera,final.transform.position+new Vector3(12,10,16),final.transform.position+Vector3.up*2,"Logs/Suburbs_Catapult.png");
            Capture(camera,final.transform.position+new Vector3(57,46,66),final.transform.position,"Logs/Suburbs_BlockOverview.png");
            Object.DestroyImmediate(root);Object.DestroyImmediate(camera.gameObject);
            SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
        }
        catch(Exception e){File.AppendAllText(Result,e+"\n");Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void PhysicsOnly()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        AuditAlignment(false);
        SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
    }
    public static void Screenshots()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Suburbs final screenshot");var generator=root.AddComponent<NeighbourhoodGenerator>();Field(generator,"m_generateOnStart",false);
            generator.Generate(AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset"),95123);
            Check(generator.LastValidationSucceeded && root.GetComponentsInChildren<GoldenCouchCatapult>().Length==1,"final screenshot uses validated suburbs terrain and one prefab");
            var cat=generator.SpawnedCatapult;var camera=new GameObject("Camera").AddComponent<Camera>();camera.fieldOfView=48;camera.farClipPlane=1500;camera.clearFlags=CameraClearFlags.Skybox;ShaderUtil.allowAsyncCompilation=false;
            Capture(camera,cat.transform.position+new Vector3(-13,11,18),cat.transform.position+Vector3.up*2,"Logs/Suburbs_Catapult.png");
            Capture(camera,cat.transform.position+new Vector3(57,46,66),cat.transform.position,"Logs/Suburbs_BlockOverview.png");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void CheckAlignment() => AuditAlignment(true);
    static void AuditAlignment(bool exit)
    {
        var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorGoldenCouchCatapultGameplay.PrefabPath));
        var renderer=root.GetComponentInChildren<SkinnedMeshRenderer>();var mesh=renderer.sharedMesh;
        Vector3 couch=root.transform.InverseTransformPoint(root.GetComponentsInChildren<Transform>().Single(t=>t.name=="Couch").position);
        var back=mesh.vertices.Select(v=>root.transform.InverseTransformPoint(renderer.transform.TransformPoint(v))-couch).Where(v=>Mathf.Abs(v.x)<1.5f && v.y>.95f).ToArray();
        float backZ=back.Average(v=>v.z);
        File.AppendAllText(Result,$"ALIGNMENT couch={couch} high central backrest mean z={backZ}\n");
        var backHull=root.transform.Find("Back collision").GetComponent<BoxCollider>();
        Check(backZ>.3f && backHull.center.z-couch.z>.3f,"back collision matches the rendered backrest side");
        var velocity=GoldenCouchCatapultSettings.CalculateVelocity(30,45,0,-25,4.1f);
        float landing=(velocity.y+Mathf.Sqrt(velocity.y*velocity.y+2*25*4.1f))/25;
        Check(Mathf.Abs(Vector3.ProjectOnPlane(velocity,Vector3.up).magnitude*landing-30)<.001f,"configured 30m range accounts for the raised couch height");
        Object.DestroyImmediate(root);if(exit)EditorApplication.Exit(0);
    }
    static void Capture(Camera camera,Vector3 position,Vector3 target,string path)
    {
        camera.transform.position=position;camera.transform.LookAt(target);
        var rt=new RenderTexture(1600,1000,24);camera.targetTexture=rt;camera.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(1600,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1000),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
        RenderTexture.active=old;camera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);
    }
    static void State(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending,false))
        {SessionState.SetBool(Pending,false);routine=PhysicsProbe();deadline=EditorApplication.timeSinceStartup+80;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Pending+".Done",false))
        {SessionState.SetBool(Pending+".Done",false);EditorApplication.Exit(SessionState.GetBool(Pending+".Failed",true)?1:0);}
    }
    static void Tick()
    {
        try{if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException();if(routine.MoveNext())return;Finish();}
        catch(Exception e){failed=true;File.AppendAllText(Result,e+"\n");Debug.LogException(e);Finish();}
    }
    static void Finish()
    {
        EditorApplication.update-=Tick;if(host!=null){host.ClientManager.StopConnection();host.ServerManager.StopConnection(false);}
        SessionState.SetBool(Pending+".Done",true);SessionState.SetBool(Pending+".Failed",failed);EditorApplication.ExitPlaymode();
    }
    static IEnumerator PhysicsProbe()
    {
        // Manually advance nested timing with simple wall-clock yielding in this probe.
        Application.runInBackground=true;Time.timeScale=1;
        Vector3 origin=new Vector3(20000,0,20000);
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=origin-Vector3.up*.5f;floor.transform.localScale=new Vector3(200,1,200);
        var boot=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab"));
        host=boot.GetComponentInChildren<NetworkManager>();Object.DestroyImmediate(host.GetComponent<CouchGuys.Networking.NeighbourhoodPlayerSpawner>());
        yield return null;
        host.TransportManager.Transport.SetPort(7797);host.ServerManager.StartConnection();host.ClientManager.StartConnection();
        float until=Time.realtimeSinceStartup+20;
        while((!host.IsClientStarted || host.ServerManager.Clients.Count==0)&&Time.realtimeSinceStartup<until)yield return null;
        Check(host.IsClientStarted && host.ServerManager.Clients.Count>0,"FishNet host connected");
        var owner=host.ServerManager.Clients.Values.First();host.SceneManager.AddConnectionToScene(owner,SceneManager.GetActiveScene());
        var couchObject=Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Couch.prefab"),origin+Vector3.up*8,Quaternion.identity);host.ServerManager.Spawn(couchObject);
        var couch=couchObject.GetComponent<CouchCarryController>();couch.AssignDeliveryServer(987);
        var playerObject=Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Players/Player.prefab"),origin+new Vector3(0,8,1),Quaternion.identity);host.ServerManager.Spawn(playerObject,owner);
        var motor=playerObject.GetComponent<ThirdPersonPlayerController>();var carrier=playerObject.GetComponent<PlayerCouchCarrier>();
        float wait=Time.time+.6f;while(Time.time<wait)yield return null;
        playerObject.GetComponent<CouchGuys.Input.PlayerInputReader>().enabled=false;
        var cc=playerObject.GetComponent<CharacterController>();cc.enabled=false;
        var point=couch.GetPoint(0);playerObject.transform.position=point.transform.position+Vector3.forward*.45f-Vector3.up*.45f;playerObject.transform.LookAt(new Vector3(point.transform.position.x,playerObject.transform.position.y,point.transform.position.z));cc.enabled=true;motor.enabled=true;
        var grab=typeof(CouchCarryController).GetMethod("TryGrabPointServer",Flags,null,new[]{typeof(PlayerCouchCarrier),typeof(int)},null);
        Check((bool)grab.Invoke(couch,new object[]{carrier,0}),"player holds a normal couch before launch");
        var velocity=GoldenCouchCatapultSettings.CalculateVelocity(30,45,70,motor.Gravity);
        var prop=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorGoldenCouchCatapultGameplay.PrefabPath),origin+Vector3.right*40,Quaternion.identity).GetComponent<GoldenCouchCatapult>();
        prop.enabled=false;
        prop.LaunchZone.transform.position=cc.bounds.center-prop.LaunchZone.center;
        Physics.SyncTransforms();Call(prop,"LaunchPlayers",70f,45f,30f);
        Check(couch.CatapultInFlight,"prefab launch-zone detection launches a carried couch coherently");
        float releaseWait=Time.time+.4f;while(Time.time<releaseWait)yield return null;
        File.AppendAllText(Result,$"FLIGHT grip={carrier.IsCarrying} motor={motor.CatapultInFlight} couch={couch.CatapultInFlight} enabled={motor.enabled} owner={playerObject.IsOwner}\n");
        Check(carrier.IsCarrying && motor.CatapultInFlight && couch.CatapultInFlight,"grip retained and owner motor entered flight");
        Vector3 start=playerObject.transform.position,last=start;float worstBackstep=0,largestSeparation=0;var direction=Vector3.ProjectOnPlane(velocity,Vector3.up).normalized;
        float end=Time.time+1;
        while(Time.time<end)
        {
            Vector3 pos=playerObject.transform.position;worstBackstep=Mathf.Min(worstBackstep,Vector3.Dot(pos-last,direction));last=pos;
            largestSeparation=Mathf.Max(largestSeparation,Vector3.Distance(pos+Vector3.up*.45f,point.transform.position));yield return null;
        }
        Check(Vector3.Dot(last-start,direction)>8 && worstBackstep>-.04f,"single ballistic flight moves forward without backward correction jitter");
        Check(carrier.IsCarrying && largestSeparation<1.5f,"carried couch remains attached throughout flight; max separation "+largestSeparation);
        Check(!(bool)Call(motor,"TryLaunchFromCatapult",velocity,5f,4f,0d),"player cooldown prevents repeated launch impulses");
        // Exercise the saved jump route with the actual player capsule dimensions,
        // walk speed and standard 1.2m jump, without assistance or teleporting mid-jump.
        var access=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorGoldenCouchCatapultGameplay.PrefabPath),origin+new Vector3(45,0,45),Quaternion.identity);
        access.GetComponent<GoldenCouchCatapult>().enabled=false;
        var walker=new GameObject("Jump route probe");var capsule=walker.AddComponent<CharacterController>();capsule.radius=cc.radius;capsule.height=cc.height;capsule.center=Vector3.up*(cc.height*.5f);capsule.stepOffset=cc.stepOffset;
        walker.transform.position=access.transform.position+new Vector3(-5.2f,.03f,.6f);
        Vector3[] waypoints={new Vector3(-5.2f,.65f,-.6f),new Vector3(-5.2f,1.35f,-2.2f),new Vector3(-5.2f,2.05f,-3.8f),new Vector3(-3.6f,2.75f,-3.8f),new Vector3(-1.6f,3.45f,-2.2f),new Vector3(-1.6f,4.07f,-.95f)};
        Physics.SyncTransforms();
        for(int leg=0;leg<waypoints.Length;leg++)
        {
            Vector3 target=access.transform.TransformPoint(waypoints[leg]);float up=Mathf.Sqrt(2*25*1.2f);float stop=Time.time+1.1f;
            while(Time.time<stop)
            {
                float remaining=Time.deltaTime;
                while(remaining>0)
                {
                    float dt=Mathf.Min(remaining,.01f);remaining-=dt;
                    Vector3 delta=Vector3.ProjectOnPlane(target-walker.transform.position,Vector3.up);
                    up-=25*dt;capsule.Move(Vector3.ClampMagnitude(delta,3.5f*dt)+Vector3.up*up*dt);
                    if(up<0 && capsule.isGrounded && Mathf.Abs(walker.transform.position.y-target.y)<.16f)break;
                }
                if(up<0 && capsule.isGrounded && Mathf.Abs(walker.transform.position.y-target.y)<.16f)break;
                yield return null;
            }
            File.AppendAllText(Result,$"JUMP {leg+1} actual={walker.transform.position-access.transform.position} target={waypoints[leg]} grounded={capsule.isGrounded}\n");
            Check(capsule.isGrounded && Mathf.Abs(walker.transform.position.y-target.y)<.16f,"normal jump reaches boarding waypoint "+(leg+1));
            float walkUntil=Time.time+.45f;
            while(Time.time<walkUntil){float dt=Time.deltaTime;capsule.Move(Vector3.ClampMagnitude(Vector3.ProjectOnPlane(target-walker.transform.position,Vector3.up),3.5f*dt)-Vector3.up*2*dt);yield return null;}
        }
        File.AppendAllText(Result,"ALL CHECKS PASSED\n");
    }
}
