using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Read-only capture of the saved prefab; no assets or scene changes are saved.
public static class CapturePlayerWeaponHud
{
    public static void Run()
    {
        Capture("PlayerWeaponHud", 1920, 1080);
        EditorApplication.Exit(0);
    }

    public static void Capture(string filename, int width, int height,
        System.Action<CouchGuys.Gameplay.Weapons.PlayerWeaponHudView> configure = null,
        System.Action<Texture2D, CouchGuys.Gameplay.Weapons.PlayerWeaponHudView, Camera> verify = null, Color? background = null, bool includeReticle = false)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        RenderTexture target = null;
        var previous = RenderTexture.active;
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab");
            if (prefab == null) throw new System.Exception("PlayerWeaponHud prefab missing.");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
            var cameraObject = new GameObject("CaptureCamera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background ?? new Color(0.12f, 0.15f, 0.19f);
            camera.orthographic = true;
            camera.cullingMask = 1 << 5;
            camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
            target = new RenderTexture(width, height, 24);
            camera.targetTexture = target;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            if (includeReticle)
            {
                var reticlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/WeaponReticle.prefab");
                var reticleRoot = (GameObject)PrefabUtility.InstantiatePrefab(reticlePrefab, scene);
                foreach (var t in reticleRoot.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
                var reticleCanvas = reticleRoot.GetComponent<Canvas>();
                reticleCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                reticleCanvas.worldCamera = camera;
                reticleCanvas.planeDistance = 1f;
                reticleRoot.GetComponent<CouchGuys.Gameplay.Weapons.WeaponReticleView>().SetSettings(
                    AssetDatabase.LoadAssetAtPath<CouchGuys.Gameplay.Weapons.ReticleSettings>("Assets/_Project/Settings/Reticles/ShotgunReticle.asset"));
            }
            Canvas.ForceUpdateCanvases();
            configure?.Invoke(root.GetComponent<CouchGuys.Gameplay.Weapons.PlayerWeaponHudView>());
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
            // TMP does not receive its usual lifecycle in an isolated preview scene.
            foreach (var text in root.GetComponentsInChildren<TMPro.TMP_Text>())
            {
                text.GetType().GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(text, null);
                // Preview scenes do not dispatch OnEnable when a saved inactive warning is shown.
                text.GetType().GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(text, null);
                text.SetText(text.text);
                text.ForceMeshUpdate(true, true);
                text.Rebuild(UnityEngine.UI.CanvasUpdate.PreRender);
                if (!string.IsNullOrEmpty(text.text) && (text.mesh == null || text.textInfo.characterCount == 0))
                    throw new System.Exception("No preview text geometry for " + text.name + " text=" + text.text + " canvas=" + text.canvas + " font=" + text.font + " active=" + text.isActiveAndEnabled + " chars=" + text.textInfo.characterCount + " mesh=" + text.mesh);
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var report = new System.Text.StringBuilder();
            foreach (string panel in new[] { "HealthPanel", "StaminaPanel", "Hotbar", "WeaponPanel", "DeliveryPanel", "CurrencyPanel", "MinimapFrame" })
            {
                var rect = root.transform.Find(panel) as RectTransform;
                if (rect == null) continue;
                if (panel == "MinimapFrame") rect = root.GetComponent<CouchGuys.Gameplay.Weapons.PlayerWeaponHudView>().m_minimapFrame.rectTransform;
                var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var point = camera.WorldToViewportPoint(corner);
                    if (point.x < -.001f || point.x > 1.001f || point.y < -.001f || point.y > 1.001f)
                        throw new System.Exception(panel + " extends outside " + width + "x" + height);
                }
                report.AppendLine(panel + " inside viewport");
            }
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            verify?.Invoke(image, root.GetComponent<CouchGuys.Gameplay.Weapons.PlayerWeaponHudView>(), camera);
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/" + filename + ".png", image.EncodeToPNG());
            File.WriteAllText("Logs/" + filename + "-framing.txt", report.ToString());
            Object.DestroyImmediate(image);
            Debug.Log("Captured saved PlayerWeaponHud prefab at " + width + "x" + height);
        }
        finally
        {
            RenderTexture.active = previous;
            if (target != null)
            {
                foreach (var sceneRoot in scene.GetRootGameObjects())
                    foreach (var camera in sceneRoot.GetComponentsInChildren<Camera>()) camera.targetTexture = null;
                target.Release(); Object.DestroyImmediate(target);
            }
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
