using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Shop;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Component.Transforming;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateArmedHoverboardGameplay
{
    const BindingFlags Private = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    const string Pending = "ArmedHoverboardGameplay.Pending", Result = "Logs/armed-hoverboard-validation.txt";
    static IEnumerator probe;
    static readonly Stack<IEnumerator> routines = new();
    static NetworkManager host, remote;
    static bool failed;
    static double deadline;
    static ValidateArmedHoverboardGameplay() { EditorApplication.playModeStateChanged += State; }
    static void Check(bool value, string message)
    { if (!value) throw new Exception(message); File.AppendAllText(Result, "PASS: " + message + "\n"); }
    static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    static IEnumerator Wait(float seconds) { float until = Time.time + seconds; while (Time.time < until) yield return null; }
    public static void Run()
    {
        Directory.CreateDirectory("Logs"); File.WriteAllText(Result, "START armed hoverboard gameplay validation\n");
        var oldItem = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>("Assets/_Project/Settings/Shop/magnetic_hoverboard.asset");
        var item = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>(AuthorArmedHoverboardGameplay.ItemPath);
        var catalogue = new SerializedObject(AssetDatabase.LoadAssetAtPath<ShopCatalogue>(AuthorArmedHoverboardGameplay.CataloguePath)).FindProperty("m_items");
        bool hasOld = false, hasNew = false;
        for (int i = 0; i < catalogue.arraySize; i++) { var value = catalogue.GetArrayElementAtIndex(i).objectReferenceValue; hasOld |= value == oldItem; hasNew |= value == item; }
        Check(!hasOld && hasNew && item.Price == oldItem.Price && item.Price == 8000, "Shop replaces old entry and preserves the 8,000 price");
        SessionState.SetBool(Pending, true); SessionState.SetBool(Pending + ".Failed", false);
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
        { SessionState.SetBool(Pending, false); failed = false; deadline = EditorApplication.timeSinceStartup + 180; probe = Probe(); routines.Clear(); routines.Push(probe); EditorApplication.update += Tick; }
        if (state == PlayModeStateChange.ExitingPlayMode) EditorApplication.update -= Tick;
        if (state == PlayModeStateChange.EnteredEditMode && Application.isBatchMode) EditorApplication.Exit(SessionState.GetBool(Pending + ".Failed", false) ? 1 : 0);
    }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Validation timeout");
            if (remote != null && remote.IsClientStarted)
                foreach (var obj in remote.ClientManager.Objects.Spawned.Values)
                    foreach (var collider in obj.GetComponentsInChildren<Collider>()) collider.enabled = false;
            while (routines.Count > 0)
            {
                var routine = routines.Peek();
                if (!routine.MoveNext()) { routines.Pop(); continue; }
                if (routine.Current is IEnumerator nested) { routines.Push(nested); continue; }
                return;
            }
            Finish();
        }
        catch (Exception error) { failed = true; File.AppendAllText(Result, "FAIL: " + error + "\n"); Finish(); }
    }
    static void Finish()
    {
        EditorApplication.update -= Tick; probe = null;
        SessionState.SetBool(Pending + ".Failed", failed);
        if (remote != null) remote.ClientManager.StopConnection();
        if (host != null) { host.ServerManager.StopConnection(false); host.ClientManager.StopConnection(); }
        EditorApplication.ExitPlaymode();
    }
    static IEnumerator Probe()
    {
        Application.runInBackground = true;
        Vector3 origin = new(20000, 0, 20000);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = origin + Vector3.down * .5f; floor.transform.localScale = new Vector3(200, 1, 200);
        var boot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab"));
        host = boot.GetComponentInChildren<NetworkManager>();
        Object.DestroyImmediate(host.GetComponent<CouchGuys.Networking.NeighbourhoodPlayerSpawner>());
        yield return null;
        host.TransportManager.Transport.SetMaximumClients(4); host.TransportManager.Transport.SetPort(7793);
        host.ServerManager.StartConnection(); host.ClientManager.StartConnection();
        float until = Time.realtimeSinceStartup + 20;
        while ((!host.IsClientStarted || host.ServerManager.Clients.Count == 0) && Time.realtimeSinceStartup < until) yield return null;
        Check(host.IsClientStarted && host.ServerManager.Clients.Count > 0, "FishNet host connected");
        var owner = host.ServerManager.Clients.Values.First(); host.SceneManager.AddConnectionToScene(owner, SceneManager.GetActiveScene());
        var boardPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(AuthorArmedHoverboardGameplay.PrefabPath);
        var boardObject = Object.Instantiate(boardPrefab, origin + Vector3.up * .42f, Quaternion.identity);
        host.ServerManager.Spawn(boardObject); var board = boardObject.GetComponent<MagneticHoverboardController>(); var body = board.GetComponent<Rigidbody>();
        var playerPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Players/Player.prefab");
        var driverObj = Object.Instantiate(playerPrefab, board.MountPosition + Vector3.right, Quaternion.identity); host.ServerManager.Spawn(driverObj, owner);
        yield return Wait(.8f);
        var driver = driverObj.GetComponent<PlayerHoverboardInteractor>();
        driverObj.GetComponent<CouchGuys.Input.PlayerInputReader>().enabled = false;
        driverObj.GetComponent<ThirdPersonPlayerController>().enabled = false;
        File.AppendAllText(Result, $"MOUNT can={driver.CanMount} owner={driver.IsOwner} spawn={driver.IsSpawned} server={board.IsServerInitialized} speed={board.Speed} distance={Vector3.Distance(driver.transform.position, board.MountPosition)} player={driver.transform.position} mount={board.MountPosition} health={driverObj.GetComponent<PlayerHealth>().IsAlive}\n");
        Call(driver, "RequestInteractionServerRpc", boardObject, false); yield return Wait(.2f);
        Check(board.Driver == driverObj && driver.CurrentBoard == board, "New prefab mounts as a drivable vehicle");
        Check(board.DriverAnchor.position.z < board.transform.TransformPoint(new Vector3(0, 0, 1.35f)).z && board.Settings.StandingDriver,
            "Standing driver anchor is behind the gun");
        var passengerObj = Object.Instantiate(playerPrefab, board.transform.TransformPoint(new Vector3(0, 1.35f, -1.25f)), Quaternion.identity);
        host.ServerManager.Spawn(passengerObj, owner);
        yield return Wait(.3f);
        var passenger = passengerObj.GetComponent<PlayerHoverboardInteractor>(); var motor = passengerObj.GetComponent<ThirdPersonPlayerController>();
        passengerObj.GetComponent<CouchGuys.Input.PlayerInputReader>().enabled = false;
        motor.enabled = true;
        yield return Wait(1f);
        Check(passenger.RidingBoard == board, "Landing on the deck automatically boards a passenger");
        Check(passengerObj.GetComponent<CharacterController>().enabled && !passenger.IsMounted, "Deck passenger keeps normal locomotion and jump controls");
        typeof(PlayerHoverboardInteractor).GetField("m_nextInput", Private).SetValue(driver, float.MaxValue);
        Vector3 emptyStart = board.transform.InverseTransformPoint(passengerObj.transform.position);
        float emptyUntil = Time.time + 1.5f;
        while (Time.time < emptyUntil) { board.SetInputServer(driverObj, new Vector2(.15f, 1)); yield return null; }
        File.AppendAllText(Result, $"EMPTY {emptyStart} -> {board.transform.InverseTransformPoint(passenger.transform.position)} riding={passenger.RidingBoard!=null} driver={board.transform.InverseTransformPoint(driver.transform.position)}\n");
        Check(passenger.RidingBoard == board && Vector3.Distance(emptyStart, board.transform.InverseTransformPoint(passengerObj.transform.position)) < .3f,
            "Empty-handed passenger follows driven movement and rotation");
        float brakeUntil = Time.time + 3; while (Time.time < brakeUntil) { board.SetInputServer(driverObj, Vector2.zero); yield return null; }
        var couchObj = Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Couch.prefab"), passengerObj.transform.position + Vector3.right * 1.2f + Vector3.up, Quaternion.identity);
        host.ServerManager.Spawn(couchObj); var couch = couchObj.GetComponent<CouchCarryController>(); couch.AssignDeliveryServer(987);
        yield return null;
        var grab = typeof(CouchCarryController).GetMethod("TryGrabPointServer", Private, null, new[] { typeof(PlayerCouchCarrier), typeof(int) }, null);
        Check((bool)grab.Invoke(couch, new object[] { passengerObj.GetComponent<PlayerCouchCarrier>(), 0 }), "Passenger can retain a normal couch grip");
        Check(!(bool)Call(couch, "MountOnHoverboardServer", board, null), "Direct server couch-mount contract rejects new board");
        Check(!(bool)Call(board, "TryAutoLoadCouchServer", couch, true), "Automatic couch mounting is rejected");
        Check(!board.InteractMagnetServer(passenger), "Manual magnet interaction is rejected");
        yield return Wait(.5f);
        Check(passengerObj.GetComponent<PlayerCouchCarrier>().IsCarrying && !couch.IsLoaded && couch.CarryingPlayersBoard == board,
            "Couch stays held by its passenger without becoming cargo");
        typeof(PlayerHoverboardInteractor).GetField("m_nextInput", Private).SetValue(driver, float.MaxValue);
        Vector3 start = board.transform.position;
        Vector3 localStart = board.transform.InverseTransformPoint(passengerObj.transform.position);
        float driveUntil = Time.time + 2;
        float nextSample = 0;
        while (Time.time < driveUntil)
        {
            board.SetInputServer(driverObj, new Vector2(.20f, 1));
            if (Time.time >= nextSample)
            {
                nextSample = Time.time + .2f;
                File.AppendAllText(Result, $"SAMPLE local={board.transform.InverseTransformPoint(passenger.transform.position)} ride={passenger.RidingBoard!=null} couch={board.transform.InverseTransformPoint(couch.transform.position)} vertical={typeof(ThirdPersonPlayerController).GetField("m_verticalVelocity",Private).GetValue(motor)}\n");
            }
            yield return null;
        }
        Vector3 localEnd = board.transform.InverseTransformPoint(passengerObj.transform.position);
        File.AppendAllText(Result, $"DRIVE passenger local {localStart} -> {localEnd}; grip={passengerObj.GetComponent<PlayerCouchCarrier>().IsCarrying}; board={passenger.RidingBoard}\n");
        Check(Vector3.Distance(start, board.transform.position) > 5 && passenger.RidingBoard == board && Vector3.Distance(localStart, localEnd) < .65f,
            "Passenger follows driven translation and turning without sliding off");
        Check(passengerObj.GetComponent<PlayerCouchCarrier>().IsCarrying && !couch.IsLoaded && couch.ActiveCarrierCount == 1 && couch.DeliveryId == 987,
            "Moving and turning preserves the held couch and delivery identity");
        float stop = Time.time + 4; while (Time.time < stop) { board.SetInputServer(driverObj, Vector2.zero); yield return null; }
        // A late observer must reconstruct both player and held-couch platform frames.
        var remoteRoot = new GameObject("Armed hoverboard independent client"); remoteRoot.SetActive(false); remote = remoteRoot.AddComponent<NetworkManager>();
        typeof(NetworkManager).GetField("_persistence", Private).SetValue(remote, NetworkManager.PersistenceType.AllowMultiple);
        typeof(NetworkManager).GetField("_dontDestroyOnLoad", Private).SetValue(remote, false); remote.SpawnablePrefabs = host.SpawnablePrefabs;
        remoteRoot.SetActive(true); yield return null;
        remote.TransportManager.Transport.SetClientAddress("127.0.0.1"); remote.TransportManager.Transport.SetPort(7793); remote.ClientManager.StartConnection();
        until = Time.realtimeSinceStartup + 15;
        while ((!remote.IsClientStarted || host.ServerManager.Clients.Count < 2) && Time.realtimeSinceStartup < until) yield return null;
        Check(remote.IsClientOnlyStarted && host.ServerManager.Clients.Count == 2, "Independent late client connected");
        var remoteOwner = host.ServerManager.Clients.Values.First(c => c.ClientId != owner.ClientId);
        host.SceneManager.AddConnectionToScene(remoteOwner, SceneManager.GetActiveScene());
        until = Time.realtimeSinceStartup + 10;
        while ((!remote.ClientManager.Objects.Spawned.ContainsKey(couchObj.ObjectId) || !remote.ClientManager.Objects.Spawned.ContainsKey(passengerObj.ObjectId)) && Time.realtimeSinceStartup < until) yield return null;
        yield return Wait(.8f);
        var remoteBoard = remote.ClientManager.Objects.Spawned[boardObject.ObjectId].GetComponent<MagneticHoverboardController>();
        var remotePassenger = remote.ClientManager.Objects.Spawned[passengerObj.ObjectId].GetComponent<PlayerHoverboardInteractor>();
        var remoteCouch = remote.ClientManager.Objects.Spawned[couchObj.ObjectId].GetComponent<CouchCarryController>();
        Check(remotePassenger.RidingBoard == remoteBoard && remoteCouch.CarryingPlayersBoard == remoteBoard && !remoteCouch.IsLoaded,
            "Late client reconstructs deck passenger and held couch, with no cargo mount");
        Vector3 hostLocal = board.transform.InverseTransformPoint(passengerObj.transform.position);
        Vector3 replicaLocal = remoteBoard.transform.InverseTransformPoint(remotePassenger.transform.position);
        Check(Vector3.Distance(hostLocal, replicaLocal) < .3f, "Observer renders the same deck-relative passenger pose");
        // Takeoff uses the same hook called by normal locomotion after its jump impulse.
        typeof(ThirdPersonPlayerController).GetField("m_verticalVelocity", Private).SetValue(motor, 7.75f);
        float jumpStart = passengerObj.transform.position.y;
        passenger.ConsumeDeckDisplacement(true); yield return Wait(.25f);
        Check(passengerObj.transform.position.y > jumpStart + .2f, "Passenger retains an ordinary upward jump from the deck");
        Check(passenger.RidingBoard == null && passengerObj.GetComponent<PlayerCouchCarrier>().IsCarrying, "Jump takeoff detaches the passenger without dropping the couch");
        motor.Teleport(board.transform.position + Vector3.right * 4 + Vector3.up, Quaternion.identity);
        passengerObj.GetComponent<NetworkTransform>().Teleport(); yield return Wait(.4f);
        Check(couch.CarryingPlayersBoard == null && !couch.IsLoaded, "Leaving the deck restores ordinary carried-couch networking");
        // Land again while the grip already exists, rather than grabbing after boarding.
        motor.Teleport(board.transform.TransformPoint(new Vector3(0, 1.1f, -1.3f)), Quaternion.identity);
        passengerObj.GetComponent<NetworkTransform>().Teleport();
        yield return Wait(1.4f);
        Check(passenger.RidingBoard == board && passengerObj.GetComponent<PlayerCouchCarrier>().IsCarrying && !couch.IsLoaded,
            "Landing while already holding a couch boards normally and retains the grip");
        Call(passenger, "LeaveDeck", false);
        motor.Teleport(board.transform.position + Vector3.left * 5, Quaternion.identity);
        passengerObj.GetComponent<NetworkTransform>().Teleport();
        yield return Wait(.3f);
        // Remote owner boarding goes through the actual owner-to-server RPC.
        var shape = playerPrefab.GetComponent<CharacterController>();
        var remoteLocal = new Vector3(0, .96f - (shape.center.y - shape.height * .5f), -1.35f);
        var remotePlayerObj = Object.Instantiate(playerPrefab, board.transform.TransformPoint(remoteLocal), Quaternion.identity);
        host.ServerManager.Spawn(remotePlayerObj, remoteOwner); remotePlayerObj.GetComponent<ThirdPersonPlayerController>().enabled = false;
        until = Time.realtimeSinceStartup + 10;
        while (!remote.ClientManager.Objects.Spawned.ContainsKey(remotePlayerObj.ObjectId) && Time.realtimeSinceStartup < until) yield return null;
        yield return Wait(.4f);
        var remotePlayer = remote.ClientManager.Objects.Spawned[remotePlayerObj.ObjectId];
        remotePlayer.GetComponent<ThirdPersonPlayerController>().enabled = false;
        var remoteRider = remotePlayer.GetComponent<PlayerHoverboardInteractor>();
        remoteRider.enabled = false; // Replica colliders are deliberately inert in this shared Physics world.
        Call(remoteRider, "BeginDeckRide", remoteBoard);
        Check(remoteRider.RidingBoard == remoteBoard, "Remote landing predicts support immediately, before server acknowledgement");
        yield return Wait(.6f);
        Check(remoteRider.RidingBoard == remoteBoard && remotePlayerObj.GetComponent<PlayerHoverboardInteractor>().RidingBoard == board,
            "Independent owner boards through a validated network RPC");
        var invalid = new HoverboardRiderPose { Board = remoteBoard.NetworkObject, Position = Vector3.one * 500, Yaw = 0 };
        Call(remoteRider, "RequestDeckRideServerRpc", invalid); yield return Wait(.2f);
        Check(Vector3.Distance(board.transform.InverseTransformPoint(remotePlayerObj.transform.position), remoteLocal) < .5f,
            "Out-of-deck network pose request is rejected");
        body.isKinematic = true;
        Vector3 before = remotePlayer.transform.position;
        board.transform.position += Vector3.forward * .5f; body.position = board.transform.position;
        board.GetComponent<NetworkTransform>().Teleport(); yield return Wait(.4f);
        Vector3 delta = remoteRider.ConsumeDeckDisplacement(); remotePlayer.transform.position += delta;
        Check(delta.magnitude > .2f && delta.magnitude < 1.5f, "Independent owner consumes board movement in its locomotion frame");
        Call(remoteRider, "RequestDeckRideServerRpc", default(HoverboardRiderPose)); yield return Wait(.3f);
        Check(remotePlayerObj.GetComponent<PlayerHoverboardInteractor>().RidingBoard == null, "Remote passenger can leave the deck");
        board.ApplyBulletDamageServer(board.Settings.MaximumHealth / Mathf.Max(.001f, board.Settings.BulletDamage(1)) + 1);
        yield return Wait(.3f);
        Check(board.IsDestroyed && board.Driver == null, "Vehicle destruction still releases the driver");
        File.AppendAllText(Result, "COMPLETE: shop, driver, deck landing, moving/turning with held couch, takeoff, late join, remote RPC authority and destruction passed.\n");
    }
}
