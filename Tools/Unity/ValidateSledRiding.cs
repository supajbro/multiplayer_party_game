using System;
using System.IO;
using System.Reflection;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Sled;
using CouchGuys.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Run only in an isolated headless Unity project; never edits saved assets.
public static class ValidateSledRiding
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Report = "Logs/SledRiding.txt";
    private static readonly Vector3 Origin = new(12000f, 100f, 12000f);
    private static ThirdPersonPlayerController s_player;
    private static GameObject s_sled, s_character;
    private static SledSettings s_settings;
    private static int s_passed;

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool("SledRidingValidation.Pending", true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Initialise() => EditorApplication.update += AwaitPlayMode;

    private static void AwaitPlayMode()
    {
        if (!Application.isBatchMode || !EditorApplication.isPlaying || EditorApplication.isCompiling ||
            !SessionState.GetBool("SledRidingValidation.Pending", false)) return;
        SessionState.SetBool("SledRidingValidation.Pending", false);
        RunChecks();
    }

    private static void RunChecks()
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText(Report, "Sled rider CharacterController regression checks\n");
        try
        {
            RunCase("Standing rider follows translation over repeated frames", () =>
            {
                for (int i = 0; i < 30; i++)
                {
                    s_sled.transform.position += new Vector3(.12f, 0f, .06f);
                    Step(Vector3.down * .05f);
                }
                Near(s_character.transform.position - Origin, new Vector3(3.6f, 0f, 1.8f), .06f);
            });
            RunCase("Rider follows rotation about an offset contact point", () =>
            {
                s_player.Teleport(Origin + Vector3.right * 2f + Vector3.up * .01f, Quaternion.identity);
                Step(Vector3.down * .05f);
                s_sled.transform.rotation = Quaternion.Euler(0, 90, 0);
                Step(Vector3.down * .05f);
                Near(s_character.transform.position - Origin, Vector3.back * 2f, .06f);
                Check(Mathf.Abs(Mathf.DeltaAngle(s_character.transform.eulerAngles.y, 90f)) < .01f, "Heading did not follow turn");
                Check(Vector3.Dot(s_character.transform.up, Vector3.up) > .999f, "Capsule must stay upright");
            });
            RunCase("Walking remains relative to the moving sled", () =>
            {
                s_sled.transform.position += Vector3.forward * .5f;
                Step(Vector3.right * .4f + Vector3.down * .05f);
                Near(s_character.transform.position - Origin, new Vector3(.4f, 0, .5f), .06f);
            });
            RunCase("Standing rider follows a 10 degree descent at 12 m/s", () =>
            {
                Vector3 step = Quaternion.Euler(10f, 0, 0) * Vector3.forward * .2f;
                for (int i = 0; i < 60; i++)
                {
                    s_sled.transform.position += step;
                    Step(Vector3.down * .05f);
                }
                Near(s_character.transform.position - Origin, step * 60f, .08f);
            });
            RunCase("Vertical platform movement carries the rider", () =>
            {
                for (int i = 0; i < 10; i++)
                {
                    s_sled.transform.position += Vector3.up * .03f;
                    Step(Vector3.down * .05f);
                }
                Check(Mathf.Abs(s_character.transform.position.y - Origin.y - .3f) < .06f,
                    $"Expected a .3 m climb, got {s_character.transform.position.y - Origin.y}");
            });
            RunCase("Jump detaches instead of dragging the airborne player", () =>
            {
                s_sled.transform.position += Vector3.forward;
                Set("m_verticalVelocity", 4f);
                Step(Vector3.up * .2f, false);
                Check(Mathf.Abs(s_character.transform.position.z - Origin.z) < .02f, "Jumping rider was carried");
                Check(Get("m_platform") == null, "Jump retained platform contact");
            });
            RunCase("Walking off releases the sled", () =>
            {
                Step(Vector3.right * 6f + Vector3.down * .05f);
                Check(Get("m_platform") == null, "Walk-off retained platform contact");
                float z = s_character.transform.position.z;
                s_sled.transform.position += Vector3.forward;
                Step(Vector3.down * .05f);
                Check(Mathf.Abs(s_character.transform.position.z - z) < .02f, "Walk-off rider still followed");
            });
            RunCase("Teleport clears the previous platform", () =>
            {
                s_player.Teleport(Origin + Vector3.right * 20f, Quaternion.identity);
                s_sled.transform.position += Vector3.forward;
                Step(Vector3.down * .05f);
                Check(Mathf.Abs(s_character.transform.position.z - Origin.z) < .02f, "Teleport retained platform motion");
            });
            RunCase("External vehicle control clears the platform", () =>
            {
                s_player.SetExternalControlPaused(true);
                Check(Get("m_platform") == null, "External control retained platform");
            });
            RunCase("Disabled or despawned sled releases the rider", () =>
            {
                s_sled.SetActive(false);
                s_sled.transform.position += Vector3.forward;
                Step(Vector3.down * .05f);
                Check(Mathf.Abs(s_character.transform.position.z - Origin.z) < .02f, "Inactive sled carried rider");
            });
            RunCase("Side contact does not attach a rider", () =>
            {
                s_player.Teleport(Origin + new Vector3(-4.4f, -.8f, 0), Quaternion.identity);
                Step(Vector3.right * .3f);
                Check(Get("m_platform") == null, "Side collision became platform contact");
            });
            RunCase("A child cargo surface carries the rider with the sled", () =>
            {
                var cargo = new GameObject("Mounted cargo surface");
                cargo.transform.SetParent(s_sled.transform, false);
                cargo.transform.localPosition = Vector3.up * .75f;
                cargo.AddComponent<BoxCollider>().size = new Vector3(3, 1, 3);
                s_player.Teleport(Origin + Vector3.up * 1.01f, Quaternion.identity);
                Step(Vector3.down * .05f);
                s_sled.transform.position += Vector3.forward * .5f;
                Step(Vector3.down * .05f);
                Near(s_character.transform.position - Origin, new Vector3(0, 1, .5f), .06f);
            });
            File.AppendAllText(Report, $"PASS: {s_passed} checks completed.\n");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.AppendAllText(Report, "FAIL: " + error + "\n");
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void RunCase(string name, Action test)
    {
        try
        {
            s_sled = new GameObject("Sled rider test platform");
            s_sled.transform.position = Origin - Vector3.up * .25f;
            var surface = s_sled.AddComponent<BoxCollider>();
            surface.size = new Vector3(8, .5f, 8);
            s_sled.AddComponent<SledController>();
            s_settings = ScriptableObject.CreateInstance<SledSettings>();
            typeof(CouchCarryController).GetField("m_sledSettings", Hidden).SetValue(s_sled.GetComponent<CouchCarryController>(), s_settings);
            s_sled.GetComponent<Rigidbody>().isKinematic = true;
            s_character = new GameObject("Standing player");
            s_character.transform.position = Origin + Vector3.up * .01f;
            s_player = s_character.AddComponent<ThirdPersonPlayerController>();
            var capsule = s_character.GetComponent<CharacterController>();
            capsule.height = 2f; capsule.radius = .3f; capsule.center = Vector3.up;
            capsule.skinWidth = .01f; capsule.minMoveDistance = 0f;
            Call("Awake");
            Step(Vector3.down * .05f);
            Check(Get("m_platform") != null, "Fixture did not acquire sled contact");
            test();
            File.AppendAllText(Report, "PASS: " + name + "\n");
            s_passed++;
        }
        finally
        {
            if (s_character != null) Object.DestroyImmediate(s_character);
            if (s_sled != null) Object.DestroyImmediate(s_sled);
            if (s_settings != null) Object.DestroyImmediate(s_settings);
            Physics.SyncTransforms();
        }
    }

    private static void Step(Vector3 displacement, bool falling = true)
    {
        if (falling) Set("m_verticalVelocity", -2f);
        Set("m_groundNormal", Vector3.zero);
        Physics.SyncTransforms();
        Call("MoveWithExitRestriction", displacement);
    }
    private static void Near(Vector3 actual, Vector3 expected, float tolerance) =>
        Check(Vector3.Distance(actual, expected) < tolerance, $"Expected {expected}, got {actual}");
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Get(string field) => typeof(ThirdPersonPlayerController).GetField(field, Hidden).GetValue(s_player);
    private static void Set(string field, object value) => typeof(ThirdPersonPlayerController).GetField(field, Hidden).SetValue(s_player, value);
    private static void Call(string method, params object[] args) => typeof(ThirdPersonPlayerController).GetMethod(method, Hidden).Invoke(s_player, args);
}
