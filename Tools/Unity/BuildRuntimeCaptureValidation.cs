using System;
using System.IO;
using CouchGuys.Networking;
using FishNet.Object;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildRuntimeCaptureValidation
{
    public static void Run()
    {
        string stageRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string expected = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "CouchGuysAITeammatesDebugValidation"));
        if (!string.Equals(stageRoot, expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This fixture builder may only run in its isolated temporary validation project.");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        // Keep this release probe small: use the production recorder/menu scripts and copied
        // serialized settings, with a minimal saved FishNet host/player fixture. No source assets
        // are overwritten. Unreferenced gameplay Resources are moved only inside this test stage.
        string resources = "Assets/_Project/Resources", unused = "Assets/ValidationUnusedResources";
        if (!AssetDatabase.IsValidFolder(unused))
        {
            string error = AssetDatabase.MoveAsset(resources, unused); if (!string.IsNullOrEmpty(error)) throw new Exception(error);
            AssetDatabase.CreateFolder("Assets/_Project", "Resources");
            foreach (string name in new[] { "PersistentAudio.asset" })
            { error = AssetDatabase.MoveAsset(unused + "/" + name, resources + "/" + name); if (!string.IsNullOrEmpty(error)) throw new Exception(error); }
        }
        else
        {
            // The staging helper can repopulate Resources between runs. Exclude those new
            // copies too; deletion is confined to this explicitly guarded throwaway project.
            foreach (string entry in Directory.GetFileSystemEntries(resources))
            {
                string path = entry.Replace('\\', '/');
                if (path.EndsWith(".meta") || Path.GetFileName(path) == "PersistentAudio.asset") continue;
                string target = unused + "/" + Path.GetFileName(path);
                if (File.Exists(target) || Directory.Exists(target)) AssetDatabase.DeleteAsset(target);
                string error = AssetDatabase.MoveAsset(path, target); if (!string.IsNullOrEmpty(error)) throw new Exception(error);
            }
        }
        foreach (string folder in Directory.GetDirectories("Assets", "Resources", SearchOption.AllDirectories))
        {
            string path = folder.Replace('\\', '/');
            if (path == resources) continue;
            string error = AssetDatabase.MoveAsset(path, path + "-ValidationExcluded");
            if (!string.IsNullOrEmpty(error)) throw new Exception(error);
        }
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs/Validation")) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Validation");
        var player = new GameObject("Saved recording validation player", typeof(NetworkObject), typeof(NetworkPlayerOwnership), typeof(PlayerDebugMenu), typeof(RuntimeVideoRecorder), typeof(GamePerformanceRecorder));
        EditorUtility.CopySerialized(source.GetComponent<RuntimeVideoRecorder>(), player.GetComponent<RuntimeVideoRecorder>());
        EditorUtility.CopySerialized(source.GetComponent<GamePerformanceRecorder>(), player.GetComponent<GamePerformanceRecorder>());
        var camera = new GameObject("Player camera", typeof(Camera)); camera.transform.SetParent(player.transform);
        var savedPlayer = PrefabUtility.SaveAsPrefabAsset(player, "Assets/_Project/Prefabs/Validation/RuntimeValidationPlayer.prefab"); UnityEngine.Object.DestroyImmediate(player);
        var registry = ScriptableObject.CreateInstance<SinglePrefabObjects>(); registry.AddObject(savedPlayer.GetComponent<NetworkObject>(), true);
        AssetDatabase.CreateAsset(registry, "Assets/RuntimeValidationPrefabs.asset");
        var bootstrap = new GameObject("Saved recording validation host", typeof(NetworkManager), typeof(Tugboat), typeof(TransportManager));
        bootstrap.GetComponent<NetworkManager>().SpawnablePrefabs = registry;
        bootstrap.GetComponent<TransportManager>().Transport = bootstrap.GetComponent<Tugboat>();
        var savedBootstrap = PrefabUtility.SaveAsPrefabAsset(bootstrap, "Assets/_Project/Prefabs/Validation/RuntimeValidationBootstrap.prefab"); UnityEngine.Object.DestroyImmediate(bootstrap);
        var validation = new GameObject("Automated runtime capture probe").AddComponent<RuntimeCaptureValidation>();
        validation.bootstrapPrefab = savedBootstrap;
        validation.playerPrefab = savedPlayer.GetComponent<NetworkObject>();
        EditorSceneManager.SaveScene(scene, "Assets/RuntimeRecordingValidation.unity");
        PlayerSettings.runInBackground = true;
        PlayerSettings.companyName = "CouchGuysValidation";
        PlayerSettings.productName = "CouchGuysCaptureValidation";
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        Directory.CreateDirectory("Build/RuntimeCapture");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/RuntimeRecordingValidation.unity" },
            locationPathName = "Build/RuntimeCapture/RuntimeCaptureValidation.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        File.WriteAllText("Logs/runtime-capture-build.txt", report.summary.result + "; errors=" + report.summary.totalErrors);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
