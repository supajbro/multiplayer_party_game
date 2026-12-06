using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using CouchGuys.Feedback;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using CouchGuys.CameraSystem;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class ValidateGameFeel
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly List<string> Report = new();
    static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    static void Call(object target, string name) => target.GetType().GetMethod(name, Private).Invoke(target, null);
    static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
        Report.Add("PASS: " + message);
    }

    public static void Run()
    {
        try
        {
            AuthorGameFeel.Validate();
            var settings = Resources.Load<GameFeelSettings>("Feedback/GameFeel");
            Check(settings != null, "Scene managers resolve the small Resources configuration asset");
            foreach (string name in new[] { "Player", "WheeliePlayer", "HoverDeliveryPlayer" })
                PlayerPrefab("Assets/_Project/Prefabs/Players/" + name + ".prefab", settings);
            PlayerPrefab("Assets/_Project/Prefabs/Player.prefab", settings);
            foreach (string name in new[] { "Truck", "Flamecouch", "ThiefGetawayTruck", "MagneticHoverboard", "ArmedMagneticHoverboard" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/" + name + ".prefab");
                Object controller = prefab.GetComponent<TruckController>();
                if (controller == null) controller = prefab.GetComponent<MagneticHoverboardController>();
                Check(controller != null && new SerializedObject(controller).FindProperty("m_gameFeel").objectReferenceValue == settings,
                    name + " uses the saved feedback configuration");
            }
            foreach (Type type in new[] { typeof(TruckController), typeof(MagneticHoverboardController) })
                Check(type.GetMethods(Private | BindingFlags.Public).Any(m => m.Name.Contains("RpcWriter") && m.Name.Contains("CrashFeedbackObserversRpc")),
                    type.Name + " crash RPC passed FishNet code generation");
            Check(typeof(PlayerHealth).GetMethods(Private | BindingFlags.Public).Any(m => m.Name.Contains("RpcWriter") && m.Name.Contains("DamageFeedbackTargetRpc")),
                "Damage target RPC passed FishNet code generation");
            ViewBehaviour(settings);
            CameraRestore();
            Render(settings, 1920, 1080);
            Render(settings, 1280, 720);
            File.WriteAllLines("GameFeelIntegrationValidation.txt", Report);
            Debug.Log("GAME_FEEL_INTEGRATION_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            File.WriteAllText("GameFeelIntegrationValidation.txt", string.Join("\n", Report) + "\nFAIL: " + e);
            Debug.LogException(e); EditorApplication.Exit(1);
        }
    }

    static void PlayerPrefab(string path, GameFeelSettings settings)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var feel = root.GetComponent<PlayerGameFeel>();
            Check(feel != null, path + " has saved player feedback");
            var data = new SerializedObject(feel);
            var camera = (Camera)data.FindProperty("m_camera").objectReferenceValue;
            var motion = (Transform)data.FindProperty("m_cameraMotion").objectReferenceValue;
            Check(data.FindProperty("m_settings").objectReferenceValue == settings && camera != null && motion != null &&
                camera.transform.parent == motion && motion.parent == root.GetComponentInChildren<ThirdPersonCameraController>(true).transform,
                path + " preserves camera references and isolates cosmetic movement");
            Check(motion.localPosition == Vector3.zero && motion.localRotation == Quaternion.identity,
                path + " starts without an authored camera displacement");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void ViewBehaviour(GameFeelSettings settings)
    {
        var view = Object.Instantiate(settings.OverlayPrefab); view.Configure(settings);
        try
        {
            var flashes = Get<float[]>(view, "m_flashes");
            view.Damage(Vector3.forward, .7f);
            Check(flashes[0] > 0f && flashes[1] == 0f && flashes[2] == 0f && flashes[3] == 0f,
                "Frontal damage flashes the front edge only");
            System.Array.Clear(flashes, 0, flashes.Length);
            view.Damage(Vector3.back + Vector3.right, 1f);
            Check(flashes[0] == 0f && flashes[1] > 0f && flashes[2] > 0f && flashes[3] == 0f,
                "Rear-right damage splits across the corresponding edges");
            view.Damage(Vector3.back + Vector3.right, 1f);
            view.Damage(Vector3.back + Vector3.right, 1f);
            Check(flashes.All(f => f <= 1f), "Repeated hits cap flash intensity");
            view.SetDriving(1f, 1f);
            Check(Get<Image[]>(view, "m_speedStreaks").All(i => i.color.a <= settings.MaximumStreakOpacity + .001f),
                "High-speed streaks obey the configured opacity cap");
            view.SetDriving(0f, 0f);
            Check(Get<Image[]>(view, "m_speedStreaks").All(i => i.color.a == 0f) && !Get<AudioSource>(view, "m_windAudio").isPlaying,
                "Driving feedback clears at rest");
            view.Delivery(7, 125); view.Delivery(8, 250); Call(view, "Update");
            Check(Get<Text>(view, "m_stampTitle").text.Contains("#7"), "First delivery starts its own stamp");
            Set(view, "m_stampAge", settings.RewardCountDuration + .01f); Call(view, "Update");
            Check(Get<Text>(view, "m_rewardText").text == "+$ 125" && Get<bool>(view, "m_cashCompleted"),
                "Reward count reaches the exact award and finishes its cash cue once");
            Set(view, "m_stampAge", settings.DeliveryStampDuration + .01f); Call(view, "Update"); Call(view, "Update");
            Check(Get<Text>(view, "m_stampTitle").text.Contains("#8"), "Simultaneous deliveries queue without losing the second award");
            Check(!Get<CanvasGroup>(view, "m_stamp").blocksRaycasts && view.GetComponent<GraphicRaycaster>() == null,
                "Celebrations leave movement, steering and UI input available");
        }
        finally { Object.DestroyImmediate(view.gameObject); }
    }

    static void CameraRestore()
    {
        var go = new GameObject("Feedback Restore Probe");
        var pivot = new GameObject("Cosmetic Pivot");
        var camera = new GameObject("Camera").AddComponent<Camera>();
        var feel = go.AddComponent<PlayerGameFeel>();
        try
        {
            Set(feel, "m_camera", camera); Set(feel, "m_cameraMotion", pivot.transform);
            camera.fieldOfView = 76f;
            Set(feel, "m_fovApplied", true); Set(feel, "m_fovOffset", 6f); Set(feel, "m_lastFov", 76f);
            Call(feel, "RemoveFov");
            Check(Mathf.Approximately(camera.fieldOfView, 70f), "Speed FOV restores the existing camera baseline");
            camera.fieldOfView = 48f;
            Set(feel, "m_fovApplied", true); Set(feel, "m_fovOffset", 6f); Set(feel, "m_lastFov", 76f);
            Call(feel, "RemoveFov");
            Check(Mathf.Approximately(camera.fieldOfView, 48f), "External dispatcher/vehicle FOV changes are preserved");
            pivot.transform.localPosition = Vector3.down * .05f; pivot.transform.localRotation = Quaternion.Euler(2f, 0f, 1f);
            Call(feel, "ResetMotion");
            Check(pivot.transform.localPosition == Vector3.zero && pivot.transform.localRotation == Quaternion.identity,
                "Disabling presentation restores the cosmetic pivot");
            Set(feel, "m_airborne", true); Set(feel, "m_fallSpeed", 30f); feel.ResetTraversal();
            Check(!Get<bool>(feel, "m_airborne") && Get<float>(feel, "m_fallSpeed") == 0f,
                "Teleport clears pending landing feedback");
            feel.Damage(1f, Vector3.forward);
            Check(Get<GameFeelView>(feel, "m_view") == null, "Unowned players do not create local feedback UI");
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(pivot); Object.DestroyImmediate(camera.gameObject); }
    }

    static void Render(GameFeelSettings settings, int width, int height)
    {
        var view = Object.Instantiate(settings.OverlayPrefab); view.Configure(settings);
        var camera = new GameObject("Feedback Preview Camera").AddComponent<Camera>();
        var target = new RenderTexture(width, height, 24);
        try
        {
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.055f, .075f, .09f);
            camera.orthographic = true; camera.orthographicSize = 5f; camera.nearClipPlane = .1f; camera.farClipPlane = 20f;
            camera.targetTexture = target;
            var canvas = view.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera; canvas.planeDistance = 1f;
            view.Delivery(12, 425); Call(view, "Update"); Set(view, "m_stampAge", .4f); Call(view, "Update");
            view.Damage(Vector3.right + Vector3.forward, 1f); Call(view, "Update"); view.SetDriving(.95f, 1f);
            Canvas.ForceUpdateCanvases(); camera.Render();
            var old = RenderTexture.active; RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
            File.WriteAllBytes("GameFeelPreview" + width + ".png", texture.EncodeToPNG());
            Object.DestroyImmediate(texture); RenderTexture.active = old;
            Report.Add("PASS: rendered saved overlay at " + width + "x" + height);
        }
        finally { camera.targetTexture = null; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(camera.gameObject); }
    }
}
