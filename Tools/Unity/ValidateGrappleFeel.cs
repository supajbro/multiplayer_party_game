// Explicit isolated batch probe. Never saves or rebuilds project assets.
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Player;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateGrappleFeel
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const string Pending = "GrappleFeel.Pending", Finished = "GrappleFeel.Finished";
    static IEnumerator routine;
    sealed class Pause { public readonly float Seconds; public Pause(float seconds) { Seconds = seconds; } }
    static float resumeAt, fixedTime;
    static bool waitForPhysics;
    static NetworkManager manager;
    static readonly string Report = Path.GetFullPath("../../Artifacts/GrappleFeel");
    static readonly List<string> lines = new List<string>();
    static int failures;
    static void Verify(bool ok, string message) { if (!ok) { failures++; lines.Add("FAIL: " + message); } }
    static ValidateGrappleFeel() { EditorApplication.playModeStateChanged += State; }
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Log(string message) { lines.Add("PASS: " + message); Debug.Log(message); }
    static object Call(object o, string method, params object[] args) => o.GetType().GetMethod(method, Private).Invoke(o, args);
    static void Set(object o, string name, object value) => o.GetType().GetField(name, Private).SetValue(o, value);
    static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Private).GetValue(o);
    static void Sync<T>(object o, string name, T value) => Get<SyncVar<T>>(o, name).Value = value;
    static GameObject Prefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
    public static void Run()
    {
        Directory.CreateDirectory(Report);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
        {
            SessionState.SetBool(Pending, false); routine = Probe(); EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Finished, false))
        {
            SessionState.SetBool(Finished, false);
            int code = SessionState.GetInt("GrappleFeel.Code", 1);
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }
    }
    static void Tick()
    {
        try
        {
            if (Time.realtimeSinceStartup < resumeAt || (waitForPhysics && Time.fixedTime == fixedTime)) return;
            waitForPhysics = false;
            if (routine != null && !routine.MoveNext()) { Finish(0); return; }
            if (routine?.Current is Pause pause) resumeAt = Time.realtimeSinceStartup + pause.Seconds;
            if (routine?.Current is WaitForFixedUpdate) { waitForPhysics = true; fixedTime = Time.fixedTime; }
        }
        catch (Exception e) { lines.Add("FAIL: " + e); Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code)
    {
        EditorApplication.update -= Tick; routine = null;
        File.WriteAllLines(Path.Combine(Report, "Validation.txt"), lines);
        if (manager != null) { manager.ClientManager.StopConnection(); manager.ServerManager.StopConnection(true); }
        SessionState.SetInt("GrappleFeel.Code", code); SessionState.SetBool(Finished, true); EditorApplication.ExitPlaymode();
    }
    static readonly string[] Paths = {
        "Assets/_Project/Prefabs/Players/Player.prefab", "Assets/_Project/Prefabs/Couch.prefab",
        "Assets/_Project/Prefabs/Enemies/Thief.prefab", "Assets/_Project/Prefabs/Vehicles/Truck.prefab",
        "Assets/_Project/Resources/Pedestrians/Pedestrian_01.prefab" };
    static NetworkObject Spawn(int index, Vector3 point, FishNet.Connection.NetworkConnection owner = null)
    {
        var go = Object.Instantiate(Prefab(Paths[index]), point, Quaternion.identity);
        foreach (var agent in go.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>()) agent.enabled = false;
        if (go.TryGetComponent(out ThiefNavigator nav)) nav.enabled = false;
        var net = go.GetComponent<NetworkObject>(); manager.ServerManager.Spawn(net, owner);
        if (go.TryGetComponent(out PedestrianController pedestrian))
        {
            Call(pedestrian, "InitialiseRecipientServer", null, ScriptableObject.CreateInstance<PedestrianSettings>());
            pedestrian.enabled = false;
        }
        return net;
    }
    static uint Attach(PlayerWeaponController gun, NetworkObject target)
    {
        if (target.TryGetComponent(out ThiefHealth thief)) Call(thief, "SetGrappledServer", true);
        if (target.TryGetComponent(out PedestrianController pedestrian)) Call(pedestrian, "SetGrappledServer", true);
        uint shot = Get<SyncVar<uint>>(gun, "m_grappleShotId").Value + 1;
        Sync(gun, "m_grappleTarget", target); Sync(gun, "m_grappleAttached", true); Sync(gun, "m_grappleWorld", false);
        Sync(gun, "m_grappleBodyIndex", -1); Sync(gun, "m_grappleLocalPoint", Vector3.up);
        Sync(gun, "m_grappleShotId", shot); Set(gun, "m_grappleEndsAt", Time.unscaledTime + 8f);
        Set(gun, "m_claimedGrappleTarget", target);
        var claims = (IDictionary)typeof(PlayerWeaponController).GetField("GrappleClaims", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        claims[target] = gun;
        return shot;
    }
    static IEnumerator Probe()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GrappleGunSettings>("Assets/_Project/Settings/Weapons/GrappleGun.asset");
        Check(settings != null && settings.TrajectoryCorrection == 1.5f, "Saved wider-arc tuning missing");
        var calculate = typeof(ThirdPersonPlayerController).GetMethod("CalculateWorldGrappleVelocity", BindingFlags.Static | BindingFlags.NonPublic);
        Vector3 velocity = Vector3.forward * 20;
        for (int i = 0; i < 25; i++) velocity = (Vector3)calculate.Invoke(null, new object[] { velocity, Vector3.right, Vector3.zero, true, settings, .02f });
        Check(velocity.z > 9 && velocity.magnitude <= settings.PlayerMaximumSpeed + .01f, "Wider arcs lost tangential momentum or exceeded speed cap");
        Check(settings.CalculateThrowImpulse(Vector3.forward, false).y > 0 && settings.CalculateThrowImpulse(Vector3.forward, true).magnitude < settings.CalculateThrowImpulse(Vector3.forward, false).magnitude, "Throw lift or vehicle scaling missing");
        Check(settings.CalculateThrowImpulse(new Vector3(float.NaN, 0, 1), false) == Vector3.zero, "Nonfinite throw accepted");
        var input = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/_Project/Input/PlayerControls.inputactions");
        Check(input.FindAction("Reload").bindings.Any(b => b.path == "<Gamepad>/buttonWest"), "Controller throw binding missing");
        foreach (string path in new[] { Paths[0], "Assets/_Project/Prefabs/Player.prefab" })
        {
            var so = new SerializedObject(Prefab(path).GetComponent<PlayerWeaponController>());
            Check(so.FindProperty("m_grappleSettings").objectReferenceValue == settings, "Player lacks serialized grapple settings: " + path);
        }
        var savedRope = Prefab("Assets/_Project/Prefabs/Weapons/GrappleGun.prefab").GetComponentInChildren<LineRenderer>(true);
        Check(savedRope.positionCount == 16 && !savedRope.enabled, "Saved rope is not authored for animation");
        Log("Saved settings/references, 16-point rope, controller binding, wider arcs, speed cap, throw lift, vehicle scaling and invalid aim checks.");
        var collection = ScriptableObject.CreateInstance<DefaultPrefabObjects>();
        foreach (string path in Paths) collection.AddObject(Prefab(path).GetComponent<NetworkObject>());
        var root = new GameObject("Grapple feel host"); root.SetActive(false);
        manager = root.AddComponent<NetworkManager>(); manager.SpawnablePrefabs = collection; root.SetActive(true);
        yield return null;
        manager.TransportManager.Transport.SetPort(48979); manager.ServerManager.StartConnection(); manager.ClientManager.StartConnection();
        float deadline = Time.realtimeSinceStartup + 20;
        while (manager.ServerManager.Clients.Count == 0 && Time.realtimeSinceStartup < deadline) yield return null;
        Check(manager.ServerManager.Clients.Count > 0, "Host connection timed out");
        var owner = manager.ServerManager.Clients.Values.First();
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = new Vector3(0, -.5f, 0); floor.transform.localScale = new Vector3(100, 1, 100);
        var sun = new GameObject("Probe sun").AddComponent<Light>(); sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(45, -25, 0); sun.intensity = 1.5f;
        var player = Spawn(0, new Vector3(0, 1, 0), owner);
        var gun = player.GetComponent<PlayerWeaponController>();
        deadline = Time.realtimeSinceStartup + 10;
        while ((!gun.IsClientInitialized || !gun.IsOwner) && Time.realtimeSinceStartup < deadline) yield return null;
        Check(gun.IsClientInitialized && gun.IsOwner, "Player ownership did not initialize");
        Check(gun.AcquireWeaponServer(PlayerWeaponType.GrappleGun), "Could not acquire grapple");
        Sync(gun, "m_equippedIndex", (int)PlayerWeaponType.GrappleGun);
        gun.enabled = false; // Keep local input cancellation out of manually attached test cases.
        player.GetComponent<ThirdPersonPlayerController>().enabled = false;
        var health = player.GetComponent<PlayerHealth>();
        for (int i = 1; i < Paths.Length; i++)
        {
            var target = Spawn(i, new Vector3(0, 2, 12));
            deadline = Time.realtimeSinceStartup + 10;
            while (!target.IsClientInitialized && Time.realtimeSinceStartup < deadline) yield return null;
            Check(target.IsClientInitialized, "Target client spawn did not initialize");
            yield return new Pause(.1f);
            uint shot = Attach(gun, target);
            Check(gun.CanHandleWeaponServer, "Throw owner cannot handle weapons");
            Check((bool)Call(gun, "IsValidGrappleTarget", target), "Probe target is not grappleable: " + Paths[i]);
            Check(gun.EquippedWeapon == PlayerWeaponType.GrappleGun, "Probe grapple is not equipped");
            // Exercise the real server RPC guard and impulse dispatch on the local host.
            Call(gun, "ThrowGrappleServerRpc", shot - 1, Vector3.forward);
            Check(Get<SyncVar<bool>>(gun, "m_grappleAttached").Value, "Stale request detached current target");
            Call(gun, "ThrowGrappleServerRpc", shot, new Vector3(float.NaN, 0, 1));
            Check(Get<SyncVar<bool>>(gun, "m_grappleAttached").Value, "Invalid aim detached target");
            Call(gun, "ThrowGrappleServerRpc", shot, Vector3.forward);
            yield return new Pause(.2f);
            Check(!Get<SyncVar<bool>>(gun, "m_grappleAttached").Value, "Throw did not detach " + Paths[i] +
                " canHandle=" + gun.CanHandleWeaponServer + " shot=" + Get<SyncVar<uint>>(gun, "m_grappleShotId").Value +
                " world=" + Get<SyncVar<bool>>(gun, "m_grappleWorld").Value + " valid=" + Call(gun, "IsValidGrappleTarget", target) +
                " settings=" + (Get<GrappleGunSettings>(gun, "m_grappleSettings") != null) +
                " remaining=" + (Get<float>(gun, "m_grappleEndsAt") - Time.unscaledTime) +
                " distance=" + Vector3.Distance(gun.transform.position, (Vector3)Call(gun, "GrappleAttachmentPoint")) +
                " claim=" + ((IDictionary)typeof(PlayerWeaponController).GetField("GrappleClaims", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null))[target]);
            Rigidbody body = target.TryGetComponent(out CouchCarryController couch) ? couch.CouchRigidbody :
                target.GetComponentInChildren<PedestrianRagdoll>()?.Body ?? target.GetComponent<Rigidbody>();
            yield return new WaitForFixedUpdate();
            Verify(body != null && body.linearVelocity.z > 3f && body.linearVelocity.magnitude <= settings.ThrowMaximumSpeed + 1f,
                "Throw impulse missing/cap failed " + Paths[i] + " velocity=" + (body != null ? body.linearVelocity.ToString() : "no body"));
            Vector3 before = body.linearVelocity;
            Call(gun, "ThrowGrappleServerRpc", shot, Vector3.forward);
            Check((body.linearVelocity - before).sqrMagnitude < .001f, "Duplicate throw applied twice");
            if (couch != null)
            {
                Verify(Get<float>(couch, "m_grappleFlickSpeedLimitUntil") > Time.time, "Couch throw method was never applied");
                Verify(body.linearVelocity.z > 12, "Couch normal speed limit erased throw");
            }
            Log("Host throws and releases " + Path.GetFileName(Paths[i]) + "; stale, invalid and repeated requests rejected.");
            manager.ServerManager.Despawn(target);
        }
        var teammate = Spawn(0, new Vector3(3, 2, 12), owner);
        yield return new Pause(.1f);
        var teammateMotor = teammate.GetComponent<ThirdPersonPlayerController>(); teammateMotor.enabled = false;
        uint playerShot = Attach(gun, teammate);
        Call(gun, "ThrowGrappleServerRpc", playerShot, Vector3.forward);
        yield return new Pause(.1f);
        Check(Get<Vector3>(teammateMotor, "m_externalVelocity").z > 10f, "Owner motor did not receive player throw");
        Check(!Get<SyncVar<bool>>(gun, "m_grappleAttached").Value, "Player throw did not detach");
        Log("Player target receives server-authorized throw on owning movement motor.");
        manager.ServerManager.Despawn(teammate);
        gun.enabled = false; // Capture presentation without normal fixed/input updates.
        // World anchors must never turn Reload into a player-launch action.
        Sync(gun, "m_grappleAttached", true); Sync(gun, "m_grappleWorld", true);
        Call(gun, "ThrowGrappleServerRpc", Get<SyncVar<uint>>(gun, "m_grappleShotId").Value, Vector3.forward);
        Check(Get<SyncVar<bool>>(gun, "m_grappleAttached").Value, "World grapple accepted a target throw");
        Log("World grapples reject target throws.");
        // Render the actual saved rope and production presentation code at three phases.
        Sync(gun, "m_grappleWorldPoint", new Vector3(8, 3, 7));
        Set(gun, "m_worldGrappleLocallyEnded", false);
        // Leave normal input/fixed simulation disabled while sampling presentation.
        Call(gun, "UpdateGrappleVisual");
        var line = Get<LineRenderer>(gun, "m_grappleLine");
        Check(line != null, "Player did not resolve its saved rope renderer");
        var cameraRoot = new GameObject("Rope capture"); var camera = cameraRoot.AddComponent<Camera>();
        camera.transform.position = new Vector3(13, 8, -12); camera.transform.LookAt(new Vector3(4, 2, 4));
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.025f, .045f, .075f);
        camera.fieldOfView = 40;
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != camera) c.enabled = false;
        for (int phase = 0; phase < 3; phase++)
        {
            Set(gun, "m_ropeStartedAt", Time.time - (phase == 0 ? .04f : phase == 1 ? .14f : 1f));
            Call(gun, "UpdateGrappleVisual");
            Check(line.enabled && line.positionCount == 16, "Rope hidden or not segmented");
            for (int p = 0; p < line.positionCount; p++) Check(float.IsFinite(line.GetPosition(p).x), "Rope produced invalid coordinates");
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 }; camera.targetTexture = rt; camera.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(Report, "Rope-" + phase + ".png"), tex.EncodeToPNG());
            camera.targetTexture = null; RenderTexture.active = null; Object.Destroy(rt); Object.Destroy(tex);
        }
        var presenter = player.GetComponent<CouchGuys.Feedback.InteractionAudioPresenter>();
        Check(presenter != null, "Player lacks interaction audio presenter");
        Set(gun, "m_grappleEffort", 0f); Call(presenter, "UpdatePlayer", false);
        var pullVoice = Get<CouchGuys.Feedback.InteractionAudioVoice>(presenter, "m_pull");
        Check(pullVoice != null, "Attached grapple did not create its saved pull audio voice");
        float quietGain = Get<float>(pullVoice, "m_target");
        float quietPitch = Get<AudioSource>(pullVoice, "m_source").pitch;
        Set(gun, "m_grappleEffort", 1f); Call(presenter, "UpdatePlayer", false);
        Check(Get<float>(pullVoice, "m_target") > quietGain && Get<AudioSource>(pullVoice, "m_source").pitch > quietPitch,
            "Actual pull voice did not respond to effort");
        Log("Actual saved pull AudioSource pitch and target volume increase with effort.");
        Sync(gun, "m_grappleAttached", false); Call(gun, "UpdateGrappleVisual");
        Check(line.enabled, "Rope did not begin cosmetic retraction");
        Set(gun, "m_ropeReleasedAt", Time.time - 1); Call(gun, "UpdateGrappleVisual");
        Check(!line.enabled, "Rope remained after retraction");
        Log("Actual saved rope rendered at extension/snap/settled phases; retraction ends cleanly.");
        Check(settings.PullPitch(1) > settings.PullPitch(0) && settings.PullVolume(1) > settings.PullVolume(0), "Audio effort does not affect pitch/volume");
        var audio = Resources.Load<CouchGuys.Feedback.InteractionAudioSettings>("Audio/InteractionAudioSettings");
        foreach (var cue in new[] { CouchGuys.Feedback.InteractionCue.GrappleAttach, CouchGuys.Feedback.InteractionCue.GrapplePull,
            CouchGuys.Feedback.InteractionCue.GrappleRelease, CouchGuys.Feedback.InteractionCue.ReloadComplete,
            CouchGuys.Feedback.InteractionCue.Drop, CouchGuys.Feedback.InteractionCue.Throw })
            Check(audio != null && audio.Find(cue)?.Clip != null, "Missing audio clip for " + cue);
        Log("Pull audio pitch and volume rise with effort; completion/cancel/break/throw use distinct existing cues.");
        Check(failures == 0, failures + " physics checks failed; see preceding results.");
    }
}
