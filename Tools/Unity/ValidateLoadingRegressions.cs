using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

// Isolated headless checks: imported mesh CPU access, async navigation, and the
// production camera method extracted by stage_loading_regressions.cjs.
[InitializeOnLoad]
public static class ValidateLoadingRegressions
{
    private const string Pending = "LoadingRegressionValidation.Pending";
    private static IEnumerator s_checks;
    private static int s_frame = -1;
    private static string s_failure;

    static ValidateLoadingRegressions()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
            {
                Application.logMessageReceived += OnLog;
                s_checks = CheckLoading();
            }
        };
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        if (!Application.dataPath.Replace('\\', '/').EndsWith("/PersistentAudioValidation/Assets"))
            throw new InvalidOperationException("Run only in the staged validation project.");
        File.WriteAllText("Logs/loading-regressions.txt", "Loading regression checks\n");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void OnLog(string message, string trace, LogType type)
    {
        if (message.Contains("does not allow read access") || message.Contains("Cannot set the parent"))
            s_failure = message;
    }

    private static void Tick()
    {
        if (s_checks == null || !EditorApplication.isPlaying || Time.frameCount == s_frame) return;
        s_frame = Time.frameCount;
        try
        {
            if (s_failure != null) throw new Exception(s_failure);
            if (s_checks.MoveNext()) return;
            s_checks = null;
            SessionState.SetBool(Pending, false);
            Debug.Log("PASS loading regression checks.");
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            s_checks = null;
            SessionState.SetBool(Pending, false);
            File.AppendAllText("Logs/loading-regressions.txt", "FAIL " + exception + "\n");
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static IEnumerator CheckLoading()
    {
        var sources = new List<NavMeshBuildSource>();
        string[] models =
        {
            "Assets/depot_02.fbx",
            "Assets/_Project/Models/Environment/Tunnel/Tunnel_Bay_3m.fbx",
            "Assets/_Project/Models/Environment/Tunnel/Tunnel_Portal.fbx",
            "Assets/_Project/Models/Environment/Tunnel/Tunnel_Embankment.fbx",
            "Assets/_Project/Models/Environment/ParkFountainV2/park_fountain_v2.fbx"
        };
        int checkedMeshes = 0;
        foreach (string model in models)
        {
            Check(((ModelImporter)AssetImporter.GetAtPath(model)).isReadable, "Read/Write enabled: " + model);
            int selected = 0;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(model))
            {
                if (!(asset is Mesh mesh)) continue;
                if (model.EndsWith("depot_02.fbx") && !mesh.name.StartsWith("D02_Collider_Conveyor")) continue;
                if (model.EndsWith("park_fountain_v2.fbx") && !mesh.name.Contains("Basin")) continue;
                Check(mesh.isReadable && mesh.vertices.Length > 0 && mesh.triangles.Length > 0,
                    "Runtime CPU access: " + mesh.name);
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Mesh,
                    sourceObject = mesh,
                    transform = Matrix4x4.TRS(new Vector3(checkedMeshes * 25, 0, 0), Quaternion.identity, Vector3.one)
                });
                checkedMeshes++;
                selected++;
            }
            Check(selected > 0, "Affected collider meshes found: " + model);
        }
        var ground = new Mesh
        {
            vertices = new[] { new Vector3(-20, -.1f, -20), new Vector3(-20, -.1f, 20),
                new Vector3(250, -.1f, 20), new Vector3(250, -.1f, -20) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh,
            sourceObject = ground, transform = Matrix4x4.identity });
        var settings = NavMesh.GetSettingsByIndex(0);
        var data = new NavMeshData(settings.agentTypeID);
        var operation = NavMeshBuilder.UpdateNavMeshDataAsync(data, settings, sources,
            new Bounds(new Vector3(100, 0, 0), new Vector3(400, 100, 100)));
        while (!operation.isDone) yield return null;
        var handle = NavMesh.AddNavMeshData(data);
        Check(NavMesh.CalculateTriangulation().vertices.Length > 0,
            "Async navigation bake succeeds with all affected source models");
        handle.Remove();
        Object.Destroy(data);
        Object.Destroy(ground);

        var owner = new GameObject("Player destruction regression");
        var rig = new GameObject("CameraRig");
        rig.transform.SetParent(owner.transform, false);
        rig.transform.localPosition = new Vector3(1, 2, 3);
        var probe = owner.AddComponent<CameraRigRegressionProbe>();
        probe.SetUp(rig.transform);
        probe.Detach();
        Check(rig.transform.parent == null, "Live local player detaches its rig");
        probe.Restore();
        Check(rig.transform.parent == owner.transform && rig.transform.localPosition == new Vector3(1, 2, 3),
            "Reusable player restores its rig and saved pose");
        probe.Detach();
        probe.NetworkObject.IsDestroying = true;
        probe.Restore();
        Check(rig.transform.parent == null, "Destroying player does not reparent its detached rig");
        Object.Destroy(owner);
        yield return null;
        yield return null;
        Check(owner == null && rig == null, "Destroy-time stop callback cleans up the detached rig without parenting errors");
        Check(s_failure == null, "No mesh-readability or destruction-parenting warnings");
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
        File.AppendAllText("Logs/loading-regressions.txt", "PASS " + message + "\n");
        Debug.Log("PASS " + message);
    }
}
