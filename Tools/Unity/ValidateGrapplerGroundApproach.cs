// Explicit batch-only runtime regression, copied into the isolated validation project.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Player;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateGrapplerGroundApproach
{
    const string Pending = "GroundApproach.Pending", Finished = "GroundApproach.Finished";
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly List<string> report = new();
    static IEnumerator routine;
    static string ReportPath => Path.Combine(Application.dataPath, "../../../Artifacts/GrappleThief/GroundApproach/Runtime.txt");
    static ValidateGrapplerGroundApproach() { EditorApplication.playModeStateChanged += State; }
    public static void Run()
    {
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
            int code = SessionState.GetInt("GroundApproach.Code", 1);
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }
    }
    static void Tick()
    {
        try { if (routine != null && !routine.MoveNext()) Finish(0); }
        catch (Exception e) { report.Add("FAIL: " + e); Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        routine = null;
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)); File.WriteAllLines(ReportPath, report);
        SessionState.SetInt("GroundApproach.Code", code); SessionState.SetBool(Finished, true);
        EditorApplication.ExitPlaymode();
    }
    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Flags).SetValue(owner, value);
    static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Flags).GetValue(owner);
    static object Call(object owner, string method, params object[] args) => owner.GetType().GetMethod(method, Flags).Invoke(owner, args);
    static IEnumerator Probe()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab");
        var collection = ScriptableObject.CreateInstance<DefaultPrefabObjects>();
        collection.AddObject(prefab.GetComponent<NetworkObject>());
        var managerRoot = new GameObject("Ground grapple regression server"); managerRoot.SetActive(false);
        var manager = managerRoot.AddComponent<NetworkManager>(); manager.SpawnablePrefabs = collection; managerRoot.SetActive(true);
        yield return null;
        manager.TransportManager.Transport.SetPort(48973); manager.ServerManager.StartConnection();
        float deadline = Time.realtimeSinceStartup + 20f;
        while (!manager.ServerManager.Started && Time.realtimeSinceStartup < deadline) yield return null;
        Require(manager.ServerManager.Started, "Headless server did not start");

        Vector3 origin = new Vector3(1000, 0, 1000);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Ground";
        floor.transform.position = origin + Vector3.down * .5f; floor.transform.localScale = new Vector3(180, 1, 180);
        var sources = new List<NavMeshBuildSource> { new NavMeshBuildSource {
            shape = NavMeshBuildSourceShape.Box, size = floor.transform.localScale,
            transform = Matrix4x4.TRS(floor.transform.position, Quaternion.identity, Vector3.one) } };
        var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
            new Bounds(origin, new Vector3(180, 10, 180)), Vector3.zero, Quaternion.identity);
        Require(data != null, "Could not bake test navigation"); var navInstance = NavMesh.AddNavMeshData(data);
        Physics.SyncTransforms();
        var enemy = Object.Instantiate(prefab, origin, Quaternion.identity);
        var agent = enemy.GetComponent<NavMeshAgent>(); var grapple = enemy.GetComponent<GrapplerThief>();
        enemy.GetComponent<ThiefNavigator>().enabled = false; grapple.enabled = false;
        manager.ServerManager.Spawn(enemy.GetComponent<NetworkObject>());
        var settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GrapplerThiefSettings>(
            "Assets/_Project/Settings/Thieves/GrapplerThiefSettings.asset")); Set(grapple, "m_settings", settings);
        var targetRoot = new GameObject("Stationary target"); targetRoot.transform.position = origin + Vector3.forward * 60f;
        var network = targetRoot.AddComponent<NetworkObject>(); var target = targetRoot.AddComponent<PlayerHealth>();
        network.SetIsNetworked(false); // Keep the fixture active without spawning a player/controller.
        typeof(NetworkBehaviour).GetMethod("SerializeComponents", Flags).Invoke(target, new object[] { network, (byte)0 });
        // A targetable AI identity without a player controller moving the fixture.
        typeof(NetworkObject).GetProperty("ObjectId").SetValue(network, 30001);
        typeof(NetworkObject).GetProperty("IsDeinitializing", Flags).SetValue(network, false);
        typeof(NetworkObject).GetProperty("Owner").SetValue(network, new NetworkConnection());
        Get<SyncVar<float>>(target, "m_currentHealth").Value = 100f;
        Get<SyncVar<int>>(target, "m_aiTeammateIndex").Value = 0;
        Require(GrapplerThief.IsTargetable(target), "Fixture target is unavailable");
        yield return null;
        float normalSpeed = agent.speed, normalAcceleration = agent.acceleration, normalStop = agent.stoppingDistance;
        bool Step() => (bool)Call(grapple, "UpdateGroundApproachServer", agent, target);
        void Reset()
        {
            Call(grapple, "StopGroundApproachServer"); agent.Warp(origin); agent.ResetPath();
            Set(grapple, "m_nextGroundApproach", 0f); targetRoot.SetActive(true);
            targetRoot.transform.position = origin + Vector3.forward * 60f; Physics.SyncTransforms();
        }
        void Restored()
        {
            Require(!grapple.IsGroundApproaching, "Travel did not stop");
            Require(Mathf.Abs(agent.speed - normalSpeed) < .001f && Mathf.Abs(agent.acceleration - normalAcceleration) < .001f &&
                Mathf.Abs(agent.stoppingDistance - normalStop) < .001f, "Navigation settings were not restored");
        }

        bool began = Step();
        if (!began)
        {
            report.Add($"DIAG: agent={agent.enabled}/{agent.isOnNavMesh}, position={enemy.transform.position}, alive={enemy.GetComponent<ThiefHealth>().IsAlive}, knocked={enemy.GetComponent<ThiefHealth>().IsBeingKnockedBack}, phase={enemy.GetComponent<ThreatTelegraph>().Phase}, target={GrapplerThief.IsTargetable(target)}, muzzle={Get<Transform>(grapple, "m_muzzle").position}");
            for (int i = 0; i < 3; i++)
            {
                Vector3 candidate = origin + Vector3.forward * (18f * (1f - i * .25f));
                bool sampled = NavMesh.SamplePosition(candidate, out NavMeshHit nav, 1f, agent.areaMask);
                bool groundHit = Physics.Raycast(nav.position + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground, 3f);
                bool clear = (bool)Call(grapple, "GroundRouteClear", agent, nav.position);
                Vector3 muzzle = Get<Transform>(grapple, "m_muzzle").position;
                object[] trace = { muzzle, (ground.point - muzzle).normalized, Vector3.Distance(ground.point, muzzle) + .15f, default(RaycastHit) };
                bool hit = (bool)grapple.GetType().GetMethod("Trace", Flags).Invoke(grapple, trace);
                report.Add($"DIAG: sample={sampled}/{nav.position}, ground={groundHit}/{ground.point}/{ground.collider}, normal={ground.normal}, clear={clear}, trace={hit}/{((RaycastHit)trace[3]).collider}");
            }
        }
        Require(began && grapple.IsGroundApproaching, "Valid distant target did not start travel");
        Require(agent.speed >= 18f, "Travel speed was not applied");
        float started = Time.time, maxSpeed = 0f;
        Set(grapple, "m_target", target);
        while (Time.time - started < .65f)
        {
            Call(enemy.GetComponent<ThiefNavigator>(), "UpdateGrapplerObjective");
            Require(agent.stoppingDistance < .5f, "Normal combat navigation overwrote the travel stopping distance");
            maxSpeed = Mathf.Max(maxSpeed, agent.velocity.magnitude); yield return null;
        }
        Require(maxSpeed > normalSpeed * 1.5f && enemy.transform.position.z > origin.z + 5f,
            "Actual NavMesh travel did not accelerate towards the target");
        Require(Vector3.Distance(Get<SyncVar<Vector3>>(grapple, "m_groundAnchor").Value,
            Get<Vector3>(grapple, "m_groundDestination")) < .4f, "Replicated rope anchor is not on the destination ground");
        report.Add("PASS: actual server-spawned thief accelerates above walking speed towards a distant target, with a replicated fixed ground anchor.");
        while (grapple.IsGroundApproaching && Time.time - started < 3f) { Step(); yield return null; }
        Restored(); Require(!Step(), "Travel ignored its cooldown");
        report.Add("PASS: travel completes, restores navigation values, and respects cooldown.");

        Reset(); targetRoot.transform.position = origin + Vector3.forward * 14f;
        Require(!Step(), "Close targets started travel");
        Reset(); settings.GroundApproachEnabled = false; Require(!Step(), "Disabled setting ignored"); settings.GroundApproachEnabled = true;
        Reset(); floor.SetActive(false); Physics.SyncTransforms(); Require(!Step(), "Attached to missing physical ground"); floor.SetActive(true);
        Reset(); var body = floor.AddComponent<Rigidbody>(); body.isKinematic = true;
        Require(!Step(), "Attached to rigidbody ground"); Object.Destroy(body); yield return null;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.position = origin + new Vector3(0, 2, 4);
        wall.transform.localScale = new Vector3(12, 4, 1); Physics.SyncTransforms();
        Reset(); Require(!Step(), "Grappled through a physical wall"); wall.SetActive(false);
        report.Add("PASS: close targets, disabled travel, absent ground, moving/rigidbody ground, and walls fall back to normal navigation.");

        Reset(); Require(Step(), "Could not restart clear travel");
        wall.SetActive(true); Physics.SyncTransforms(); Require(!Step(), "New obstruction failed to cancel travel"); Restored(); wall.SetActive(false);
        Reset(); Require(Step(), "Could not start before invalidation"); targetRoot.SetActive(false); Require(!Step(), "Lost target failed to cancel travel"); Restored();
        Reset(); Require(Step(), "Could not start before knockback");
        var health = enemy.GetComponent<ThiefHealth>(); Set(health, "m_resumeNavigationAt", Time.time + 1f);
        Require(!Step(), "Knockback failed to cancel travel"); Restored(); Set(health, "m_resumeNavigationAt", 0f);
        Reset(); Require(Step(), "Could not start before timeout"); Set(grapple, "m_groundApproachEnds", Time.time - 1f);
        Require(!Step(), "Timeout failed to cancel travel"); Restored();
        Reset(); Require(Step(), "Could not start before departure"); Call(grapple, "StopForDepartureServer"); Restored();
        Reset(); Require(Step(), "Could not start before close approach"); targetRoot.transform.position = enemy.transform.position + Vector3.forward * 12f;
        Require(!Step(), "Did not stop at fighting distance"); Restored();
        report.Add("PASS: new obstacles, target loss, knockback, timeout, departure, and reaching fighting distance cancel travel and restore normal movement.");

        // Exercise the normal navigator hand-off, not just the travel helper.
        Reset(); targetRoot.transform.position = origin + Vector3.forward * 14f; Set(grapple, "m_target", target);
        Call(enemy.GetComponent<ThiefNavigator>(), "UpdateGrapplerObjective");
        Require(!grapple.IsGroundApproaching, "Close combat hand-off re-entered travel");
        settings.HitMask = 0; Set(grapple, "m_target", target); Call(grapple, "BeginAttackServer");
        Require(enemy.GetComponent<ThreatTelegraph>().Phase == ThreatAttackPhase.Committed,
            "Existing immediate close-range attack did not commit");
        report.Add("PASS: normal navigator resumes combat positioning and the existing immediate grapple attack still commits after travel.");
        manager.ServerManager.Despawn(enemy.GetComponent<NetworkObject>());
        manager.ServerManager.StopConnection(true); navInstance.Remove(); Object.Destroy(data);
        Object.Destroy(targetRoot); Object.Destroy(floor); Object.Destroy(wall); Object.Destroy(managerRoot); Object.Destroy(settings);
        yield return null;
    }
}
