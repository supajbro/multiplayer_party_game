using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Input;
using CouchGuys.Networking;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using FishNet.Component.Transforming;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CouchGuys.Tests.Editor
{
    [InitializeOnLoad]
    public static class FlameCouchRidePlayProbe
    {
        const string Pending = "FlameCouchRideProbe.Pending";
        const string ManagerPath = "Assets/_Project/Prefabs/Testing/FlameCouchProbeManager.prefab";
        const string PlayerPath = "Assets/_Project/Prefabs/Players/Player.prefab";
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly List<NetworkManager> Managers = new();
        static IEnumerator s_test;
        static float s_resume, s_deadline;
        static NetworkManager s_server;
        static FlameCouchRoadFixture s_fixture;
        static UnityEngine.AI.NavMeshDataInstance s_ambushNavigation;
        static string Report => Path.GetFullPath("../../Artifacts/FlameCouch/RidePlayProbe.txt");
        static FlameCouchRidePlayProbe() { if (SessionState.GetBool(Pending, false)) EditorApplication.update += Tick; }
        public static void Run()
        {
            if (!Directory.GetCurrentDirectory().Contains(".utmp")) throw new Exception("Run this probe in the isolated validation project.");
            File.WriteAllText(Report, "Flame Couch: real FishNet host plus three remote clients\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // A saved test-only manager exercises the same replicated garage-door pipeline.
            var go = new GameObject("Flame Couch probe delivery manager");
            var network = go.AddComponent<NetworkObject>(); var delivery = go.AddComponent<DeliveryManager>();
            go.GetComponent<NeighbourhoodGenerator>().enabled = false;
            var data = new SerializedObject(network);var behaviours=data.FindProperty("NetworkBehaviours");behaviours.arraySize=1;behaviours.GetArrayElementAtIndex(0).objectReferenceValue=delivery;data.ApplyModifiedPropertiesWithoutUndo();
            Directory.CreateDirectory(Path.GetDirectoryName(ManagerPath)); PrefabUtility.SaveAsPrefabAsset(go, ManagerPath); Object.DestroyImmediate(go);
            SessionState.SetBool(Pending, true); EditorApplication.update -= Tick; EditorApplication.update += Tick; EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                // These clients share one test scene. Their visual replicas must
                // not physically push server cars as if they were extra vehicles.
                foreach (var manager in Managers)
                    if (manager != null && manager != s_server && manager.IsClientStarted)
                        foreach (var copy in manager.ClientManager.Objects.Spawned.Values)
                            if (copy != null && !copy.IsServerInitialized)
                            {
                                foreach (var collider in copy.GetComponentsInChildren<Collider>()) collider.enabled = false;
                                foreach (var obstacle in copy.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>()) obstacle.enabled = false;
                            }
                if (s_test == null) { SessionState.SetBool(Pending, false); s_deadline=Time.realtimeSinceStartup+160; s_test=Probe(); }
                if (Time.realtimeSinceStartup > s_deadline) throw new Exception("Probe timed out.");
                if (Time.realtimeSinceStartup < s_resume) return;
                if (!s_test.MoveNext()) { Log("ALL PLAY CHECKS PASSED"); Finish(0); return; }
                s_resume=s_test.Current is float t?t:0;
            }
            catch (Exception e) { Log("FAIL: "+e); Finish(1); }
        }
        static void Finish(int code)
        {
            EditorApplication.update -= Tick; Time.timeScale=1;
            foreach(var manager in Managers)if(manager!=null){if(manager.IsClientStarted)manager.ClientManager.StopConnection();if(manager.IsServerStarted)manager.ServerManager.StopConnection(true);}
            if (s_ambushNavigation.valid) s_ambushNavigation.Remove();
            Managers.Clear(); s_test=null; EditorApplication.Exit(code);
        }
        static void Log(string text) => File.AppendAllText(Report,text+"\n");
        static void Check(bool value,string message) { if(!value)throw new Exception(message); }
        static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
        static void Set(object target,string field,object value)=>target.GetType().GetField(field,Hidden).SetValue(target,value);
        static NetworkManager Manager(string name)
        {
            var parent=new GameObject(name);parent.SetActive(false);
            var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab"),parent.transform);
            Object.DestroyImmediate(go.GetComponent<NeighbourhoodPlayerSpawner>());Object.DestroyImmediate(go.GetComponent<GameplaySessionController>());
            var manager=go.GetComponent<NetworkManager>();var data=new SerializedObject(manager);
            data.FindProperty("_persistence").intValue=(int)NetworkManager.PersistenceType.AllowMultiple;
            data.FindProperty("_dontDestroyOnLoad").boolValue=false;data.ApplyModifiedPropertiesWithoutUndo();
            var prefabs=ScriptableObject.CreateInstance<SinglePrefabObjects>();
            prefabs.AddObject(AssetDatabase.LoadAssetAtPath<NetworkObject>(FlameCouchRideTests.PrefabPath));
            prefabs.AddObject(AssetDatabase.LoadAssetAtPath<NetworkObject>(PlayerPath));
            prefabs.AddObject(AssetDatabase.LoadAssetAtPath<NetworkObject>(ManagerPath));manager.SpawnablePrefabs=prefabs;
            foreach (var path in new[] { "TrafficCar", "Truck", "MagneticHoverboard" })
                prefabs.AddObject(AssetDatabase.LoadAssetAtPath<NetworkObject>($"Assets/_Project/Prefabs/Vehicles/{path}.prefab"));
            foreach (var path in new[] { "RogueCar", "Thief_Pistol", "Thief_AssaultRifle" })
                prefabs.AddObject(AssetDatabase.LoadAssetAtPath<NetworkObject>($"Assets/_Project/Prefabs/Enemies/{path}.prefab"));
            var transport=go.GetComponent<FishNet.Transporting.Tugboat.Tugboat>();var td=new SerializedObject(transport);td.FindProperty("_maximumClients").intValue=4;td.FindProperty("_port").intValue=22472;td.ApplyModifiedPropertiesWithoutUndo();
            parent.SetActive(true);Managers.Add(manager);return manager;
        }
        static NetworkObject SpawnCouch(Vector3 position,Quaternion rotation)
        {
            var couch=Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>(FlameCouchRideTests.PrefabPath),position,rotation);
            Call(couch.GetComponent<FlameCouchController>(),"SetDepartureWorld",s_fixture.Generator,s_fixture.Depot);
            s_server.ServerManager.Spawn(couch);return couch;
        }

        static void CheckVehicleBlowouts()
        {
            var couch = SpawnCouch(new Vector3(1500, 200, 1500), Quaternion.identity);
            var controller = couch.GetComponent<FlameCouchController>();
            var phase = typeof(FlameCouchController).GetField("m_phase", Hidden).GetValue(controller);
            phase.GetType().GetProperty("Value").SetValue(phase, FlameCouchRidePhase.Climbing);
            Set(controller, "m_speed", 65f);
            foreach (var path in new[] { "TrafficCar", "Truck", "MagneticHoverboard" })
            {
                var source = AssetDatabase.LoadAssetAtPath<NetworkObject>($"Assets/_Project/Prefabs/Vehicles/{path}.prefab");
                var obstacle = Object.Instantiate(source, couch.transform.position + Vector3.forward * 10, Quaternion.identity);
                s_server.ServerManager.Spawn(obstacle);
                var body = obstacle.GetComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
                Physics.SyncTransforms();
                // A stationary couch must not explode something merely nearby.
                Set(controller, "m_speed", 0f); Call(controller, "SweepVehiclesServer", couch.transform.position + Vector3.forward * 20);
                var victim = (Component)obstacle.GetComponent<CouchGuys.Gameplay.Traffic.TrafficVehicleController>() ??
                    (Component)obstacle.GetComponent<TruckController>() ?? obstacle.GetComponent<MagneticHoverboardController>();
                Check(!(bool)victim.GetType().GetProperty("IsDestroyed").GetValue(victim), "Parked couch destroyed " + path);
                // Sweep crosses the entire obstacle without ending inside it.
                Set(controller, "m_speed", 65f); Call(controller, "SweepVehiclesServer", couch.transform.position + Vector3.forward * 20);
                Check((bool)victim.GetType().GetProperty("IsDestroyed").GetValue(victim), "Swept impact missed " + path);
                Check(!body.isKinematic && body.useGravity, "Impact bypassed shared explosion/wreck launch for " + path);
                Call(controller, "SweepVehiclesServer", couch.transform.position + Vector3.forward * 20);
                s_server.ServerManager.Despawn(obstacle);
            }
            s_server.ServerManager.Despawn(couch);
            Log("PASS server swept impacts blow out parked traffic cars, trucks and hoverboards through their normal destruction flow; stationary couch does no impact damage.");
        }
        static void TeleportCopies(NetworkObject source,Vector3 position)
        {
            source.GetComponent<ThirdPersonPlayerController>().Teleport(position,Quaternion.identity);
            foreach(var manager in Managers)if(manager.IsClientStarted&&manager.ClientManager.Objects.Spawned.TryGetValue(source.ObjectId,out var copy))copy.GetComponent<ThirdPersonPlayerController>().Teleport(position,Quaternion.identity);
        }
        static IEnumerator Probe()
        {
            var fixture=FlameCouchRoadFixture.Create(CardinalDirection.North,new Vector3(3000,0,3000));s_fixture=fixture;fixture.Generator.enabled=false;
            // Match production ownership: generated collision lives beneath the
            // delivery/world NetworkObject, rather than an unnetworked scene root.
            // Keep the local fixture active when FishNet deactivates unspawned objects.
            // Its NetworkObject is only needed for static world collision classification.
            fixture.Root.AddComponent<NetworkObject>().SetIsNetworked(false);
            var routeSettings = AssetDatabase.LoadAssetAtPath<FlameCouchSettings>(FlameCouchRideTests.SettingsPath);
            Check(FlameCouchRoute.TryBuild(fixture.Generator, fixture.Depot, fixture.Depot.VehicleArrival.position, routeSettings, out var fixtureRoute), "Missing ambush road fixture");
            fixtureRoute.Sample(fixtureRoute.JoinDistance, out var merge, out _);
            var navSettings = UnityEngine.AI.NavMesh.GetSettingsByIndex(0);
            var navSources = new List<UnityEngine.AI.NavMeshBuildSource>();
            for (float d = 0f; d < fixtureRoute.Length; d += 15f)
            {
                fixtureRoute.Sample(d, out var start, out _); fixtureRoute.Sample(Mathf.Min(d+15f,fixtureRoute.Length), out var end, out _);
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.name = "Escape terrain collision fixture";
                ground.transform.SetParent(fixture.Root.transform, true);
                var heading = end-start; if (heading.sqrMagnitude < .01f) continue;
                ground.transform.SetPositionAndRotation((start+end)*.5f-Vector3.up*(routeSettings.HoverClearance+.1f),Quaternion.LookRotation(heading,Vector3.up));
                ground.transform.localScale = new Vector3(180,.2f,heading.magnitude+2f);
                navSources.Add(new UnityEngine.AI.NavMeshBuildSource { shape = UnityEngine.AI.NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.TRS(ground.transform.position,ground.transform.rotation,Vector3.one),size=ground.transform.localScale,area=0 });
            }
            var navData = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(navSettings, navSources,
                new Bounds(merge + Vector3.forward * 350, new Vector3(300, 400, 1000)), Vector3.zero, Quaternion.identity);
            Check(navData != null, "Ambush NavMesh failed to bake"); s_ambushNavigation = UnityEngine.AI.NavMesh.AddNavMeshData(navData);
            s_server=Manager("Flame Couch host");s_server.ServerManager.StartConnection();s_server.ClientManager.StartConnection();
            var clients=new[]{s_server,Manager("Flame Couch remote 1"),Manager("Flame Couch remote 2"),Manager("Flame Couch remote 3")};
            for(int i=1;i<4;i++)clients[i].ClientManager.StartConnection();
            while(s_server.ServerManager.Clients.Count<4||clients.Any(c=>!c.IsClientStarted||!c.ClientManager.Connection.IsValid))yield return null;
            Log("PASS four real connections: one host and three remote clients.");
            CheckVehicleBlowouts();
            var managerObject=Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>(ManagerPath));
            Set(managerObject.GetComponent<DeliveryManager>(),"m_generator",fixture.Generator);Set(managerObject.GetComponent<DeliveryManager>(),"m_depot",fixture.Depot);
            s_server.ServerManager.Spawn(managerObject);
            var delivery = managerObject.GetComponent<DeliveryManager>();
            var showcase = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/World/depot_03.prefab"), Vector3.left * 2000f, Quaternion.identity);
            Set(delivery, "m_depot", showcase.GetComponent<CouchGuys.Gameplay.Depot.DepotController>());
            yield return Time.realtimeSinceStartup + 1f;
            var original = (FlameCouchController)typeof(DeliveryManager).GetField("m_showcaseCouch", Hidden).GetValue(delivery);
            Check(original != null && original.IsSpawned, "Showcase did not spawn");
            int id = original.ObjectId;
            Check(original.Phase == FlameCouchRidePhase.Display, "Expected an unpurchased display");
            // Simulate completed delivery on the road fixture. Keep the network ID so the
            // missing client has to recover this exact ride in order to board and depart.
            Set(delivery, "m_depot", fixture.Depot);
            Call(original, "SetDepartureWorld", fixture.Generator, fixture.Depot);
            original.transform.localScale = AssetDatabase.LoadAssetAtPath<GameObject>(FlameCouchRideTests.PrefabPath).transform.localScale;
            var body = original.GetComponent<Rigidbody>();
            body.position = fixture.Depot.VehicleArrival.position;
            body.rotation = fixture.Depot.VehicleArrival.rotation;
            var phaseSync = typeof(FlameCouchController).GetField("m_phase", Hidden).GetValue(original);
            phaseSync.GetType().GetProperty("Value").SetValue(phaseSync, FlameCouchRidePhase.Boarding);
            Object.Destroy(showcase);
            yield return Time.realtimeSinceStartup + .5f;
            var unaffected = clients[1].ClientManager.Objects.Spawned[id];
            var lost = clients[2].ClientManager.Objects.Spawned[id];
            Object.Destroy(lost.gameObject);
            yield return Time.realtimeSinceStartup + .3f;
            Check(lost == null, "Replica was not destroyed");
            yield return Time.realtimeSinceStartup + 4f;
            Check(clients[2].ClientManager.Objects.Spawned.TryGetValue(id, out var restored) && restored != null &&
                restored.GetComponent<FlameCouchController>().CanBoard, "Missing client did not recover");
            Check(original.IsSpawned && clients[1].ClientManager.Objects.Spawned[id] == unaffected &&
                clients.All(c => c.ClientManager.Objects.Spawned.Values.Count(o => o != null && o.GetComponent<FlameCouchController>() != null) == 1),
                "Recovery replaced another player's couch or duplicated it");
            Log("PASS lost showcase recovered on one remote only.");
            var couchObject = original.NetworkObject;
            var ride = original;
            // This shared-scene test exercises voluntary exits and reboarding at the summit.
            Set(ride, "m_travelToWater", false);
            var players=new NetworkObject[4];var owners=new PlayerTruckInteractor[4];
            var source=AssetDatabase.LoadAssetAtPath<NetworkObject>(PlayerPath);
            for(int i=0;i<4;i++)
            {
                var connection=s_server.ServerManager.Clients[clients[i].ClientManager.Connection.ClientId];
                players[i]=Object.Instantiate(source,fixture.Depot.VehicleArrival.position+Vector3.forward*15+Vector3.right*i*2,Quaternion.identity);
                s_server.ServerManager.Spawn(players[i],connection);
            }
            while(clients.Where((c,i)=>!c.ClientManager.Objects.Spawned.ContainsKey(players[i].ObjectId)).Any())yield return null;
            foreach(var manager in clients)foreach(var p in manager.ClientManager.Objects.Spawned.Values)
                if(p!=null&&p.TryGetComponent(out ThirdPersonPlayerController motor))motor.enabled=false;
            foreach(var p in players)p.GetComponent<ThirdPersonPlayerController>().enabled=false;
            for(int i=0;i<4;i++)
            {
                owners[i]=clients[i].ClientManager.Objects.Spawned[players[i].ObjectId].GetComponent<PlayerTruckInteractor>();
                owners[i].GetComponent<PlayerInputReader>().enabled=false;
                Check(owners[i].IsOwner,"RPC player ownership mismatch");
            }
            yield return Time.realtimeSinceStartup+.3f;
            Call(owners[0],"RequestFlameSeatServerRpc",clients[0].ClientManager.Objects.Spawned[couchObject.ObjectId],0);
            yield return Time.realtimeSinceStartup+.3f;Check(ride.OccupiedSeatCount==0,"Out-of-range seat request accepted");
            for(int i=0;i<3;i++)
            {
                TeleportCopies(players[i],ride.GetEntry(i).position);
                Call(owners[i],"RequestFlameSeatServerRpc",clients[i].ClientManager.Objects.Spawned[couchObject.ObjectId],i);
                yield return Time.realtimeSinceStartup+.25f;
                Check(ride.GetOccupant(i)==players[i],"Remote seat RPC failed at seat "+i);
            }
            Vector3 parked=ride.transform.position;
            yield return Time.realtimeSinceStartup+.7f;
            Check(ride.Phase==FlameCouchRidePhase.Boarding&&!ride.HasEverySessionPlayer()&&Vector3.Distance(parked,ride.transform.position)<.01f,"Departed without the fourth connected player");
            Log("PASS range validation and 3/4 occupancy do not permit departure.");
            Check(!(bool)typeof(FlameCouchController).GetField("m_ambushStarted",Hidden).GetValue(ride) && (int)typeof(FlameCouchController).GetProperty("AmbushEnemyCount",Hidden).GetValue(ride)==0, "Ambush spawned before every member boarded");
            foreach (var client in clients)
                Check(client.ClientManager.Objects.Spawned[couchObject.ObjectId].GetComponentsInChildren<AudioSource>().All(a => !a.isPlaying && a.volume == 0f), "Parked couch played engine audio");
            foreach (var client in clients)
            {
                var smoke = client.ClientManager.Objects.Spawned[couchObject.ObjectId].GetComponentsInChildren<ParticleSystem>(true);
                Check(smoke.Length == 4 && smoke.All(p => p.isPlaying && Mathf.Abs(p.emission.rateOverTime.constant - ride.Settings.IdleSmokeRate) < .01f), "Missing four idle smoke plumes on a client");
            }
            TeleportCopies(players[3],ride.GetEntry(0).position);Call(owners[3],"RequestFlameSeatServerRpc",clients[3].ClientManager.Objects.Spawned[couchObject.ObjectId],0);
            yield return Time.realtimeSinceStartup+.3f;Check(ride.GetOccupant(0)==players[0]&&ride.OccupiedSeatCount==3,"Occupied seat was stolen");
            TeleportCopies(players[3],ride.GetEntry(3).position);Call(owners[3],"RequestFlameSeatServerRpc",clients[3].ClientManager.Objects.Spawned[couchObject.ObjectId],3);
            float boardingDeadline = Time.realtimeSinceStartup + 10f;
            while(ride.Phase==FlameCouchRidePhase.Boarding||owners.Any(o=>o.CurrentFlameCouch==null))
            {
                Check(Time.realtimeSinceStartup < boardingDeadline, "Boarding stalled: phase=" + ride.Phase + ", occupants=" + ride.OccupiedSeatCount +
                    ", ready=" + ride.HasEverySessionPlayer() + ", riders=" + string.Join(",", owners.Select(o => o.CurrentFlameCouch != null)));
                yield return null;
            }
            Check(ride.OccupiedSeatCount==4&&ride.HasEverySessionPlayer(),"Incorrect departure roster");
            Check(ride.GetComponent<Rigidbody>().interpolation==RigidbodyInterpolation.Interpolate,"Host couch is not interpolated");
            foreach (var client in clients)
            {
                var copy = client.ClientManager.Objects.Spawned[couchObject.ObjectId];
                if (!copy.IsServerInitialized) Check(copy.GetComponent<Rigidbody>().interpolation==RigidbodyInterpolation.None,"Remote couch is double interpolated");
                foreach (var player in players)
                {
                    var replica = client.ClientManager.Objects.Spawned[player.ObjectId].GetComponent<PlayerTruckInteractor>();
                    if (replica.CurrentFlameCouch == null) continue;
                    var sync = replica.GetComponent<NetworkTransform>();
                    Check(!(bool)typeof(NetworkTransform).GetField("_synchronizePosition",Hidden).GetValue(sync) &&
                        !(bool)typeof(NetworkTransform).GetField("_synchronizeRotation",Hidden).GetValue(sync),"Rider network transform still competes with seat following");
                }
            }
            Log("PASS host physics interpolation, remote network smoothing only, and seated rider world-position/rotation synchronization suspended.");
            for(int i=0;i<4;i++)
            {
                var health=players[i].GetComponent<PlayerHealth>();float before=health.CurrentHealth;
                health.ApplyDamageServer(10000,Vector3.forward,500);health.ApplyExplosionDamageServer(10000,Vector3.up,500,100);
                Check(health.CurrentHealth==before&&!health.IsKnockedDown,"Seated rider was damaged or launched");
            }
            Check(owners[1].GetComponent<ThirdPersonPlayerController>().ExternalControlPaused,"Owner movement was not paused");
            owners[1].GetComponent<PlayerInputReader>().enabled=true;
            Check(owners[1].GetComponent<PlayerInputReader>().CanOpenEmoteWheel,"Ride blocks emote wheel");
            owners[1].GetComponent<PlayerInputReader>().enabled=false;
            var camera=(CouchGuys.CameraSystem.ThirdPersonCameraController)typeof(PlayerTruckInteractor).GetField("m_cameraController",Hidden).GetValue(owners[1]);
            Log("Camera diagnostic: cached="+(camera!=null)+", child count="+owners[1].GetComponentsInChildren<CouchGuys.CameraSystem.ThirdPersonCameraController>(true).Length+", target="+(camera!=null?typeof(CouchGuys.CameraSystem.ThirdPersonCameraController).GetField("m_vehicleTarget",Hidden).GetValue(camera):null)+", owner="+owners[1].IsOwner);
            Check(camera!=null&&typeof(CouchGuys.CameraSystem.ThirdPersonCameraController).GetField("m_vehicleTarget",Hidden).GetValue(camera)!=null,"Orbit camera not following couch");
            var emote=owners[1].GetComponent<PlayerEmoteController>();byte loop=Enumerable.Range(1,6).Select(i=>(byte)i).First(i=>emote.FindDefinition(i)!=null&&emote.FindDefinition(i).Loop);
            Call(emote,"RequestEmoteServerRpc",loop);Call(owners[1],"RequestFlameHopServerRpc");
            float peak=0,hopUntil=Time.realtimeSinceStartup+1.2f;
            while(Time.realtimeSinceStartup<hopUntil)
            {
                var current=owners[1].CurrentFlameCouch;
                if(current!=null)peak=Mathf.Max(peak,owners[1].transform.position.y-current.GetSeat(1).position.y);
                yield return null;
            }
            Check(peak>.35f&&peak<ride.Settings.HopHeight+.15f,"Seat hop did not rise and remain bounded: "+peak);
            Check(Mathf.Abs(owners[1].transform.position.y-owners[1].CurrentFlameCouch.GetSeat(1).position.y)<.06f,"Hop did not return to the same seat");
            Check(emote.IsEmoting&&players[1].GetComponent<PlayerEmoteController>().IsEmoting,"Hop or vehicle motion interrupted emote");
            Log("PASS protected riders, passenger camera, networked seat hop and simultaneous looping emote.");
            float engineDeadline = Time.realtimeSinceStartup + 8f;
            while (ride.Phase == FlameCouchRidePhase.OpeningGarage && Time.realtimeSinceStartup < engineDeadline)
                yield return null;
            yield return Time.realtimeSinceStartup + .3f;
            Check(ride.Phase == FlameCouchRidePhase.LeavingDepot, "Recovered ride failed to leave: " + ride.Phase +
                ", depot active=" + fixture.Depot.isActiveAndEnabled + ", garage open=" + fixture.Depot.IsVehicleGarageFullyOpen);
            Log("PASS all four players boarded the recovered ride and left the garage.");
            var slowAudioPitch = new float[clients.Length, 2];
            var slowAudioVolume = new float[clients.Length, 2];
            for (int i = 0; i < clients.Length; i++)
            {
                var voices = clients[i].ClientManager.Objects.Spawned[couchObject.ObjectId].GetComponentsInChildren<AudioSource>();
                Check(voices.Length == 2 && voices.All(a => a.isPlaying), "Moving couch did not start both engine loops for client " + i + ", phase=" + ride.Phase + ", voices=" + voices.Length);
                for (int j = 0; j < 2; j++) { slowAudioPitch[i,j] = voices[j].pitch; slowAudioVolume[i,j] = voices[j].volume; }
            }
            Call(owners[0],"RequestFlameExitServerRpc");yield return Time.realtimeSinceStartup+.3f;
            Check(ride.OccupiedSeatCount==4,"Passenger exited while departing");
            Time.timeScale=2f;
            bool sawPause=false,sawClimb=false,protectedOutsideDepot=false;float pauseStart=0,pauseDuration=0,slowMax=0,fastMax=0;
            var sawFastSmoke = new bool[clients.Length];
            var sawFastAudio = new bool[clients.Length]; bool sawSilentRoadPause = false;
            List<NetworkObject> ambush = null; bool sawAmbushBlowout = false;
            float closestRogue = float.PositiveInfinity;
            var eye = camera.GetComponentInChildren<Camera>(true);
            var volume = camera.GetComponent<UnityEngine.Rendering.Volume>();
            var feel = owners[1].GetComponent<CouchGuys.Feedback.PlayerGameFeel>();
            float initialFov = eye.fieldOfView;
            bool sawBoost = false, sawFade = false, sawBlack = false;
            while(ride.Phase!=FlameCouchRidePhase.Arrived)
            {
                if (ride.Phase == FlameCouchRidePhase.Climbing)
                {
                    sawBoost |= volume.weight > .5f && eye.fieldOfView > initialFov + 3f;
                    float fade = (float)feel.GetType().GetField("m_rideFade", Hidden).GetValue(feel);
                    sawFade |= fade > 0f && fade < 1f;
                    sawBlack |= fade >= 1f && ride.DistanceToRideEnd > 1f;
                }
                if(ride.Phase==FlameCouchRidePhase.LeavingDepot)
                {
                    slowMax=Mathf.Max(slowMax,ride.Speed);
                    Check(Vector3.Dot(ride.transform.up,Vector3.up)>.9999f,"Couch tipped during garage departure");
                    Check(Vector3.Distance(ride.transform.localScale,Vector3.one*.94f)<.001f,"Departure changed couch scale");
                }
                if(ride.Phase==FlameCouchRidePhase.MainRoadPause&&!sawPause){sawPause=true;pauseStart=Time.time;}
                if (ambush == null) ambush = new List<NetworkObject>();
                foreach (var spawned in (List<NetworkObject>)typeof(FlameCouchController).GetField("m_ambushEnemies",Hidden).GetValue(ride))
                    if (!ambush.Contains(spawned))
                    {
                        ambush.Add(spawned);
                        Check((bool)Call(ride,"IsOffEveryRoad",spawned.transform.position,0f),"Enemy spawned on a road");
                    }
                Check((int)typeof(FlameCouchController).GetProperty("AmbushEnemyCount",Hidden).GetValue(ride)<=18,"Ambush exceeded active cap");
                if (ambush != null) foreach (var enemy in ambush)
                    if (enemy != null && enemy.TryGetComponent(out CouchGuys.Gameplay.Traffic.TrafficVehicleController rogue))
                    {
                        closestRogue = Mathf.Min(closestRogue, Vector3.Distance(enemy.transform.position, ride.transform.position));
                        if (rogue.IsDestroyed) sawAmbushBlowout = true;
                    }
                if (ride.Phase == FlameCouchRidePhase.MainRoadPause && Time.time - pauseStart > 1.2f)
                    sawSilentRoadPause = clients.All(c => c.ClientManager.Objects.Spawned[couchObject.ObjectId].GetComponentsInChildren<AudioSource>().All(a => !a.isPlaying && a.volume <= .001f));
                if(ride.Phase==FlameCouchRidePhase.Climbing)
                {
                    if(!sawClimb){sawClimb=true;pauseDuration=Time.time-pauseStart;}
                    fastMax=Mathf.Max(fastMax,ride.Speed);
                    for (int i = 0; i < clients.Length; i++)
                    {
                        var smoke = clients[i].ClientManager.Objects.Spawned[couchObject.ObjectId].GetComponentsInChildren<ParticleSystem>(true);
                        if (smoke.Length == 4 && smoke.All(p => p.isPlaying && p.emission.rateOverTime.constant > ride.Settings.MaximumSmokeRate * .75f)) sawFastSmoke[i] = true;
                        var voices = clients[i].ClientManager.Objects.Spawned[couchObject.ObjectId].GetComponentsInChildren<AudioSource>();
                        if (voices.Length == 2 && Enumerable.Range(0, 2).All(j => voices[j].isPlaying && voices[j].pitch > slowAudioPitch[i,j] + .1f && voices[j].volume > slowAudioVolume[i,j] + .05f)) sawFastAudio[i] = true;
                    }
                    Check(Mathf.Abs(fixture.Generator.WorldToMapLocal(ride.transform.position).x)<.1f,"Ride left the main-road centreline");
                    if(!protectedOutsideDepot&&!CouchGuys.Gameplay.Depot.DepotSafeZone.Contains(players[1].transform.position))
                    {
                        for(int i=0;i<4;i++)
                        {
                            var h=players[i].GetComponent<PlayerHealth>();float hp=h.CurrentHealth;
                            h.ApplyDamageServer(10000,Vector3.forward,500);h.ApplyExplosionDamageServer(10000,Vector3.up,500,100);
                            Check(h.CurrentHealth==hp&&!h.IsKnockedDown,"Rider was not invincible outside the depot");
                        }
                        protectedOutsideDepot=true;
                    }
                }
                yield return null;
            }
            Time.timeScale=1;
            Check(sawPause&&sawClimb&&pauseDuration>=ride.Settings.MainRoadPause-.08f,"Missing or too-short main-road pause: "+pauseDuration);
            Check(protectedOutsideDepot,"Did not validate protection outside depot safe zone");
            Check(sawFastSmoke.All(value => value), "Faster smoke emission did not replicate to every client");
            Check(sawFastAudio.All(value => value) && sawSilentRoadPause, "Engine loops did not increase pitch/volume with speed or stop for the road pause");
            Check(ambush != null && ambush.All(e => e == null || !e.IsSpawned), "Escape enemies survived summit cleanup");
            int totalAmbush=(int)typeof(FlameCouchController).GetProperty("AmbushTotalSpawned",Hidden).GetValue(ride);
            int fastAmbush=(int)typeof(FlameCouchController).GetProperty("AmbushFastSpawned",Hidden).GetValue(ride);
            Check(totalAmbush>18 && fastAmbush>0,"Encounter did not replenish during high-speed escape: total="+totalAmbush+", fast="+fastAmbush);
            Log("PASS continuous off-road ambush: "+totalAmbush+" total actors, "+fastAmbush+" spawned at high speed; active count capped and all cleaned up at summit.");
            Check(sawAmbushBlowout, "No attacking rogue car exploded during the escape; closest=" + closestRogue);
            foreach (var player in players)
            {
                var health = player.GetComponent<PlayerHealth>();
                Check(health.CurrentHealth == health.MaximumHealth && !health.IsKnockedDown, "Ambush damaged a seated player");
            }
            Log("PASS attacking rogues blow out during escape, all four passengers stay protected, and summit arrival cleans up the encounter.");
            Log("PASS both requested engine loops play while moving, increase pitch and volume at speed on all clients, and fade out for the road pause.");
            Log("PASS four idle exhaust plumes and increased high-speed emission on all clients.");
            Check(slowMax<=ride.Settings.DepotSpeed+.05f&&fastMax>ride.Settings.DepotSpeed*5,"Incorrect slow departure / fast acceleration: "+slowMax+" / "+fastMax);
            fixtureRoute.Sample(fixtureRoute.Length, out var summit, out _);
            Check(sawBoost && sawFade && sawBlack, $"Remote camera boost={sawBoost}, fade={sawFade}, black before stop={sawBlack}");
            Log("PASS remote camera speed effects and blackout before the tunnel exit.");
            // Rigidbody presentation intentionally trails physics by one fixed step.
            // Let that final interpolated pose settle before checking the visible stop.
            yield return Time.realtimeSinceStartup+.1f;
            Check(Vector3.Distance(ride.GetComponent<Rigidbody>().position,summit)<.04f,"Physics body did not stop at summit");
            Check(Vector3.Distance(ride.transform.position,summit)<.04f&&ride.Speed==0,"Did not stop exactly at summit");
            yield return Time.realtimeSinceStartup+1;
            Check(clients.All(c => c.ClientManager.Objects.Spawned[couchObject.ObjectId].GetComponentsInChildren<AudioSource>().All(a => !a.isPlaying && a.volume <= .001f)), "Engine loops kept playing at the summit");
            float settleDeadline = Time.realtimeSinceStartup + 4f;
            foreach(var client in clients)
            {
                var copy=client.ClientManager.Objects.Spawned[couchObject.ObjectId].GetComponent<FlameCouchController>();
                while ((copy.Phase != FlameCouchRidePhase.Arrived || Vector3.Distance(copy.transform.position,summit) >= .15f)
                    && Time.realtimeSinceStartup < settleDeadline) yield return null;
                float error = Vector3.Distance(copy.transform.position,summit);
                Log($"Client {client.ClientManager.Connection.ClientId} stop: {copy.Phase}, distance {error:F3} m");
                Check(copy.Phase==FlameCouchRidePhase.Arrived&&error<.15f,"Remote couch did not synchronize its final stop");
                Check(Vector3.Distance(copy.transform.localScale,Vector3.one*.94f)<.001f,"Remote couch lost saved garage-fitting scale");
            }
            Check(emote.IsEmoting,"Scripted travel cancelled the rider's emote");
            Log("PASS garage departure, "+pauseDuration.ToString("F2")+"s road pause, acceleration to "+fastMax.ToString("F1")+" m/s, hilltop stop synchronized to all clients.");
            var cameras = owners.Select(o => (Camera)typeof(PlayerTruckInteractor).GetField("m_playerCamera",Hidden).GetValue(o)).ToArray();
            var cameraControllers = owners.Select(o => (CouchGuys.CameraSystem.ThirdPersonCameraController)typeof(PlayerTruckInteractor).GetField("m_cameraController",Hidden).GetValue(o)).ToArray();
            var cameraPositions = cameras.Select(c => c.transform.position).ToArray();
            var cameraRotations = cameras.Select(c => c.transform.rotation).ToArray();
            var cameraEnabled = cameraControllers.Select(c => c.enabled).ToArray();
            var lateEnemy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Enemies/RogueCar.prefab"), summit + Vector3.forward*15+Vector3.up, Quaternion.identity);
            lateEnemy.GetComponent<CouchGuys.Gameplay.Enemies.RogueCar>().enabled=false;
            lateEnemy.GetComponent<CouchGuys.Gameplay.Traffic.TrafficVehicleController>().enabled=false;
            lateEnemy.GetComponent<Rigidbody>().isKinematic=true; lateEnemy.GetComponent<Rigidbody>().useGravity=false;
            for(int i=0;i<4;i++)
            {
                cameraControllers[i].enabled=false;
                cameras[i].transform.SetPositionAndRotation(summit-Vector3.forward*8+Vector3.up*4,Quaternion.LookRotation(Vector3.forward*23-Vector3.up*2));
            }
            Call(lateEnemy.GetComponent<FlameCouchAmbushMember>(),"PrepareEscapeSpawn"); s_server.ServerManager.Spawn(lateEnemy);
            yield return Time.realtimeSinceStartup+.4f;
            foreach(var client in clients)
            {
                var guard=client.ClientManager.Objects.Spawned[lateEnemy.ObjectId].GetComponent<FlameCouchAmbushMember>();
                Check((bool)typeof(FlameCouchAmbushMember).GetField("m_waitingForHiddenView",Hidden).GetValue(guard),"Late visible arrival bypassed the client reveal guard");
                var renderers=(Renderer[])typeof(FlameCouchAmbushMember).GetField("m_renderers",Hidden).GetValue(guard);
                Check(renderers.Length>0&&renderers.All(r=>!r.enabled),"Visible arrival flashed enemy geometry");
            }
            foreach(var c in cameras)c.transform.rotation=Quaternion.LookRotation(Vector3.back);
            yield return Time.realtimeSinceStartup+.2f;
            foreach(var client in clients)
            {
                var guard=client.ClientManager.Objects.Spawned[lateEnemy.ObjectId].GetComponent<FlameCouchAmbushMember>();
                Check(!(bool)typeof(FlameCouchAmbushMember).GetField("m_waitingForHiddenView",Hidden).GetValue(guard),"Off-screen arrival did not reveal its saved renderers");
            }
            s_server.ServerManager.Despawn(lateEnemy);
            for(int i=0;i<4;i++){cameras[i].transform.SetPositionAndRotation(cameraPositions[i],cameraRotations[i]);cameraControllers[i].enabled=cameraEnabled[i];}
            Log("PASS delayed visible spawns stay hidden on every client and reveal only after all local views turn away.");
            clients[3].ClientManager.StopConnection();
            while(s_server.ServerManager.Clients.Count>3)yield return null;
            clients[3].ClientManager.StartConnection();
            while(!clients[3].IsClientStarted||!clients[3].ClientManager.Connection.IsValid||s_server.ServerManager.Clients.Count<4||!clients[3].ClientManager.Objects.Spawned.ContainsKey(couchObject.ObjectId))yield return null;
            yield return Time.realtimeSinceStartup+.5f;
            for(int i=0;i<3;i++)
            {
                Check(clients[3].ClientManager.Objects.Spawned.TryGetValue(players[i].ObjectId,out var latePlayer),"Late observer missed rider");
                var late=latePlayer.GetComponent<PlayerTruckInteractor>();
                Log("Late rider "+i+": mounted="+(late.CurrentFlameCouch!=null)+", seat="+late.FlameCouchSeatIndex+", paused="+latePlayer.GetComponent<ThirdPersonPlayerController>().ExternalControlPaused+", capsule="+latePlayer.GetComponent<CharacterController>().enabled);
                Check(late.CurrentFlameCouch!=null&&latePlayer.GetComponent<ThirdPersonPlayerController>().ExternalControlPaused&&!latePlayer.GetComponent<CharacterController>().enabled,"Late observer lost a seated rider's presentation");
            }
            players[3]=Object.Instantiate(source,summit+Vector3.forward*7,Quaternion.identity);
            s_server.ServerManager.Spawn(players[3],s_server.ServerManager.Clients[clients[3].ClientManager.Connection.ClientId]);
            while(!clients[3].ClientManager.Objects.Spawned.ContainsKey(players[3].ObjectId))yield return null;
            owners[3]=clients[3].ClientManager.Objects.Spawned[players[3].ObjectId].GetComponent<PlayerTruckInteractor>();
            owners[3].GetComponent<PlayerInputReader>().enabled=false;
            foreach(var manager in clients)foreach(var p in manager.ClientManager.Objects.Spawned.Values)
                if(p!=null&&p.TryGetComponent(out ThirdPersonPlayerController motor))motor.enabled=false;
            players[3].GetComponent<ThirdPersonPlayerController>().enabled=false;
            Log("PASS reconnecting observer receives existing seated riders with their controls locked and colliders disabled.");
            var pad=GameObject.CreatePrimitive(PrimitiveType.Cube);pad.name="Probe summit landing surface";pad.transform.position=summit-Vector3.up*(ride.Settings.HoverClearance+.1f);pad.transform.localScale=new Vector3(25,.2f,25);Physics.SyncTransforms();
            Call(owners[0],"RequestFlameExitServerRpc");yield return Time.realtimeSinceStartup+.5f;
            Check(owners[0].CurrentFlameCouch==null&&!owners[0].GetComponent<ThirdPersonPlayerController>().ExternalControlPaused,"Arrival exit did not restore controls");
            foreach (var client in clients)
            {
                var sync = client.ClientManager.Objects.Spawned[players[0].ObjectId].GetComponent<NetworkTransform>();
                Check((bool)typeof(NetworkTransform).GetField("_synchronizePosition",Hidden).GetValue(sync) &&
                    (bool)typeof(NetworkTransform).GetField("_synchronizeRotation",Hidden).GetValue(sync),"Dismount did not restore player position/rotation synchronization");
            }
            float previous=players[0].GetComponent<PlayerHealth>().CurrentHealth;players[0].GetComponent<PlayerHealth>().ApplyDamageServer(5,Vector3.forward,0);
            Check(players[0].GetComponent<PlayerHealth>().CurrentHealth<previous,"Invulnerability survived dismount");
            s_server.ServerManager.Despawn(couchObject);yield return Time.realtimeSinceStartup+.5f;
            Check(owners.All(o=>o.CurrentFlameCouch==null&&!o.GetComponent<ThirdPersonPlayerController>().ExternalControlPaused),"Despawn left a rider attached");
            Log("PASS arrival exit removes protection; despawn releases all remaining riders and controls.");
            var second=SpawnCouch(fixture.Depot.VehicleArrival.position,fixture.Depot.VehicleArrival.rotation);var ride2=second.GetComponent<FlameCouchController>();
            yield return Time.realtimeSinceStartup+.3f;
            for(int i=0;i<3;i++){TeleportCopies(players[i],ride2.GetEntry(i).position);Call(owners[i],"RequestFlameSeatServerRpc",clients[i].ClientManager.Objects.Spawned[second.ObjectId],i);yield return Time.realtimeSinceStartup+.3f;}
            Check(ride2.Phase==FlameCouchRidePhase.Boarding,"Missing connected fourth player was ignored");
            clients[3].ClientManager.StopConnection();
            while(s_server.ServerManager.Clients.Count>3||ride2.Phase==FlameCouchRidePhase.Boarding)yield return null;
            Check(ride2.OccupiedSeatCount==3,"Disconnect changed remaining occupants");
            Log("PASS disconnected session member no longer blocks departure of the remaining three.");
            while (ride2.Phase != FlameCouchRidePhase.LeavingDepot) yield return null;
            for (int i=0;i<3;i++) players[i].GetComponent<PlayerTruckInteractor>().ReleaseFlameCouchServer(ride2,true);
            yield return Time.realtimeSinceStartup+.5f;
            Check(ride2.Phase==FlameCouchRidePhase.Boarding && !(bool)typeof(FlameCouchController).GetField("m_ambushStarted",Hidden).GetValue(ride2),"Abandoned encounter stayed active without a route");
            TeleportCopies(players[0],ride2.GetEntry(0).position);
            Call(owners[0],"RequestFlameSeatServerRpc",clients[0].ClientManager.Objects.Spawned[second.ObjectId],0);
            yield return Time.realtimeSinceStartup+.3f;
            Check(ride2.OccupiedSeatCount==1 && ride2.Phase==FlameCouchRidePhase.Boarding &&
                (int)typeof(FlameCouchController).GetProperty("AmbushEnemyCount",Hidden).GetValue(ride2)==0,"Partial reboarding restarted the abandoned ambush");
            Log("PASS abandonment stops continuous spawning; partial reboarding waits for the full session again.");
            s_server.ServerManager.Despawn(second);
        }
    }
}
