using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit isolated headless test; never authors or changes source assets.
[InitializeOnLoad]
public static class ValidateHoverboardWeapon
{
    const string Pending = "HoverboardWeapon.Pending";
    const string Result = "Logs/hoverboard-weapon-validation.txt";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static IEnumerator routine;
    static NetworkManager host;
    static double deadline;
    static bool failed;
    static ValidateHoverboardWeapon() { EditorApplication.playModeStateChanged += State; }
    static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); File.AppendAllText(Result, "PASS: " + message + "\n"); }
    static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    public static void Run()
    {
        Directory.CreateDirectory("Logs"); File.WriteAllText(Result, "START hoverboard weapon validation\n");
        var prefab = AssetDatabase.LoadAssetAtPath<MagneticHoverboardController>("Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab");
        Check(prefab != null && prefab.CanShoot, "Armed prefab has enabled weapon and serialized muzzle");
        Check(prefab.WeaponAuraTarget != null && prefab.WeaponAuraTarget.IsChildOf(prefab.transform), "Armed prefab has an editable saved weapon aura anchor");
        var gun = prefab.Settings.Minigun;
        Check(gun.BulletPrefab.GetComponent<WeaponProjectileVisual>() != null &&
            gun.BulletPrefab.GetComponentInChildren<Collider>() == null, "Minigun uses a visual-only projectile");
        Check(gun.BulletPrefab.transform.Find("Blue Aura") != null && gun.MuzzleFlashPrefab != null &&
            prefab.Settings.SpinUpClip != null, "Saved aura, muzzle flash and spin-up clip are assigned");
        var old = AssetDatabase.LoadAssetAtPath<MagneticHoverboardController>("Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab");
        Check(!old.CanShoot, "Original cargo hoverboard does not acquire a weapon");
        Check(old.WeaponAuraTarget == null, "Unarmed cargo board has no weapon aura");
        SessionState.SetBool(Pending, true);
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
        { SessionState.SetBool(Pending, false); routine = Probe(); deadline = EditorApplication.timeSinceStartup + 90; EditorApplication.update += Tick; }
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Pending + ".Done", false))
            EditorApplication.Exit(SessionState.GetBool(Pending + ".Failed", false) ? 1 : 0);
    }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Timeout");
            if (routine.MoveNext()) return;
        }
        catch (Exception error) { failed = true; File.AppendAllText(Result, "FAIL: " + error + "\n"); }
        EditorApplication.update -= Tick;
        if (host != null) { host.ClientManager.StopConnection(); host.ServerManager.StopConnection(false); }
        SessionState.SetBool(Pending + ".Done", true); SessionState.SetBool(Pending + ".Failed", failed);
        EditorApplication.ExitPlaymode();
    }
    static NetworkObject Spawn(string path, Vector3 position, FishNet.Connection.NetworkConnection owner = null)
    {
        var obj = Object.Instantiate(AssetDatabase.LoadAssetAtPath<NetworkObject>(path), position, Quaternion.identity);
        host.ServerManager.Spawn(obj, owner); return obj;
    }
    static void FreezePlayer(NetworkObject obj)
    {
        obj.GetComponent<CouchGuys.Input.PlayerInputReader>().enabled = false;
        obj.GetComponent<ThirdPersonPlayerController>().enabled = false;
    }
    static IEnumerator Probe()
    {
        Application.runInBackground = true;
        Vector3 origin = new(20000, 0, 20000);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = origin + Vector3.down * .5f;
        floor.transform.localScale = new Vector3(200, 1, 200);
        var boot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab"));
        host = boot.GetComponentInChildren<NetworkManager>();
        Object.DestroyImmediate(host.GetComponent<CouchGuys.Networking.NeighbourhoodPlayerSpawner>());
        yield return null;
        host.TransportManager.Transport.SetPort(7795); host.ServerManager.StartConnection(); host.ClientManager.StartConnection();
        float until = Time.time + 20;
        while ((!host.IsClientStarted || host.ServerManager.Clients.Count == 0) && Time.time < until) yield return null;
        Check(host.IsClientStarted && host.ServerManager.Clients.Count > 0, "FishNet host connected");
        var owner = host.ServerManager.Clients.Values.First(); host.SceneManager.AddConnectionToScene(owner, SceneManager.GetActiveScene());
        var boardObj = Spawn("Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab", origin + Vector3.up * .42f);
        var board = boardObj.GetComponent<MagneticHoverboardController>();
        var settings = Object.Instantiate(board.Settings); Set(board, "m_settings", settings);
        const string Player = "Assets/_Project/Prefabs/Players/Player.prefab";
        var driver = Spawn(Player, board.MountPosition + Vector3.right, owner); FreezePlayer(driver);
        until = Time.time + .8f; while (Time.time < until) yield return null;
        Call(driver.GetComponent<PlayerHoverboardInteractor>(), "RequestInteractionServerRpc", boardObj, false);
        until = Time.time + .2f; while (Time.time < until) yield return null;
        Check(board.Driver == driver, "Driver mounts through the interaction RPC");
        board.GetComponent<Rigidbody>().isKinematic = true;
        Vector3 lookDirection = Quaternion.Euler(-12f, 70f, 0f) * Vector3.forward;
        board.SetLookInputServer(driver, 1f, lookDirection);
        Check(Vector3.Angle(board.WeaponDirection, lookDirection) < .1f,
            "Saved imported gun pivots point the barrel along mouse yaw and pitch");
        Check(Get<Vector2>(board, "m_input") == Vector2.up && Get<bool>(board, "m_lookSteering"),
            "Mouse steering input carries forward throttle without A/D steering");
        board.SetLookInputServer(driver, -1f, lookDirection);
        Check(Get<Vector2>(board, "m_input") == Vector2.down && Vector3.Angle(board.WeaponDirection, lookDirection) < .1f,
            "Reversing preserves mouse aim direction");
        board.SetLookInputServer(null, 1f, Vector3.back);
        board.SetLookInputServer(driver, 1f, new Vector3(float.NaN, 0f, 1f));
        Check(Get<Vector2>(board, "m_input") == Vector2.down && Vector3.Angle(board.WeaponDirection, lookDirection) < .1f,
            "Invalid or unauthorized look input cannot change throttle or aim");
        board.SetInputServer(driver, Vector2.zero);
        Check(Vector3.Angle(board.WeaponDirection, board.transform.forward) < .1f,
            "Legacy AI input restores the authored forward gun pose");
        var aura = driver.GetComponent<MagneticCarryAura>();
        var effect = Get<MagneticCarryEffect>(aura, "m_effect");
        Check(effect != null && Get<Transform>(aura, "m_target") == board.WeaponAuraTarget &&
            Get<bool>(effect, "m_turret"), "Replicated mounted board activates the saved two-hand blue turret aura");
        board.transform.position += Vector3.right * .3f;
        until = Time.time + .1f; while (Time.time < until) yield return null;
        var hands = Get<Transform[]>(aura, "m_hands");
        var streams = Get<LineRenderer[]>(effect, "m_streams");
        for (int i = 0; i < 2; i++)
            Check(hands[i] != null && streams[i].enabled &&
                Vector3.Distance(streams[i].GetPosition(0), hands[i].position) < .001f &&
                Vector3.Distance(streams[i].GetPosition(streams[i].positionCount - 1),
                    board.WeaponAuraTarget.TransformPoint(0, .04f, 0)) < .001f,
                "Aura stream follows hand " + i + " and the moving weapon anchor");
        Check(Get<MagneticCarryEffect>(aura, "m_effect") == effect, "Mounted aura instance persists between frames");
        var animation = driver.GetComponent<CouchGuyAnimationDriver>();
        until = Time.time + .4f;
        while (Time.time < until)
        {
            board.transform.position += board.transform.forward * .03f;
            yield return null;
        }
        Check(board.Settings.StandingDriver && animation.NormalizedMovementSpeed == 0f &&
            animation.Animator.GetFloat("Speed") == 0f && animation.Animator.GetFloat("MoveX") == 0f &&
            animation.Animator.GetFloat("MoveY") == 0f && animation.Animator.GetBool("Grounded"),
            "Standing mounted driver stays stationary in the Animator while the board moves");
        Vector3 impact = board.WeaponOrigin + board.transform.forward * 9f;
        var victim = Spawn(Player, impact + Vector3.right * 2f - Vector3.up, owner); FreezePlayer(victim);
        var thiefObj = Spawn("Assets/_Project/Prefabs/Enemies/Thief.prefab", impact + Vector3.left * 2f - Vector3.up);
        thiefObj.GetComponent<ThiefNavigator>().enabled = false;
        thiefObj.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
        var carObj = Spawn("Assets/_Project/Prefabs/Vehicles/TrafficCar.prefab", impact - Vector3.up);
        carObj.GetComponent<Rigidbody>().isKinematic = true;
        var health = victim.GetComponent<PlayerHealth>(); var thief = thiefObj.GetComponent<ThiefHealth>(); var car = carObj.GetComponent<TrafficVehicleController>();
        yield return null;
        Physics.SyncTransforms();
        Check(!board.TryShootServer(victim), "Non-driver cannot fire");
        var interactor = driver.GetComponent<PlayerHoverboardInteractor>();
        interactor.enabled = false; // Supply explicit network input instead of sampling the desktop.
        int shots = 0;
        interactor.LocalBoardShotFired += () => shots++;
        carObj.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
        carObj.transform.position = board.WeaponOrigin + Vector3.forward * 9f - Vector3.up * .9f;
        Physics.SyncTransforms();
        Vector3 aim = (carObj.GetComponent<BoxCollider>().bounds.center - board.WeaponOrigin).normalized;
        void Input(bool held) => Call(interactor, "SendInputServerRpc", 0f, aim, held);
        Call(board, "SetMinigunTriggerServer", victim, true);
        Check(!Get<bool>(board, "m_spinning") && !board.TryShootServer(driver), "Non-driver and legacy blast bypass rejected");
        float carBefore = car.CurrentHealth, playerBefore = health.CurrentHealth, thiefBefore = thief.CurrentHealth;
        until = Time.time + settings.SpinUpSeconds * .6f;
        while (Time.time < until) { Input(true); yield return null; }
        Input(false);
        until = Time.time + .3f; while (Time.time < until) yield return null;
        Check(shots == 0 && car.CurrentHealth == carBefore, "Releasing during wind-up cancels the shot");
        until = Time.time + settings.SpinUpSeconds * .7f;
        while (Time.time < until) { Input(true); yield return null; }
        Check(shots == 0, "Repress requires a fresh spin-up");
        until = Time.time + .64f;
        while (Time.time < until) { Input(true); yield return null; }
        Input(false);
        until = Time.time + .15f; while (Time.time < until) yield return null;
        Check(shots >= 3 && shots <= 9, "Sustained fire delivers server-confirmed shots: " + shots);
        Check(car.CurrentHealth < carBefore, "Direct hits damage the car");
        Check(health.CurrentHealth == playerBefore && thief.CurrentHealth == thiefBefore,
            "Nearby targets take no splash damage");
        int stopped = shots;
        until = Time.time + .3f; while (Time.time < until) yield return null;
        Check(shots == stopped, "Trigger release stops firing");
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = board.WeaponOrigin + aim * 4f;
        wall.transform.localScale = new Vector3(20, 10, .25f);
        Physics.SyncTransforms(); carBefore = car.CurrentHealth;
        until = Time.time + settings.SpinUpSeconds + .35f;
        while (Time.time < until) { Input(true); yield return null; }
        Check(shots > stopped && car.CurrentHealth == carBefore, "Cover stops rounds");
        until = Time.time + settings.InputTimeout + .2f; while (Time.time < until) yield return null;
        Check(!Get<bool>(board, "m_spinning"), "Stale input stops the gun");
        interactor.enabled = true;
        interactor.ReleaseServer(true);
        Call(board, "SetMinigunTriggerServer", driver, true);
        Check(!Get<bool>(board, "m_spinning"), "Former driver cannot fire after dismounting");
        until = Time.time + .5f; while (Time.time < until) yield return null;
        Check(Get<MagneticCarryEffect>(aura, "m_effect") == null && effect == null,
            "Dismount clears the hand link and destroys the faded aura");
        until = Time.time + .3f;
        while (Time.time < until)
        {
            driver.transform.position += Vector3.right * .02f;
            yield return null;
        }
        Check(animation.NormalizedMovementSpeed > 0f && animation.Animator.GetFloat("Speed") > 0f,
            "On-foot locomotion animation resumes after dismounting");
        File.AppendAllText(Result, "COMPLETE\n");
    }
}
