using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using CouchGuys.Networking;
using FishNet.Managing;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit batch-only integration validation; no source prefab/scene writes.
[InitializeOnLoad]
public static class ValidatePerformanceRecording
{
    const string Key = "PerformanceRecordingValidation";
    const string Report = "Logs/performance-recording-validation.txt";
    static Stack<IEnumerator> routines;
    static NetworkManager host;
    static GamePerformanceRecorder recorder;
    static double deadline;
    static ValidatePerformanceRecording() => EditorApplication.playModeStateChanged += State;
    public static void Run()
    {
        Directory.CreateDirectory("Logs"); File.WriteAllText(Report, "Unity performance recording integration validation\n");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
        Check(prefab.GetComponent<GamePerformanceRecorder>() != null, "Recorder is saved on player prefab");
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode();
    }
    static void Check(bool passed, string message)
    {
        if (!passed) throw new Exception(message);
        File.AppendAllText(Report, "PASS: " + message + "\n");
    }
    static void State(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
        {
            SessionState.SetBool(Key, false); routines = new Stack<IEnumerator>(); routines.Push(Probe()); deadline = EditorApplication.timeSinceStartup + 90; EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key + ".Done", false))
            EditorApplication.Exit(SessionState.GetBool(Key + ".Failed", false) ? 1 : 0);
    }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Validation timed out");
            while (routines.Count > 0)
            {
                var routine = routines.Peek();
                if (!routine.MoveNext()) { routines.Pop(); continue; }
                if (routine.Current is IEnumerator nested) { routines.Push(nested); continue; }
                return;
            }
            Finish(false);
        }
        catch (Exception e) { File.AppendAllText(Report, "FAIL: " + e + "\n"); Finish(true); }
    }
    static void Finish(bool failed)
    {
        EditorApplication.update -= Tick;
        recorder?.StopRecording("Validation cleanup"); Time.timeScale = 1;
        PlayerDebugMenu.CloseActive();
        if (host != null) { host.ClientManager.StopConnection(); host.ServerManager.StopConnection(true); }
        SessionState.SetBool(Key + ".Done", true); SessionState.SetBool(Key + ".Failed", failed); EditorApplication.ExitPlaymode();
    }
    static IEnumerator Wait(double seconds)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < until) yield return null;
    }
    static IEnumerator Probe()
    {
        Application.runInBackground = true;
        // Runtime autoloaders may already have created the Steam bootstrap. This isolated probe
        // explicitly uses the saved Solo bootstrap and never connects to a live Steam session.
        foreach (var existing in Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            Object.DestroyImmediate(existing.gameObject);
        var boot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab"));
        host = boot.GetComponent<NetworkManager>();
        var spawner = boot.GetComponent<NeighbourhoodPlayerSpawner>();
        yield return null;
        host.TransportManager.Transport.SetPort(7798); host.ServerManager.StartConnection(); host.ClientManager.StartConnection();
        double until = EditorApplication.timeSinceStartup + 15;
        while ((!host.IsClientStarted || host.ServerManager.Clients.Count == 0) && EditorApplication.timeSinceStartup < until) yield return null;
        Check(host.IsClientStarted && host.ServerManager.Clients.Count > 0, "FishNet host connected");
        var connection = host.ServerManager.Clients.Values.First();
        host.SceneManager.AddConnectionToScene(connection, SceneManager.GetActiveScene());
        var player = Object.Instantiate(spawner.PlayerPrefab, new Vector3(20000, 100, 20000), Quaternion.identity);
        recorder = player.GetComponent<GamePerformanceRecorder>();
        recorder.StartRecording();
        Check(!recorder.IsRecording, "Uninitialized/non-owner player cannot record");
        host.ServerManager.Spawn(player, connection);
        var owner = player.GetComponent<NetworkPlayerOwnership>();
        until = EditorApplication.timeSinceStartup + 10;
        while ((!owner.IsOwner || !owner.IsClientInitialized) && EditorApplication.timeSinceStartup < until) yield return null;
        Check(owner.IsOwner && owner.IsClientInitialized, "Local player initialized and owned");
        Check(recorder != null && !recorder.IsRecording, "No automatic recording on spawn");
        recorder.StartRecording(); Check(recorder.IsRecording, "Local owner can start recording: " + recorder.Status);
        string directory = recorder.LastDirectory;
        recorder.StartRecording(); Check(directory == recorder.LastDirectory, "Duplicate start is harmless");
        recorder.MarkProblem("Integration annotation: café, comma, \"quote\"\nnew line");
        UnityEngine.Debug.LogWarning("Performance validation warning with stack");
        using (PerformanceWorkload.Measure(PerformanceWorkload.SystemId.TeammateAI, Time.frameCount)) { System.Threading.Thread.Sleep(2); }
        Time.timeScale = 0;
        yield return Wait(1.5);
        Check(recorder.IsRecording && recorder.ElapsedSeconds >= 1, "Recorder advances while paused");
        var menu = player.GetComponent<PlayerDebugMenu>();
        typeof(PlayerDebugMenu).GetField("m_tab", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(menu, 3);
        typeof(PlayerDebugMenu).GetField("s_openMenu", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, menu);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("Logs/Performance-Recording.png"));
        yield return Wait(.5);
        PlayerDebugMenu.CloseActive();
        Check(recorder.IsRecording, "Closing menu preserves recording");
        Time.timeScale = 1;
        yield return Wait(.5);
        recorder.StopRecording(); recorder.StopRecording();
        until = EditorApplication.timeSinceStartup + 15;
        while (recorder.IsSaving && EditorApplication.timeSinceStartup < until) yield return null;
        Check(!recorder.IsSaving && File.Exists(directory + ".zip"), "Stop exports ZIP asynchronously");
        var rows = File.ReadAllLines(Path.Combine(directory, "frames.csv"));
        Check(rows.Length > 2, "Per-frame CSV populated");
        Check(File.ReadAllText(Path.Combine(directory, "events.jsonl")).Contains("player_annotation"), "Annotation exported");
        Check(File.ReadAllText(Path.Combine(directory, "events.jsonl")).Contains("unity_warning"), "Warning exported");
        Check(File.ReadAllText(Path.Combine(directory, "summary.txt")).Contains("dropped frames: 0; dropped events: 0"), "Normal session has no dropped data");
        using (var zip = ZipFile.OpenRead(directory + ".zip")) Check(zip.GetEntry("READ_ME_FIRST.txt") != null, "Agent instructions included");
        // Repeated sessions and automatic cleanup on despawn/disable.
        recorder.StartRecording(); Check(recorder.IsRecording && directory != recorder.LastDirectory, "A fresh session can start after export");
        recorder.enabled = false;
        Check(!recorder.IsRecording, "Disable stops recording");
        until = EditorApplication.timeSinceStartup + 15;
        while (recorder.IsSaving && EditorApplication.timeSinceStartup < until) yield return null;
        File.AppendAllText(Report, "REPORT: " + directory + "\n");
        File.AppendAllText(Report, File.Exists("Logs/Performance-Recording.png") ? "CAPTURE: Logs/Performance-Recording.png\n" : "BLOCKED: graphics-enabled batch ScreenCapture produced no image. Visual passes unfinished.\n");
        File.AppendAllText(Report, "COMPLETE\n");
    }
}
