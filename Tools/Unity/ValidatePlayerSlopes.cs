using System;
using System.Collections;
using System.IO;
using System.Reflection;
using CouchGuys.Input;
using CouchGuys.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// Copy into an isolated batch project's Assets/Editor folder and invoke Run.
[InitializeOnLoad]
public static class ValidatePlayerSlopes
{
    private const string Pending = "ValidatePlayerSlopes.Pending";
    private const string Report = "Logs/PlayerSlopes.txt";
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static IEnumerator s_checks;
    private static int s_frame = -1;
    static ValidatePlayerSlopes() => EditorApplication.playModeStateChanged += StateChanged;

    public static void Run()
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText(Report, "Player slope regression checks\n");
        foreach (string path in new[] {
            "Assets/_Project/Prefabs/Player.prefab",
            "Assets/_Project/Prefabs/Players/Player.prefab",
            "Assets/_Project/Prefabs/Players/WheeliePlayer.prefab",
            "Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || prefab.GetComponent<CharacterController>().slopeLimit != 90f)
                throw new Exception("Player slope limit must permit every incline: " + path);
        }
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void StateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
        SessionState.SetBool(Pending, false);
        // Package startup can request a compilation after entering Play mode.
        // Keep that reload from interrupting this short batch probe halfway through.
        EditorApplication.LockReloadAssemblies();
        Time.captureDeltaTime = 1f / 60f;
        s_checks = Checks();
        var loop = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
        for (int i = 0; i < loop.subSystemList.Length; i++)
        {
            if (loop.subSystemList[i].type != typeof(UnityEngine.PlayerLoop.Update)) continue;
            var callbacks = loop.subSystemList[i].subSystemList;
            Array.Resize(ref callbacks, callbacks.Length + 1);
            callbacks[callbacks.Length - 1] = new UnityEngine.LowLevel.PlayerLoopSystem
                { type = typeof(ValidatePlayerSlopes), updateDelegate = Tick };
            loop.subSystemList[i].subSystemList = callbacks;
        }
        UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
    }

    private static void Tick()
    {
        if (s_frame == Time.frameCount) return;
        s_frame = Time.frameCount;
        try
        {
            if (s_checks.MoveNext()) return;
            File.AppendAllText(Report, "PASS: all slope checks completed without jumping.\n");
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            File.AppendAllText(Report, "FAIL: " + e + "\n");
            Debug.LogException(e);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(1);
        }
    }

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, Flags).SetValue(target, value);

    private static IEnumerator Checks()
    {
        var pad = InputSystem.AddDevice<Gamepad>();
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
        using var action = new InputAction("SlopeWalk", InputActionType.Value, "<Gamepad>/leftStick");
        using var jump = new InputAction("SlopeJump", InputActionType.Button, "<Gamepad>/buttonSouth");
        action.Enable();
        jump.Enable();
        foreach (float angle in new[] { 0f, 18f, 24f, 35f, 50f, 65f, 80f, 85f, 89f })
        {
            var origin = new Vector3(1000f, 1000f, 1000f);
            Quaternion rotation = Quaternion.Euler(-angle, 0f, 0f);
            Vector3 normal = rotation * Vector3.up;
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "Slope " + angle;
            ramp.transform.SetPositionAndRotation(origin - normal * .5f, rotation);
            ramp.transform.localScale = new Vector3(40f, 1f, 200f);
            var root = new GameObject("Walking probe");
            root.SetActive(false);
            var capsule = root.AddComponent<CharacterController>();
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab")
                .GetComponent<CharacterController>();
            capsule.height = saved.height;
            capsule.radius = saved.radius;
            capsule.center = saved.center;
            capsule.slopeLimit = saved.slopeLimit;
            capsule.stepOffset = saved.stepOffset;
            capsule.skinWidth = saved.skinWidth;
            capsule.minMoveDistance = saved.minMoveDistance;
            var motor = root.AddComponent<ThirdPersonPlayerController>();
            motor.enabled = false;
            var reader = root.GetComponent<PlayerInputReader>();
            reader.enabled = false;
            Set(reader, "m_moveAction", action);
            Set(reader, "m_jumpAction", jump);
            var camera = new GameObject("Direction reference");
            Set(motor, "m_cameraTransform", camera.transform);
            root.transform.position = origin + Vector3.up * (capsule.radius / normal.y - capsule.radius + .2f);
            root.SetActive(true);
            Physics.SyncTransforms();
            for (int i = 0; i < 100 && !capsule.isGrounded; i++) capsule.Move(Vector3.down * .02f);
            if (!capsule.isGrounded) throw new Exception("Could not ground probe at " + angle);
            Vector3 start = root.transform.position;
            float elapsed = 0f;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (elapsed < 2f)
            {
                if (Time.realtimeSinceStartup > deadline) throw new Exception("Timed out waiting for probe input at " + angle);
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up });
                InputSystem.Update();
                // Actions resolve their initial state on the following input update.
                if (action.ReadValue<Vector2>().y < .9f) { yield return null; continue; }
                if (reader.Move.y < .9f) throw new Exception("Probe input was suppressed: action=" + action.ReadValue<Vector2>() + ", reader=" + reader.Move + ", enabled=" + action.enabled + ", controls=" + action.controls.Count + ", pad=" + pad.leftStick.ReadValue());
                typeof(ThirdPersonPlayerController).GetMethod("Update", Flags).Invoke(motor, null);
                elapsed += Time.deltaTime;
                yield return null;
            }
            Vector3 travelled = root.transform.position - start;
            float along = Vector3.Dot(travelled, rotation * Vector3.forward);
            File.AppendAllText(Report, $"{angle} degrees: travelled {along:F3}m, rise {travelled.y:F3}m, grounded {motor.IsGrounded}\n");
            if (along < .5f || (angle > 0f && travelled.y < .1f))
                throw new Exception("Walking stalled on " + angle + " degree slope");
            if (!motor.IsGrounded) throw new Exception("Lost slope support at " + angle);

            float jumpStart = root.transform.position.y;
            for (int frame = 0; frame < 10; frame++)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                InputSystem.Update();
                typeof(ThirdPersonPlayerController).GetMethod("Update", Flags).Invoke(motor, null);
                yield return null;
            }
            if (motor.IsGrounded || motor.VerticalSpeed <= 0f || root.transform.position.y < jumpStart + .2f)
                throw new Exception("Jump failed to leave the slope at " + angle);
            Object.DestroyImmediate(ramp);
            for (int frame = 0; frame < 70; frame++)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState());
                InputSystem.Update();
                typeof(ThirdPersonPlayerController).GetMethod("Update", Flags).Invoke(motor, null);
                yield return null;
            }
            if (motor.IsGrounded || root.transform.position.y >= jumpStart - .2f)
                throw new Exception("Ground support persisted in freefall at " + angle);
            File.AppendAllText(Report, $"PASS: jump and freefall at {angle} degrees.\n");
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(camera);
        }
        InputSystem.RemoveDevice(pad);
    }
}
