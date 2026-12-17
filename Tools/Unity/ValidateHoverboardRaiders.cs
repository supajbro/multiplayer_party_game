using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using FishNet.Component.Transforming;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit isolated batch validation. Does not author/overwrite gameplay assets.
[InitializeOnLoad]
public static class ValidateHoverboardRaiders
{
    const string Pending = "HoverboardRaiders.Pending", Result = "Logs/hoverboard-raiders-validation.txt";
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly Stack<IEnumerator> routines = new();
    static NetworkManager host, remote;
    static double deadline;
    static bool failed;
    static NavMeshDataInstance navigation;
    static ValidateHoverboardRaiders() { EditorApplication.playModeStateChanged += State; }
    static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); File.AppendAllText(Result, "PASS: " + message + "\n"); }
    static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Fields).GetValue(target);
    static void Set(object target, string field, object value) => target.GetType().GetField(field, Fields).SetValue(target, value);
    static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Fields).Invoke(target, args);
    static IEnumerator Wait(float seconds) { float until = Time.time + seconds; while (Time.time < until) yield return null; }
    public static void Run()
    {
        Directory.CreateDirectory("Logs"); File.WriteAllText(Result, "START hoverboard raiders validation\n");
        try
        {
            var board = AssetDatabase.LoadAssetAtPath<HoverboardRaider>(AuthorHoverboardRaiders.BoardPath);
            Check(board != null && board.Board.CanShoot && !board.Board.AllowsCouchMounting && !board.Board.AllowsDeckRiders,
                "Saved enemy board has turret, disables couch mounting and player deck riding");
            var collection = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.SinglePrefabObjects>("Assets/DefaultPrefabObjects.asset");
            var gameplayCollection = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.SinglePrefabObjects>("Assets/_Project/Settings/NetworkSpawnablePrefabs.asset");
            foreach (string path in new[] { AuthorHoverboardRaiders.BoardPath,
                AuthorHoverboardRaiders.Folder + "/Raider_Pistol.prefab", AuthorHoverboardRaiders.Folder + "/Raider_AssaultRifle.prefab" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
                Check(prefab != null && collection.Prefabs.Contains(prefab) && gameplayCollection.Prefabs.Contains(prefab), "Both network collections register " + Path.GetFileName(path));
                Check(prefab.NetworkBehaviours.Count == prefab.GetComponents<NetworkBehaviour>().Length &&
                    prefab.NetworkBehaviours.All(b => b != null), "Network behaviour references resolve for " + Path.GetFileName(path));
                if (prefab.TryGetComponent(out ThiefNavigator nav))
                    Check(nav.IsCombatOnly && !((ICouchCarrierServer)nav).IsCarrierAvailable, "Saved crew cannot steal couches: " + path);
            }
            for (int i = 0; i < 4; i++) Check(board.GetAnchor(i) != null, "Saved editable crew anchor " + i);
            foreach (string tier in new[] { "Easy", "Medium", "Hard" })
            {
                var config = AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>(AuthorHoverboardRaiders.Settings + "/" + tier + "Delivery.asset");
                var spawn = config.HoverboardRaiders;
                Check(spawn != null && spawn.Prefab == board.NetworkObject, tier + " tier references its raider spawn settings");
                if (tier == "Easy") Check(!spawn.CanSpawn(0, 0, 0) && spawn.MaxSpawnsPerDelivery == 0 && spawn.SpawnChance == 0,
                    "Easy starts disabled with zero chance and budget");
                else
                {
                    Check(spawn.CanSpawn(0, 0, 0) && !spawn.CanSpawn(spawn.MaxSpawnsPerDelivery, 0, 0) &&
                        !spawn.CanSpawn(0, spawn.MaxActiveBoards, 0) && !spawn.CanSpawn(0, 0, 1),
                        tier + " chance, lifetime budget and simultaneous limit work independently");
                }
            }
            SessionState.SetBool(Pending, true); SessionState.SetBool(Pending + ".Failed", false);
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e) { File.AppendAllText(Result, "FAIL: " + e + "\n"); EditorApplication.Exit(1); }
    }
    static void State(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
        {
            // FishNet/package define initialization can request compilation after entering Play.
            // Keep the explicit probe intact until it has shut down its sockets and exited Play.
            EditorApplication.LockReloadAssemblies();
            SessionState.SetBool(Pending, false); failed = false; deadline = EditorApplication.timeSinceStartup + 180;
            routines.Clear(); routines.Push(Probe()); EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.ExitingPlayMode) EditorApplication.update -= Tick;
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Pending + ".Done", false))
        {
            EditorApplication.UnlockReloadAssemblies();
            EditorApplication.Exit(SessionState.GetBool(Pending + ".Failed", false) ? 1 : 0);
        }
    }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Runtime validation timeout");
            // Two clients share this test's physics scene; observer copies must not collide with the host world.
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
        catch (Exception e) { failed = true; File.AppendAllText(Result, "FAIL: " + e + "\n"); Finish(); }
    }
    static void Finish()
    {
        EditorApplication.update -= Tick;
        if (remote != null) remote.ClientManager.StopConnection();
        if (host != null) { host.ClientManager.StopConnection(); host.ServerManager.StopConnection(false); }
        if (navigation.valid) navigation.Remove();
        SessionState.SetBool(Pending + ".Failed", failed); SessionState.SetBool(Pending + ".Done", true);
        EditorApplication.ExitPlaymode();
    }
    static PlayerHealth Player(Vector3 position, FishNet.Connection.NetworkConnection owner)
    {
        var obj = Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Players/Player.prefab"), position, Quaternion.identity);
        var health = obj.GetComponent<PlayerHealth>(); Set(health, "m_wheelieSettings", null); Set(health, "m_maxHealth", 10000f);
        Set(health, "m_knockdownDamageFraction", 1f);
        host.ServerManager.Spawn(obj, owner);
        obj.GetComponent<CouchGuys.Input.PlayerInputReader>().enabled = false;
        obj.GetComponent<ThirdPersonPlayerController>().enabled = false;
        foreach (var vfx in obj.GetComponentsInChildren<RobotHoverVFX>(true)) vfx.enabled = false;
        return health;
    }
    static HoverboardRaider Squad(Vector3 position)
    {
        var obj = Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>(AuthorHoverboardRaiders.BoardPath), position, Quaternion.identity);
        host.ServerManager.Spawn(obj); var raider = obj.GetComponent<HoverboardRaider>();
        Check(raider.SpawnCrewServer(), "Server spawns the complete saved four-enemy crew"); return raider;
    }
    static IEnumerator Probe()
    {
        Application.runInBackground = true;
        Vector3 origin = new(20000, 0, 20000);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Raider test ground"; floor.transform.position = origin - Vector3.up * .5f;
        floor.transform.localScale = new Vector3(250, 1, 250);
        var source = new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box,
            transform = Matrix4x4.TRS(floor.transform.position, Quaternion.identity, Vector3.one), size = floor.transform.localScale, area = 0 };
        var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), new List<NavMeshBuildSource> { source },
            new Bounds(origin, new Vector3(250, 10, 250)), Vector3.zero, Quaternion.identity);
        navigation = NavMesh.AddNavMeshData(data);
        Check(navigation.valid && NavMesh.SamplePosition(origin, out _, 2, NavMesh.AllAreas), "Isolated walkable test ground baked");
        var boot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab"));
        host = boot.GetComponentInChildren<NetworkManager>();
        Object.DestroyImmediate(host.GetComponent<CouchGuys.Networking.NeighbourhoodPlayerSpawner>());
        // Exercise networking and combat without the application's local pause/menu controller.
        Object.DestroyImmediate(host.GetComponent<CouchGuys.Networking.GameplaySessionController>());
        yield return null;
        host.TransportManager.Transport.SetMaximumClients(4); host.TransportManager.Transport.SetPort(7797);
        host.ServerManager.StartConnection(); host.ClientManager.StartConnection();
        float until = Time.realtimeSinceStartup + 20;
        while ((!host.IsClientStarted || host.ServerManager.Clients.Count == 0) && Time.realtimeSinceStartup < until) yield return null;
        Check(host.IsClientStarted && host.ServerManager.Clients.Count > 0, "FishNet host connects");
        var owner = host.ServerManager.Clients.Values.First(); host.SceneManager.AddConnectionToScene(owner, SceneManager.GetActiveScene());
        var near = Player(origin + Vector3.forward * 35, owner);
        var far = Player(origin + new Vector3(12, 0, 48), owner);
        var squad = Squad(origin + Vector3.up * .42f); var board = squad.Board;
        yield return Wait(.7f);
        Check(squad.Crew.Count == 4 && board.Driver == squad.Crew[0].NetworkObject && squad.Crew.All(n => n.IsRidingHoverboard),
            "Driver and three rear shooters stay mounted without cargo");
        Check(squad.Crew.All(n => !((ICouchCarrierServer)n).IsCarrierAvailable && !n.IsCarrying && n.CanAttack),
            "Mounted crew can attack players and cannot carry couches");
        Check(squad.Target == near, "Squad initially chooses the closest player");
        Check(!squad.AllowsPlayerDriving && !board.TryMountServer(near.GetComponent<PlayerHoverboardInteractor>()),
            "Players cannot claim a board while its original driver is alive");
        Vector3 start = board.transform.position;
        yield return Wait(2.5f);
        Check(Vector3.Distance(start, board.transform.position) > 2, "Enemy driver pursues the player using the physical board motor");
        for (int i = 0; i < 4; i++)
            Check(Vector3.Distance(squad.Crew[i].transform.position, squad.GetAnchor(i).position) < .25f, "Crew follows moving anchor " + i);
        float before = squad.Crew[1].GetComponent<ThiefHealth>().CurrentHealth;
        squad.Crew[1].GetComponent<ThiefHealth>().ApplyBulletDamageServer(5, Vector3.forward, 2, squad.Crew[1].transform.position, far);
        Check(squad.Crew[1].GetComponent<ThiefHealth>().CurrentHealth == before - 5 && squad.Crew[1].IsRidingHoverboard,
            "Surviving bullet hit damages an individual shooter without ejecting them");
        board.ApplyBulletDamageServer(20, far);
        yield return Wait(2.2f);
        Check(squad.Target == far, "Damage to both crew and board makes the highest-damage player the shared target");
        squad.Crew[2].GetComponent<ThiefHealth>().ApplyBulletDamageServer(30, Vector3.forward, 0, squad.Crew[2].transform.position, near);
        yield return Wait(2.2f);
        Check(squad.Target == near, "A higher accumulated damage contributor takes aggro after the switch delay");
        Set(squad, "m_damageMemorySeconds", 1f); yield return Wait(1.6f);
        var closestPlayer = (near.transform.position - board.transform.position).sqrMagnitude <=
            (far.transform.position - board.transform.position).sqrMagnitude ? near : far;
        Check((PlayerHealth)Call(squad, "ChooseTargetServer") == closestPlayer, "Expired damage history falls back to closest player");

        // Freeze translation to make the weapon and late-join checks deterministic.
        board.GetComponent<Rigidbody>().isKinematic = true;
        near.GetComponent<CharacterController>().enabled = false;
        near.transform.position = board.transform.position + Vector3.forward * 12;
        near.GetComponent<CharacterController>().enabled = true;
        near.GetComponent<NetworkTransform>().Teleport();
        Physics.SyncTransforms(); yield return Wait(1.2f);
        int sequence = Get<int>(board, "m_blastSequence");
        yield return Wait(3.2f);
        Check(Get<int>(board, "m_blastSequence") > sequence, "Enemy driver aims and fires the front turret automatically");
        CaptureSquad(squad);
        float playerHealth = near.CurrentHealth;
        var weapon = squad.Crew[1].GetComponent<EnemyWeapon>();
        weapon.SetTargetServer(near); Set(weapon, "m_aimDirection", (near.AimPoint - squad.Crew[1].transform.position).normalized);
        var weaponSettings = Object.Instantiate(Get<ThiefSettings>(weapon, "m_settings"));
        weaponSettings.Combat.MissChance = 0; weaponSettings.Combat.SpreadAngle = 0; Set(weapon, "m_settings", weaponSettings);
        Set(weapon, "m_aimDirection", (near.AimPoint - (Vector3)Call(weapon, "GetMuzzlePosition")).normalized);
        Call(weapon, "FireServer");
        Check(near.CurrentHealth < playerHealth, "Rear gunfire passes own squad and damages the player");
        Check(!board.TryShootServer(near.NetworkObject), "A non-driver cannot fire the enemy turret");

        var remoteRoot = new GameObject("Raider independent late client"); remoteRoot.SetActive(false);
        remote = remoteRoot.AddComponent<NetworkManager>(); Set(remote, "_persistence", NetworkManager.PersistenceType.AllowMultiple);
        Set(remote, "_dontDestroyOnLoad", false); remote.SpawnablePrefabs = host.SpawnablePrefabs;
        remoteRoot.SetActive(true); yield return null;
        remote.TransportManager.Transport.SetClientAddress("127.0.0.1"); remote.TransportManager.Transport.SetPort(7797); remote.ClientManager.StartConnection();
        until = Time.realtimeSinceStartup + 15;
        while ((!remote.IsClientStarted || host.ServerManager.Clients.Count < 2) && Time.realtimeSinceStartup < until) yield return null;
        Check(remote.IsClientOnlyStarted && host.ServerManager.Clients.Count == 2, "Independent late observer connects");
        var remoteOwner = host.ServerManager.Clients.Values.First(c => c.ClientId != owner.ClientId);
        host.SceneManager.AddConnectionToScene(remoteOwner, SceneManager.GetActiveScene());
        until = Time.realtimeSinceStartup + 10;
        while (!remote.ClientManager.Objects.Spawned.ContainsKey(squad.Crew[3].ObjectId) && Time.realtimeSinceStartup < until) yield return null;
        yield return Wait(1);
        for (int i = 0; i < 4; i++)
        {
            var observer = remote.ClientManager.Objects.Spawned[squad.Crew[i].ObjectId].GetComponent<ThiefNavigator>();
            var observerBoard = remote.ClientManager.Objects.Spawned[board.ObjectId].GetComponent<HoverboardRaider>();
            Check(observer.IsRidingHoverboard && observer.CombatSquad == observerBoard &&
                Vector3.Distance(observer.transform.position, observerBoard.GetAnchor(i).position) < .25f,
                "Late observer reconstructs crew mount, squad and distinct anchor " + i);
        }
        var killed = squad.Crew[1]; killed.GetComponent<ThiefHealth>().ApplyBulletDamageServer(1000, Vector3.right, 1, killed.transform.position, near);
        yield return Wait(.3f);
        Check(!killed.GetComponent<ThiefHealth>().IsAlive && !killed.IsRidingHoverboard && !board.IsDestroyed && squad.Crew[0].IsRidingHoverboard,
            "Killing one rear shooter leaves the driver and board alive");
        squad.Crew[0].GetComponent<ThiefHealth>().ApplyBulletDamageServer(1000, Vector3.right, 1, squad.Crew[0].transform.position, near);
        yield return Wait(.5f);
        Check(board.Driver == null && squad.Crew.All(n => !n.IsRidingHoverboard) && !board.IsDestroyed,
            "Driver death stops pursuit and dismounts the surviving shooters");
        Check(squad.Crew.Where(n => n.GetComponent<ThiefHealth>().IsAlive).All(n => n.IsCombatOnly && !((ICouchCarrierServer)n).IsCarrierAvailable),
            "Dismounted survivors remain combat-only and cannot switch to theft");
        yield return PlayerCaptureProbe(squad, near);
        var second = Squad(origin + Vector3.right * 25 + Vector3.up * .42f);
        second.Board.ApplyBulletDamageServer(100000, near);
        yield return Wait(.3f);
        Check(second.Board.IsDestroyed && second.Board.Driver == null && second.Crew.All(n => !n.IsRidingHoverboard),
            "Destroying the hoverboard releases all four independently living occupants");
        Check(second.Crew.All(n => n.GetComponent<ThiefHealth>().IsAlive), "Board destruction does not silently delete living crew");
        Check(!second.AllowsPlayerDriving, "Destroyed raider boards cannot be captured");
        var dismounted = Squad(origin + Vector3.right * 55 + Vector3.up * .42f);
        Call(dismounted.Crew[0], "ReleaseHoverboardServer");
        yield return Wait(.2f);
        Check(dismounted.Crew[0].GetComponent<ThiefHealth>().IsAlive && !dismounted.AllowsPlayerDriving,
            "An empty driver seat caused by dismounting does not unlock capture");
        dismounted.Crew[0].GetComponent<ThiefHealth>().ApplyDamageServer(1000, Vector3.forward, 0, near);
        yield return Wait(.2f);
        Check(dismounted.AllowsPlayerDriving, "Killing the original driver on foot also unlocks their board");
        Set(dismounted, "m_allowPlayerCapture", false);
        Check(!dismounted.AllowsPlayerDriving, "Inspector capture setting can disable player takeover");
        dismounted.DespawnSquadServer();
        var playerBoardObject = Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab"),
            origin - Vector3.right * 25 + Vector3.up * .42f, Quaternion.identity);
        host.ServerManager.Spawn(playerBoardObject);
        var playerBoard = playerBoardObject.GetComponent<MagneticHoverboardController>();
        playerBoard.GetComponent<Rigidbody>().isKinematic = true;
        var regressionPlayer = Player(playerBoard.MountPosition + Vector3.right, owner);
        Check(playerBoard.TryMountServer(regressionPlayer.GetComponent<PlayerHoverboardInteractor>()) &&
            playerBoard.WeaponSettings.Minigun.BulletPrefab != null, "Purchased hoverboard permits mounting with its minigun");
        playerBoard.ReleaseDriverServer(regressionPlayer.NetworkObject);
        host.ServerManager.Despawn(playerBoardObject); host.ServerManager.Despawn(regressionPlayer.NetworkObject);
        yield return SpawnerProbe(origin, near);
        squad.DespawnSquadServer(); second.DespawnSquadServer();
        File.AppendAllText(Result, "COMPLETE: saved assets, combat-only behaviour, physical pursuit, damage aggro, weapons, late observer, individual deaths, player capture, reciprocal combat, board destruction, delivery budgets and captured-vehicle cleanup.\n");
    }

    static IEnumerator MountPlayer(MagneticHoverboardController board, PlayerHealth player)
    {
        var capsule = player.GetComponent<CharacterController>(); capsule.enabled = false;
        player.transform.position = board.MountPosition + board.transform.right * .8f;
        capsule.enabled = true; player.GetComponent<NetworkTransform>().Teleport(); Physics.SyncTransforms();
        var interactor = player.GetComponent<PlayerHoverboardInteractor>();
        Set(interactor, "m_nextServerInteraction", 0f);
        Call(interactor, "RequestInteractionServerRpc", board.NetworkObject, false);
        yield return Wait(.3f);
        if (board.Driver != player.NetworkObject || interactor.CurrentBoard != board)
            File.AppendAllText(Result,$"MOUNT diagnostic: driver={board.Driver}, current={interactor.CurrentBoard}, canMount={interactor.CanMount}, speed={board.Speed}, range={board.IsInMountRange(player.transform.position)}, health={player.CurrentHealth}, owner={interactor.IsOwner}\n");
        Check(board.Driver == player.NetworkObject && interactor.CurrentBoard == board,
            "Normal player interaction mounts the unlocked raider board");
    }

    static IEnumerator PlayerCaptureProbe(HoverboardRaider squad, PlayerHealth player)
    {
        var board = squad.Board;
        var crewWeapons = squad.Crew.Where(n => n != null && n.GetComponent<ThiefHealth>().IsAlive).Select(n => n.GetComponent<EnemyWeapon>()).ToArray();
        foreach (var weapon in crewWeapons) weapon.enabled = false;
        float remainingHealth = board.Health;
        Check(squad.AllowsPlayerDriving && !squad.IsCaptured, "Driver death unlocks the board before any player claims it");
        yield return MountPlayer(board, player);
        Check(squad.IsCaptured && board.Health == remainingHealth, "Capture keeps the exact remaining vehicle health");
        foreach (var weapon in crewWeapons) weapon.enabled = true;
        var interactor = player.GetComponent<PlayerHoverboardInteractor>();
        Set(interactor, "m_nextInput", Time.unscaledTime + 100f);
        var command = new Vector2(.2f,.7f); board.SetInputServer(player.NetworkObject, command);
        Call(squad, "Update");
        Check(Get<Vector2>(board,"m_input") == command, "Enemy AI does not overwrite a captured vehicle's player input");
        var body = board.GetComponent<Rigidbody>(); body.isKinematic = false;
        Vector3 start = board.transform.position;
        float driveUntil = Time.time + 1.6f;
        while (Time.time < driveUntil) { board.SetInputServer(player.NetworkObject, command); yield return null; }
        Check(Vector3.Distance(start, board.transform.position) > 1 &&
            Vector3.Distance(player.transform.position, board.DriverAnchor.position) < .25f,
            "Player drives and turns the captured board while remaining attached to its driver anchor");
        body.isKinematic = true;
        Check(squad.Crew.Where(n => n != null && n.GetComponent<ThiefHealth>().IsAlive)
            .All(n => !n.IsRidingHoverboard && n.IsCombatOnly && n.CanAttack), "Surviving raiders stay hostile on foot after capture");

        var shooter = squad.Crew[3].GetComponent<EnemyWeapon>();
        var shootingSettings = Object.Instantiate(Get<ThiefSettings>(shooter,"m_settings"));
        shootingSettings.Combat.MissChance = 0; shootingSettings.Combat.SpreadAngle = 0; Set(shooter,"m_settings",shootingSettings);
        shooter.SetTargetServer(player);
        Set(shooter,"m_aimDirection", (shooter.AttackAimPoint - (Vector3)Call(shooter,"GetMuzzlePosition")).normalized);
        float before = board.Health; Call(shooter,"FireServer");
        Check(board.Health < before, "Former crew gunfire can damage the captured hoverboard");

        var victim = squad.Crew[2]; var victimHealth = victim.GetComponent<ThiefHealth>();
        victim.enabled = false; victimHealth.enabled = false; victim.GetComponent<NavMeshAgent>().enabled = false;
        var spot = board.WeaponOrigin + board.transform.forward * 7f; spot.y = 0;
        victim.transform.position = spot; Physics.SyncTransforms();
        var hurtbox = victim.GetComponent<Collider>();
        Check(!(bool)Call(board,"IgnoreWeaponCollider",hurtbox,player.NetworkObject), "Captured turret no longer ignores the original crew's hurtboxes");
        before = victimHealth.CurrentHealth;
        float burstUntil = Time.time + board.WeaponSettings.SpinUpSeconds + .4f;
        while (Time.time < burstUntil)
        {
            board.SetLookInputServer(player.NetworkObject, 0, (hurtbox.bounds.center - board.WeaponOrigin).normalized);
            Call(board, "SetMinigunTriggerServer", player.NetworkObject, true);
            yield return null;
        }
        Call(board, "SetMinigunTriggerServer", player.NetworkObject, false);
        Check(victimHealth.CurrentHealth < before, "Captured turret projectiles damage former crew");
        victim.enabled = true; victimHealth.enabled = true;
        var replica = remote.ClientManager.Objects.Spawned[board.ObjectId].GetComponent<HoverboardRaider>();
        Check(replica.IsCaptured && replica.AllowsPlayerDriving && replica.Board.Driver != null,
            "Connected observer receives player capture and driver state");

        remote.ClientManager.StopConnection(); yield return Wait(.8f);
        remote.ClientManager.StartConnection();
        float until = Time.realtimeSinceStartup + 15;
        while ((!remote.IsClientStarted || host.ServerManager.Clients.Count < 2) && Time.realtimeSinceStartup < until) yield return null;
        Check(remote.IsClientOnlyStarted && host.ServerManager.Clients.Count == 2, "Late client reconnects after vehicle capture");
        var connection = host.ServerManager.Clients.Values.First(c => c.ClientId != player.Owner.ClientId);
        host.SceneManager.AddConnectionToScene(connection,SceneManager.GetActiveScene());
        until = Time.realtimeSinceStartup + 10;
        while (!remote.ClientManager.Objects.Spawned.ContainsKey(board.ObjectId) && Time.realtimeSinceStartup < until) yield return null;
        yield return Wait(.6f);
        replica = remote.ClientManager.Objects.Spawned[board.ObjectId].GetComponent<HoverboardRaider>();
        var replicaPlayer = remote.ClientManager.Objects.Spawned[player.ObjectId].GetComponent<PlayerHoverboardInteractor>();
        Check(replica.IsCaptured && replica.AllowsPlayerDriving && replicaPlayer.CurrentBoard == replica.Board,
            "A client joining after capture reconstructs vehicle allegiance and player mount");
        Set(interactor,"m_nextInput",0f); interactor.ReleaseServer(true);
        yield return Wait(.5f);
        Check(squad.IsCaptured && squad.AllowsPlayerDriving && board.Driver == null,
            "Captured board stays available after dismount and original driver corpse despawn");
        yield return MountPlayer(board,player); interactor.ReleaseServer(true);
        Check(board.Driver == null && squad.IsCaptured, "Captured boards support normal repeated mounting and dismounting");
    }

    static void CaptureSquad(HoverboardRaider squad)
    {
        var originalPipeline = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
        var originalQuality = QualitySettings.renderPipeline;
        var renderer = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.UniversalRendererData>();
        var pipeline = UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset.Create(renderer);
        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        var ground = GameObject.Find("Raider test ground").GetComponent<Renderer>();
        var previousGround = ground.sharedMaterial;
        var groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        groundMaterial.SetColor("_BaseColor", new Color(.07f,.09f,.13f)); ground.sharedMaterial = groundMaterial;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.45f,.48f,.55f);
        var light = new GameObject("Squad review light").AddComponent<Light>(); light.type = LightType.Directional;
        light.intensity = 2; light.transform.rotation = Quaternion.Euler(45,-35,0);
        var camera = new GameObject("Squad review camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.035f,.05f,.08f);
        camera.orthographic = true; camera.orthographicSize = 3.1f; camera.nearClipPlane = .1f; camera.farClipPlane = 100;
        var target = new RenderTexture(1400,1000,24); camera.targetTexture = target;
        string output = Path.GetFullPath("../../Artifacts/HoverboardRaiders"); Directory.CreateDirectory(output);
        foreach (bool rear in new[] { false, true })
        {
            camera.transform.position = squad.transform.TransformPoint(new Vector3(7,5,rear ? -8 : 8));
            camera.transform.LookAt(squad.transform.position + Vector3.up * 1.3f);
            for (int i = 0; i < 3; i++) camera.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(1400,1000,TextureFormat.RGB24,false);
            texture.ReadPixels(new Rect(0,0,1400,1000),0,0); texture.Apply();
            File.WriteAllBytes(Path.Combine(output, rear ? "Rear.png" : "Front.png"), texture.EncodeToPNG());
            Object.Destroy(texture);
        }
        RenderTexture.active = null; camera.targetTexture = null; target.Release();
        Object.Destroy(camera.gameObject); Object.Destroy(light.gameObject); Object.Destroy(target);
        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = originalPipeline; QualitySettings.renderPipeline = originalQuality;
        ground.sharedMaterial = previousGround; Object.Destroy(groundMaterial);
        Object.Destroy(pipeline); Object.Destroy(renderer);
        Check(File.Exists(Path.Combine(output,"Rear.png")), "Rendered the actual running four-enemy squad from front and rear");
    }

    static IEnumerator SpawnerProbe(Vector3 origin, PlayerHealth player)
    {
        var root = new GameObject("Isolated delivery spawn manager"); root.SetActive(false);
        var manager = root.AddComponent<DeliveryManager>(); manager.enabled = false;
        root.GetComponent<CouchGuys.ProceduralGeneration.NeighbourhoodGenerator>().enabled = false;
        var spawner = root.AddComponent<EnemySpawnManager>(); spawner.enabled = false;
        FishNet.Managing.Object.ManagedObjects.InitializePrefab(root.GetComponent<NetworkObject>(), 0);
        root.SetActive(true);
        Set(spawner, "m_regionReady", true); Set(spawner, "m_deliveryManager", manager);
        var easy = AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>(AuthorHoverboardRaiders.Settings + "/EasyDelivery.asset");
        var medium = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>(AuthorHoverboardRaiders.Settings + "/MediumDelivery.asset"));
        var settings = Object.Instantiate(medium.HoverboardRaiders); settings.SpawnChance = 1; settings.InitialSpawnDelay = 0;
        settings.SpawnCheckInterval = .1f; settings.MinimumPlayerDistance = 15; settings.MaximumPlayerDistance = 22;
        Set(medium, "m_hoverboardRaiders", settings); Set(manager, "m_deliveryTiers", new[] { easy, medium, medium });
        var jobs = Get<SyncList<DeliveryInstance>>(manager, "m_deliveries");
        // A real network couch supplies delivery identity only; the squad never targets or touches it.
        var couch = Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Couch.prefab"),
            player.transform.position + Vector3.right * 6 + Vector3.up, Quaternion.identity);
        host.ServerManager.Spawn(couch);
        // This fixture does not spawn a dispatcher or run its lifecycle; populate its read-only input collection directly.
        jobs.Collection.Add(new DeliveryInstance { Id = 101, TierIndex = 0, Status = DeliveryState.Transport, CouchObjectId = couch.ObjectId });
        Call(spawner, "UpdateRaiderSpawning");
        var tracked = Get<IDictionary>(spawner, "m_raiderDeliveries");
        Check(tracked.Count == 0, "Actual spawner never schedules disabled Easy raiders");
        jobs.Collection.Add(new DeliveryInstance { Id = 102, TierIndex = 1, Status = DeliveryState.Transport, CouchObjectId = couch.ObjectId });
        yield return Wait(.6f); Call(spawner, "UpdateRaiderSpawning");
        Check(tracked.Contains(102), "Actual spawner tracks a separate Medium delivery budget");
        object runtime = tracked[102];
        for (int i = 0; i < 5 && Get<int>(runtime, "Total") == 0; i++)
        { yield return Wait(.6f); Call(spawner, "UpdateRaiderSpawning"); }
        Check(Get<int>(runtime, "Total") == 1, "Actual spawn uses a clear reachable position and consumes one lifetime budget");
        var boards = Get<List<HoverboardRaider>>(runtime, "Boards");
        boards[0].Board.ApplyBulletDamageServer(100000, player);
        yield return Wait(.6f); Call(spawner, "UpdateRaiderSpawning");
        Check(Get<int>(runtime, "Total") == 1 && boards.Count == 1, "Destroying a board does not replenish the per-delivery budget");
        jobs.Collection.Add(new DeliveryInstance { Id = 103, TierIndex = 2, Status = DeliveryState.Transport, CouchObjectId = couch.ObjectId });
        yield return Wait(.6f); Call(spawner, "UpdateRaiderSpawning");
        Check(tracked.Contains(103) && Get<int>(tracked[103], "Total") == 1, "Simultaneous deliveries receive independent budgets");
        var captured = Get<List<HoverboardRaider>>(tracked[103],"Boards")[0];
        captured.Board.GetComponent<Rigidbody>().isKinematic = true;
        captured.Crew[0].GetComponent<ThiefHealth>().ApplyDamageServer(1000,Vector3.forward,0,player);
        yield return Wait(.2f);
        yield return MountPlayer(captured.Board,player);
        var capturedOccupants = Get<List<NetworkObject>>(tracked[103],"Occupants").ToArray();
        var occupants = Get<List<NetworkObject>>(runtime, "Occupants").ToArray();
        spawner.RemoveDeliveryEnemiesServer(102);
        Check(!tracked.Contains(102) && tracked.Contains(103) && occupants.All(o => o == null || !o.IsSpawned),
            "Delivery cleanup removes its board and all survivors without touching another delivery");
        spawner.RemoveDeliveryEnemiesServer(103);
        Check(!tracked.Contains(103) && captured.IsSpawned && captured.Board.Driver == player.NetworkObject &&
            capturedOccupants.All(o => o == null || !o.IsSpawned), "Delivery cleanup preserves the captured vehicle and its player while removing former crew");
        player.GetComponent<PlayerHoverboardInteractor>().ReleaseServer(true);
        yield return Wait(.2f);
        Check(captured.IsSpawned && captured.AllowsPlayerDriving, "Captured vehicle also survives delivery cleanup when subsequently parked");
        Call(spawner, "ClearRaidersServer"); Check(tracked.Count == 0 && !captured.IsSpawned,
            "Region cleanup removes captured vehicles retained after their delivery ended");
        host.ServerManager.Despawn(couch); Object.Destroy(root);
    }
}
