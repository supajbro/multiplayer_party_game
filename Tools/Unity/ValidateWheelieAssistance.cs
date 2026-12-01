// Copy to an isolated project's Assets/Editor and run headlessly with
// -batchmode -nographics -executeMethod WheelieAssistanceValidation.Run (without -quit).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class WheelieAssistanceValidation
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IEnumerator s_probe;
    private static double s_deadline;
    private static string Results => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/WheelieAssistanceResults.txt"));
    static WheelieAssistanceValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Wheelie.Assistance", false)) return;
            SessionState.SetBool("Wheelie.Assistance", false);
            s_probe = Probe(); s_deadline = EditorApplication.timeSinceStartup + 100;
            EditorApplication.update += Tick;
        };
    }
    public static void Run()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Results)); File.WriteAllText(Results, "Wheelie headless integration checks\n");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool("Wheelie.Assistance", true); EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > s_deadline) throw new TimeoutException();
            if (s_probe.MoveNext()) return;
            File.AppendAllText(Results, "SUCCESS\n"); EditorApplication.update -= Tick; EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            File.AppendAllText(Results, "FAIL: " + ex + "\n"); Debug.LogException(ex);
            EditorApplication.update -= Tick; EditorApplication.Exit(1);
        }
    }
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); File.AppendAllText(Results, "PASS: " + message + "\n"); }
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Flags).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Flags).SetValue(target, value);
    private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods(Flags)
        .First(m => m.Name == method && m.GetParameters().Length == args.Length && m.GetParameters()
            .Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(v => v)).Invoke(target, args);
    private static void SeatHuman(TruckController truck, PlayerTruckInteractor human, int expected)
    {
        human.transform.position = truck.GetDoorPoint(expected).position;
        Check(truck.TryEnterServer(human, out int seat) && seat == expected, "Human claims door seat " + expected);
        Get<SyncVar<int>>(human, "m_currentSeatIndex").Value = seat;
        Get<SyncVar<NetworkObject>>(human, "m_currentTruckObject").Value = truck.NetworkObject;
    }
    private static WheelieController SpawnWheelie(NetworkManager network, NetworkObject leader, int member, Vector3 position)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/AI/Wheelie.prefab");
        var wheelie = Object.Instantiate(source, position, Quaternion.identity).GetComponent<WheelieController>();
        Call(wheelie, "Initialise", leader, 1, member, PlayerWeaponType.Pistol, false);
        network.ServerManager.Spawn(wheelie.NetworkObject); wheelie.enabled = false;
        return wheelie;
    }
    private static IEnumerator Probe()
    {
        Application.runInBackground = true;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Ground_WheelieValidation";
        floor.transform.position = Vector3.down * .5f; floor.transform.localScale = new Vector3(200, 1, 200);
        var nav = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), new List<NavMeshBuildSource>
        { new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(200, 1, 200),
            transform = Matrix4x4.TRS(Vector3.down * .5f, Quaternion.identity, Vector3.one), area = 0 } },
            new Bounds(Vector3.zero, new Vector3(210, 20, 210)), Vector3.zero, Quaternion.identity);
        NavMesh.AddNavMeshData(nav);
        foreach (var old in Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        var bootstrap = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            AssetDatabase.GUIDToAssetPath("64e03b333ee845f5bff4d89fa9a228c4")));
        var network = bootstrap.GetComponentInChildren<NetworkManager>();
        Object.DestroyImmediate(network.GetComponent<CouchGuys.Networking.NeighbourhoodPlayerSpawner>());
        yield return null;
        network.TransportManager.Transport.SetPort(17843); network.TransportManager.Transport.SetMaximumClients(4);
        network.ServerManager.StartConnection(); network.ClientManager.StartConnection();
        float until = Time.realtimeSinceStartup + 15;
        while ((!network.IsClientStarted || network.ServerManager.Clients.Count == 0) && Time.realtimeSinceStartup < until) yield return null;
        Check(network.IsClientStarted, "FishNet host authenticated");
        var owner = network.ServerManager.Clients.Values.First(); network.SceneManager.AddConnectionToScene(owner, SceneManager.GetActiveScene());
        var playerSource = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab");
        var player = Object.Instantiate(playerSource, Vector3.zero, Quaternion.identity);
        network.ServerManager.Spawn(player, owner);
        player.GetComponent<ThirdPersonPlayerController>().enabled = false;
        var human = player.GetComponent<PlayerCouchCarrier>(); human.enabled = false;
        var interactor = player.GetComponent<PlayerTruckInteractor>(); interactor.enabled = false;
        var wheelie = SpawnWheelie(network, player.GetComponent<NetworkObject>(), 0, Vector3.right * 3);
        yield return null;
        Check(wheelie.GetComponent<NavMeshAgent>().isOnNavMesh, "Saved Wheelie navigates on baked ground");

        foreach (string path in new[] { "Assets/_Project/Prefabs/Couch.prefab", "Assets/_Project/Prefabs/Vehicles/Sled.prefab" })
        {
            var couch = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), new Vector3(0, .7f, 8),
                Quaternion.identity).GetComponent<CouchCarryController>();
            network.ServerManager.Spawn(couch.NetworkObject);
            Check((bool)Call(couch, "TryGrabPointServer", human, 0), "Human grabs " + path);
            Vector3 grab = couch.GetPoint(1).transform.position; grab.y = 0;
            wheelie.GetComponent<NavMeshAgent>().Warp(grab);
            Call(wheelie, "TickAssistanceServer", human.NetworkObject);
            Check(wheelie.CarriedCouch == couch && couch.ActiveCarrierCount == 2, "Wheelie joins the human's free carry grip");
            Check((int)Call(couch, "ThiefCarrierCountServer") == 0, "Friendly helper is never counted as a thief");
            Set(human, "m_serverMovementIntent", Vector3.forward); Set(human, "m_lastServerIntentTime", Time.unscaledTime);
            Call(wheelie, "TickAssistanceServer", human.NetworkObject);
            Check(((ICouchCarrierServer)wheelie).GetServerMovementIntent() == Vector3.forward, "Helper mirrors authoritative human carry intent");
            Call(couch, "ReleasePointServer", 0, human);
            Call(wheelie, "TickAssistanceServer", human.NetworkObject);
            Check(wheelie.CarriedCouch == null && couch.ActiveCarrierCount == 0, "Helper releases when human drops furniture");
            network.ServerManager.Despawn(couch.NetworkObject);
        }
        var truck = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Truck.prefab"),
            new Vector3(25, 1, 0), Quaternion.identity).GetComponent<TruckController>();
        network.ServerManager.Spawn(truck.NetworkObject); truck.GetComponent<Rigidbody>().isKinematic = true;
        SeatHuman(truck, interactor, 1);
        wheelie.GetComponent<NavMeshAgent>().Warp(truck.GetDoorPoint(0).position);
        Call(wheelie, "TickAssistanceServer", human.NetworkObject);
        Check(truck.Driver == wheelie.NetworkObject && wheelie.CurrentSeatIndex == 0, "Human passenger gets an AI driver");
        var extras = new List<WheelieController>();
        for (int seat = 2; seat < 4; seat++)
        {
            var other = SpawnWheelie(network, human.NetworkObject, seat, truck.GetDoorPoint(seat).position);
            Call(other, "TickAssistanceServer", human.NetworkObject); extras.Add(other);
            Check(other.CurrentSeatIndex == seat, "Extra helper boards passenger seat " + seat);
        }
        Check(truck.OccupantCount == 4 && truck.HasAvailableSeat, "Full truck still exposes AI seats to humans");
        var second = Object.Instantiate(playerSource, truck.GetDoorPoint(2).position, Quaternion.identity);
        network.ServerManager.Spawn(second, owner); second.GetComponent<ThirdPersonPlayerController>().enabled = false;
        var secondInteractor = second.GetComponent<PlayerTruckInteractor>(); secondInteractor.enabled = false;
        SeatHuman(truck, secondInteractor, 2);
        Check(extras[0].CurrentTruck == null && truck.GetOccupant(2) == second.GetComponent<NetworkObject>(), "Human atomically displaces seated AI");
        Call(extras[0], "TickAssistanceServer", human.NetworkObject);
        Check(extras[0].CurrentTruck == null, "Evicted helper respects seat yield cooldown");
        Check(truck.FindEntrySeat(truck.GetDoorPoint(1).position) == -1, "Human occupied seat cannot be stolen");
        Call(secondInteractor, "ForceExitServer", truck);
        SeatHuman(truck, secondInteractor, 0);
        Check(wheelie.CurrentTruck == null && truck.Driver == second.GetComponent<NetworkObject>(), "Human can take the AI driver's seat");
        Call(secondInteractor, "ForceExitServer", truck);
        Call(interactor, "ForceExitServer", truck);
        Call(extras[1], "TickAssistanceServer", human.NetworkObject);
        Check(extras[1].CurrentTruck == null, "Helpers leave when their leader leaves");

        SeatHuman(truck, interactor, 0);
        Set(wheelie, "m_yieldUntil", 0f);
        wheelie.GetComponent<NavMeshAgent>().Warp(truck.GetDoorPoint(1).position);
        Call(wheelie, "TickAssistanceServer", human.NetworkObject);
        Check(wheelie.CurrentSeatIndex == 1 && truck.Driver == human.NetworkObject, "Human driver gets an AI passenger");
        Call(interactor, "ForceExitServer", truck);
        Call(wheelie, "TickAssistanceServer", human.NetworkObject);
        SeatHuman(truck, interactor, 1);
        wheelie.GetComponent<NavMeshAgent>().Warp(truck.GetDoorPoint(0).position);
        Call(wheelie, "TickAssistanceServer", human.NetworkObject);
        Call(wheelie, "LateUpdate");

        var deliveryRoot = new GameObject("Wheelie delivery fixture"); deliveryRoot.SetActive(false);
        var manager = deliveryRoot.AddComponent<DeliveryManager>(); manager.enabled = false;
        Call(manager, "SerializeComponents", deliveryRoot.GetComponent<NetworkObject>(), (byte)0);
        var generator = deliveryRoot.GetComponent<NeighbourhoodGenerator>();
        Set(generator, "m_generateOnStart", false); generator.enabled = false;
        Set(manager, "m_generator", generator); deliveryRoot.SetActive(true);
        var destinations = Get<List<DeliveryDestination>>(generator, "m_deliveryDestinations");
        var roads = Get<List<GeneratedRoad>>(generator, "m_generatedRoads");
        for (int i = 0; i < 3; i++)
        {
            var road = new GameObject("Road_Validation" + i).AddComponent<GeneratedRoad>();
            road.transform.position = new Vector3(25, 0, i * 20);
            road.Initialise(new GridCoordinate(0, i), RoadConnections.North | RoadConnections.South); roads.Add(road);
            var destination = new GameObject("Delivery" + i).AddComponent<DeliveryDestination>();
            destination.transform.position = new Vector3(30, 0, i * 20);
            destination.Initialise(destination.transform, DeliveryDestinationType.Standard, "Validation", 1, 1, true);
            destinations.Add(destination);
        }
        var jobs = Get<SyncList<DeliveryInstance>>(manager, "m_deliveries");
        var deliveries = new List<CouchCarryController>();
        for (int i = 0; i < 3; i++)
        {
            var couch = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab"),
                new Vector3(-20, 1, i * 5), Quaternion.identity).GetComponent<CouchCarryController>();
            network.ServerManager.Spawn(couch.NetworkObject); deliveries.Add(couch);
            if (i > 0)
            {
                Check((bool)Call(couch, "LoadIntoTruckServer", truck, i - 1, .05f), "Delivery couch loaded on test truck");
                Get<SyncList<NetworkObject>>(truck, "m_loadedCouches")[i - 1] = couch.NetworkObject;
            }
            // This local fixture is intentionally not a spawned delivery manager.
            jobs.Collection.Add(new DeliveryInstance { Id = i + 1, DestinationIndex = i, CouchObjectId = couch.ObjectId, Status = DeliveryState.Transport });
        }
        Check((DeliveryDestination)Call(truck, "FindClosestLoadedDelivery", manager) == destinations[1],
            "Closest delivery is chosen only from cargo on this truck");
        Call(truck, "TickWheelieDrivingServer", wheelie, true);
        Check(Get<Vector2>(truck, "m_driveInput").y > 0f && Get<DeliveryDestination>(truck, "m_teammateDestination") == destinations[1],
            "AI driver starts along generated roads toward closest loaded delivery");
        Call(truck, "TickWheelieDrivingServer", wheelie, false);
        Check(Get<Vector2>(truck, "m_driveInput").y == 0f, "Boarding wait holds truck still");
        truck.GetComponent<Rigidbody>().isKinematic = false;
        float startZ = truck.transform.position.z;
        until = Time.time + 8;
        while (Time.time < until && truck.transform.position.z < startZ + 7)
        { Call(truck, "TickWheelieDrivingServer", wheelie, true); Call(wheelie, "LateUpdate"); yield return null; }
        Check(truck.transform.position.z > startZ + 5, "AI input physically drives the saved hover truck down the road");
        foreach (var couch in deliveries) Get<SyncVar<NetworkObject>>(couch, "m_loadedTruck").Value = null;
        Call(truck, "TickWheelieDrivingServer", wheelie, true);
        Check(Get<Vector2>(truck, "m_driveInput").y <= 0f, "Removing cargo stops autonomous driving");
        var remoteRoot = new GameObject("Wheelie independent client"); remoteRoot.SetActive(false);
        var remote = remoteRoot.AddComponent<NetworkManager>();
        Set(remote, "_persistence", NetworkManager.PersistenceType.AllowMultiple);
        Set(remote, "_dontDestroyOnLoad", false); remote.SpawnablePrefabs = network.SpawnablePrefabs;
        remoteRoot.SetActive(true); yield return null;
        remote.TransportManager.Transport.SetClientAddress("127.0.0.1"); remote.TransportManager.Transport.SetPort(17843);
        remote.ClientManager.StartConnection(); until = Time.realtimeSinceStartup + 12;
        while ((!remote.IsClientStarted || network.ServerManager.Clients.Count < 2) && Time.realtimeSinceStartup < until) yield return null;
        Check(remote.IsClientOnlyStarted && network.ServerManager.Clients.Count == 2, "Independent late joining client authenticated");
        var remoteOwner = network.ServerManager.Clients.Values.First(c => c.ClientId != owner.ClientId);
        network.SceneManager.AddConnectionToScene(remoteOwner, player.scene);
        until = Time.realtimeSinceStartup + 6;
        while (!remote.ClientManager.Objects.Spawned.ContainsKey(wheelie.ObjectId) && Time.realtimeSinceStartup < until) yield return null;
        Check(remote.ClientManager.Objects.Spawned.ContainsKey(wheelie.ObjectId), "Late joiner receives saved Wheelie prefab");
        var replica = remote.ClientManager.Objects.Spawned[wheelie.ObjectId].GetComponent<WheelieController>();
        yield return null;
        Check(replica.CurrentTruck != null && replica.CurrentSeatIndex == 0 &&
            replica.CurrentTruck.Driver == replica.NetworkObject && !replica.GetComponent<CapsuleCollider>().enabled,
            "Late joiner receives matching AI driver seat, truck occupancy and collider state");
        Call(truck, "ApplyDamageServer", truck.Health + 1f);
        Check(wheelie.CurrentTruck == null && interactor.CurrentTruck == null && truck.OccupantCount == 0,
            "Truck destruction releases human and AI occupancy");
        yield return null;
        Check(wheelie.GetComponent<NavMeshAgent>().enabled, "Helper resumes ground navigation after leaving truck");
        until = Time.realtimeSinceStartup + 4;
        while (replica.CurrentTruck != null && Time.realtimeSinceStartup < until) yield return null;
        yield return null;
        Check(replica.CurrentTruck == null && replica.GetComponent<CapsuleCollider>().enabled,
            "Remote client clears AI occupancy and restores collision after truck destruction");
    }
}
