// Explicit isolated batch authoring/validation. Never runs on import or reload.
using System;
using System.IO;
using System.Linq;
using CouchGuys.Editor;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Sled;
using CouchGuys.Tests.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class MediumCouchSledValidation
{
    public static void Run()
    {
        string output = Path.Combine(Directory.GetCurrentDirectory(), "Artifacts/MediumCouchSled");
        Directory.CreateDirectory(output);
        File.Delete(Path.Combine(output, "Failure.txt"));
        File.Delete(Path.Combine(output, "Results.txt"));
        try
        {
            MediumCouchAuthoring.AlignGrabPoints();
            MediumCouchAuthoring.Validate();
            var tests = new MediumCouchAssetTests();
            tests.MediumSelectionResolvesOnlyItsSavedPrefabsAndPreservesOtherTiers();
            for (int i = 0; i < 3; i++) tests.ResizedMediumCouchFitsEveryDockAndAppliesSurfaceAlignedGrabPoints(i);
            var hard = new HardCouchAssetTests();
            hard.LuxuryAssetsHaveValidLodsMaterialsAndEditableBounds();
            hard.EveryHardCouchFitsTheActualSledDockAndHasReachableGrabPositions();
            hard.HardSelectionIsSerializedAndDisjointFromEasyAndMedium();
            Capture(output);
            File.WriteAllText(Path.Combine(output, "Results.txt"),
                "PASS: Medium mesh/LOD/material/collision validation.\n" +
                "PASS: All three Medium variants fit and select each of the four saved sled docks.\n" +
                "PASS: All twelve live grab transforms match saved overrides after translation and rotation.\n" +
                "PASS: Each grab is 6-7 cm outside the actual LOD0 mesh surface.\n" +
                "PASS: Oversized couch reports rejection in loading prompt.\n" +
                "PASS: Tier selection and Hard couch asset regressions.\n");
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            File.WriteAllText(Path.Combine(output, "Failure.txt"), exception.ToString());
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static void Capture(string output)
    {
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        ShaderUtil.allowAsyncCompilation = false;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.7f, .7f, .7f);
        var sun = new GameObject("Studio key").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 2f;
        sun.transform.rotation = Quaternion.Euler(45, -30, 0);
        var camera = new GameObject("Batch camera").AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 1.5f;
        camera.backgroundColor = new Color(.26f, .29f, .33f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.nearClipPlane = .01f;
        camera.farClipPlane = 100f;
        var markerMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        markerMaterial.color = Color.cyan;
        var couchRoots = new GameObject[3];
        for (int i = 0; i < 3; i++)
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Couches/Medium/MediumCouch_{i + 1:00}.prefab"));
            couchRoots[i] = root;
            root.transform.position = Vector3.right * (i - 1) * 3f;
            root.GetComponent<LODGroup>().ForceLOD(0);
            var profile = root.GetComponent<CouchVisualBounds>();
            for (int j = 0; j < 4; j++)
            {
                profile.TryGetGrabPosition(j, out var point);
                var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                marker.transform.SetParent(root.transform, false);
                marker.transform.localPosition = point;
                marker.transform.localScale = Vector3.one * .09f;
                marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            }
        }
        Save(camera, output, "GrabPoints-Front", new Vector3(0, 2.6f, -6), new Vector3(0, .5f, 0), 2.4f);
        Save(camera, output, "GrabPoints-Rear", new Vector3(0, 2.6f, 6), new Vector3(0, .5f, 0), 2.4f);
        foreach (var root in couchRoots) Object.DestroyImmediate(root);
        var sledRoot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Sled.prefab"));
        sledRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var behaviour in sledRoot.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
        foreach (var group in sledRoot.GetComponentsInChildren<LODGroup>()) group.ForceLOD(0);
        var sled = sledRoot.GetComponent<SledController>();
        for (int i = 0; i < sled.CouchDockCount; i++)
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Couches/Medium/MediumCouch_{i % 3 + 1:00}.prefab"));
            var bounds = root.GetComponent<CouchVisualBounds>().CollisionBounds;
            var dock = sled.GetCouchDock(i);
            root.transform.SetPositionAndRotation(dock.position + dock.rotation * new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z), dock.rotation);
            root.GetComponent<LODGroup>().ForceLOD(0);
        }
        Save(camera, output, "Sled-FourMediumCouches", new Vector3(7, 7, -8), new Vector3(0, .65f, 0), 3.2f);
    }

    private static void Save(Camera camera, string output, string name, Vector3 position, Vector3 target, float size)
    {
        camera.transform.position = position;
        camera.transform.LookAt(target);
        camera.orthographicSize = size;
        var rt = new RenderTexture(1800, 900, 24);
        camera.targetTexture = rt;
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var texture = new Texture2D(1800, 900, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, 1800, 900), 0, 0);
        texture.Apply();
        File.WriteAllBytes(Path.Combine(output, name + ".png"), texture.EncodeToPNG());
        RenderTexture.active = previous;
        camera.targetTexture = null;
        Object.DestroyImmediate(texture);
        rt.Release();
        Object.DestroyImmediate(rt);
    }
}
