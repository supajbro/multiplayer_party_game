using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Networking;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Object;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit headless validation in an isolated project; does not author gameplay assets.
[InitializeOnLoad]
public static class ValidateAITeammateDebugMenu
{
    const string Key = "AITeammateDebugValidation";
    const string Report = "Logs/ai-debug-validation.txt";
    static IEnumerator routine;
    static double deadline;
    static NetworkManager host;
    static ValidateAITeammateDebugMenu() => EditorApplication.playModeStateChanged += State;
    static void Check(bool passed, string message)
    {
        if (!passed) throw new Exception(message);
        File.AppendAllText(Report, "PASS: " + message + "\n");
    }
    public static void Run()
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText(Report, "AI teammates debug menu validation\n");
        foreach (string name in new[] { "SoloNetworkBootstrap", "SteamMultiplayerBootstrap" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Resources/{name}.prefab");
            var spawner = prefab.GetComponent<NeighbourhoodPlayerSpawner>();
            foreach (AITeammateRole role in Enum.GetValues(typeof(AITeammateRole)))
            {
                var bot = spawner.GetDebugTeammatePrefab(role);
                Check(bot != null, $"{name} has saved {role} prefab");
                var registry = prefab.GetComponent<NetworkManager>().SpawnablePrefabs;
                Check(Enumerable.Range(0, registry.GetObjectCount()).Any(i => registry.GetObject(true, i) == bot),
                    $"{name}: {role} is network registered");
            }
            Check(spawner.GetDebugTeammatePrefab((AITeammateRole)999) == null, "Unknown role has no prefab");
        }
        var tabs = (string[])typeof(PlayerDebugMenu).GetField("Tabs", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        Check(tabs.Contains("AI teammates"), "AI teammates debug tab exists");
        SessionState.SetBool(Key, true);
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
        {
            SessionState.SetBool(Key, false);
            routine = Probe();
            deadline = EditorApplication.timeSinceStartup + 90;
            EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key + ".Done", false))
            EditorApplication.Exit(SessionState.GetBool(Key + ".Failed", false) ? 1 : 0);
    }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Runtime probe timed out");
            if (routine.MoveNext()) return;
            Finish(false);
        }
        catch (Exception error)
        {
            File.AppendAllText(Report, "FAIL: " + error + "\n");
            Finish(true);
        }
    }
    static void Finish(bool failed)
    {
        EditorApplication.update -= Tick;
        if (host != null) { host.ClientManager.StopConnection(); host.ServerManager.StopConnection(true); }
        SessionState.SetBool(Key + ".Done", true);
        SessionState.SetBool(Key + ".Failed", failed);
        EditorApplication.ExitPlaymode();
    }
    static int BotCount() => PlayerHealth.Instances.Count(p => p != null && p.IsSpawned && p.IsAiTeammate);
    static IEnumerator Probe()
    {
        Application.runInBackground = true;
        Vector3 origin = new(20000f, 0f, 20000f);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = origin + Vector3.down * .5f;
        floor.transform.localScale = new Vector3(60f, 1f, 60f);
        var surface = floor.AddComponent<NavMeshSurface>();
        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        var boot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab"));
        host = boot.GetComponent<NetworkManager>();
        var spawner = boot.GetComponent<NeighbourhoodPlayerSpawner>();
        yield return null;
        host.TransportManager.Transport.SetPort(7796);
        host.ServerManager.StartConnection();
        host.ClientManager.StartConnection();
        float until = Time.time + 20f;
        while ((!host.IsClientStarted || host.ServerManager.Clients.Count == 0) && Time.time < until) yield return null;
        Check(host.IsClientStarted && host.ServerManager.Clients.Count > 0, "FishNet host connected");
        var connection = host.ServerManager.Clients.Values.First();
        host.SceneManager.AddConnectionToScene(connection, SceneManager.GetActiveScene());
        var player = Object.Instantiate(spawner.PlayerPrefab, origin, Quaternion.identity);
        host.ServerManager.Spawn(player, connection);
        until = Time.time + .5f;
        while (Time.time < until) yield return null;
        player.GetComponent<ThirdPersonPlayerController>().enabled = false;
        var owner = player.GetComponent<NetworkPlayerOwnership>();
        foreach (AITeammateRole role in Enum.GetValues(typeof(AITeammateRole)))
        {
            int before = BotCount();
            owner.DebugSpawnTeammateServerRpc(role);
            owner.DebugSpawnTeammateServerRpc(role);
            until = Time.time + .15f;
            while (Time.time < until) yield return null;
            Check(BotCount() == before + 1, $"{role} button RPC spawns exactly one bot");
            var bot = PlayerHealth.Instances.Where(p => p != null && p.IsSpawned && p.IsAiTeammate)
                .OrderByDescending(p => p.AiTeammateIndex).First();
            Check(bot.GetComponent<DebugCouchBotController>().RoleSettings.Role == role && !bot.Owner.IsValid,
                $"{role} retains configured behavior and server authority");
            Check(bot.gameObject.scene == player.gameObject.scene && Vector3.Distance(bot.transform.position, origin) < 12f,
                $"{role} spawns near requester in gameplay scene");
            Check(BotCount() == before + 1, "Rapid duplicate request is throttled");
            until = Time.time + .3f;
            while (Time.time < until) yield return null;
            Check(host.ClientManager.Objects.Spawned.ContainsKey(bot.NetworkObject.ObjectId), $"{role} spawn reaches client");
        }
        int count = BotCount();
        owner.DebugSpawnTeammateServerRpc((AITeammateRole)999);
        until = Time.time + .3f;
        while (Time.time < until) yield return null;
        Check(BotCount() == count, "Unknown role cannot spawn");
        surface.RemoveData();
        owner.DebugSpawnTeammateServerRpc(AITeammateRole.Combat);
        until = Time.time + .3f;
        while (Time.time < until) yield return null;
        Check(BotCount() == count, "Missing navigation fails without spawning an unusable bot");
        File.AppendAllText(Report, "COMPLETE\n");
    }
}
