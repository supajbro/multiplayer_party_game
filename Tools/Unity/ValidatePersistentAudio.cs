using System;
using System.Collections;
using System.IO;
using CouchGuys.Feedback;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Run only in the isolated project created by Tools/stage_persistent_audio.cjs.
[InitializeOnLoad]
public static class ValidatePersistentAudio
{
    private const string Pending = "PersistentAudioValidation.Pending";
    private const string Round = "PersistentAudioValidation.Round";
    private static IEnumerator s_checks;
    private static int s_frame = -1;

    static ValidatePersistentAudio()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        if (!Application.dataPath.Replace('\\', '/').EndsWith("/PersistentAudioValidation/Assets"))
            throw new InvalidOperationException("Use the isolated persistent audio validation project.");

        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/results.txt", "Persistent audio lifecycle validation\n");
        foreach (string name in new[] { "DirectLaunch", "NextScene" })
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, "Assets/" + name + ".unity");
        }
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/DirectLaunch.unity", true),
            new EditorBuildSettingsScene("Assets/NextScene.unity", true)
        };
        EditorSceneManager.OpenScene("Assets/DirectLaunch.unity");
        SessionState.SetBool(Pending, true);
        SessionState.SetInt(Round, 0);
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.None;
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Pending, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            s_frame = -1;
            s_checks = CheckLifecycle();
        }
        if (state != PlayModeStateChange.EnteredEditMode) return;
        if (SessionState.GetInt(Round, 0) == 1)
        {
            EditorSettings.enterPlayModeOptions =
                EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            EditorApplication.EnterPlaymode();
        }
        else
        {
            SessionState.SetBool(Pending, false);
            Debug.Log("PASS persistent audio validation in both reload modes.");
            EditorApplication.Exit(0);
        }
    }

    private static void Tick()
    {
        if (s_checks == null || !EditorApplication.isPlaying || Time.frameCount == s_frame) return;
        s_frame = Time.frameCount;
        try
        {
            if (s_checks.MoveNext()) return;
            s_checks = null;
            SessionState.SetInt(Round, SessionState.GetInt(Round, 0) + 1);
            EditorApplication.ExitPlaymode();
        }
        catch (Exception exception)
        {
            s_checks = null;
            File.AppendAllText("Logs/results.txt", "FAIL " + exception + "\n");
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static IEnumerator CheckLifecycle()
    {
        yield return null;
        var instance = Object.FindFirstObjectByType<PersistentAudioListener>();
        Check(instance != null && CountListeners() == 1, "Direct launch bootstraps exactly one listener");
        var listener = instance.GetComponent<AudioListener>();
        Check(listener != null && listener.enabled, "Saved prefab listener reference is valid and active");

        var ownerA = new GameObject("Local player A");
        var cameraA = new GameObject("Camera A");
        cameraA.transform.SetPositionAndRotation(new Vector3(10, 3, 4), Quaternion.Euler(12, 50, 0));
        PersistentAudioListener.Claim(ownerA, cameraA.transform);
        CheckPose(instance.transform, cameraA.transform, "Claim immediately follows the local camera");
        cameraA.transform.position += Vector3.right * 7;
        cameraA.transform.rotation = Quaternion.Euler(20, 85, 0);
        yield return null;
        yield return null;
        CheckPose(instance.transform, cameraA.transform, "LateUpdate tracks camera movement and rotation");

        var ownerB = new GameObject("Replacement local player");
        var cameraB = new GameObject("Camera B");
        cameraB.transform.position = new Vector3(50, 8, 9);
        PersistentAudioListener.Claim(ownerB, cameraB.transform);
        PersistentAudioListener.Release(ownerA);
        Object.Destroy(ownerA);
        yield return null;
        yield return null;
        CheckPose(instance.transform, cameraB.transform, "Stale player release/destruction preserves the replacement claim");

        PersistentAudioListener.Release(ownerB);
        Check(instance.transform.position == Vector3.zero && listener.enabled,
            "Release returns to idle without disabling the listener");
        PersistentAudioListener.Claim(ownerB, cameraB.transform);
        Object.Destroy(cameraB);
        yield return null;
        yield return null;
        Check(instance.transform.position == Vector3.zero, "Destroyed camera safely returns to idle");
        PersistentAudioListener.Claim(ownerB, cameraA.transform);
        Object.Destroy(ownerB);
        yield return null;
        yield return null;
        Check(instance.transform.position == Vector3.zero, "Destroyed owner safely returns to idle");

        var prefab = Resources.Load<PersistentAudioConfiguration>("PersistentAudio").ListenerPrefab;
        Object.Instantiate(prefab);
        Check(CountListeners() == 1, "Duplicate prefab disables its listener immediately");
        yield return null;
        yield return null;
        Check(Object.FindObjectsByType<PersistentAudioListener>(FindObjectsSortMode.None).Length == 1,
            "Duplicate prefab is removed");

        var operation = SceneManager.LoadSceneAsync("NextScene", LoadSceneMode.Single);
        while (!operation.isDone) yield return null;
        yield return null;
        Check(instance != null && listener.enabled && CountListeners() == 1,
            "Listener survives a single scene replacement with no player");
        Check(instance.gameObject.scene.name == "DontDestroyOnLoad", "Listener stays independent of player and scene lifetimes");
    }

    private static int CountListeners()
    {
        int count = 0;
        foreach (var listener in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if (listener.isActiveAndEnabled) count++;
        return count;
    }

    private static void CheckPose(Transform actual, Transform expected, string message) =>
        Check(Vector3.Distance(actual.position, expected.position) < .001f &&
            Quaternion.Angle(actual.rotation, expected.rotation) < .01f, message);

    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
        string result = "PASS round " + SessionState.GetInt(Round, 0) + ": " + message;
        File.AppendAllText("Logs/results.txt", result + "\n");
        Debug.Log(result);
    }
}
