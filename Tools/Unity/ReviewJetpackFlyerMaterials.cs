using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class ReviewJetpackFlyerMaterials
{
    public static void Run()
    {
        string output = Path.GetFullPath("../../Artifacts/JetpackFlyerMaterials");
        Directory.CreateDirectory(output);
        ShaderUtil.allowAsyncCompilation = false;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AssetDatabase.ImportAsset("Assets/_Project/Models/Jetpack/CouchGuys_Jetpack.fbx", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/AI/JetpackFlyer.prefab");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Jetpack/CouchGuys_Jetpack.fbx");
        var robot = Object.Instantiate(prefab);
        var sources = model.GetComponentsInChildren<MeshRenderer>(true);
        // Isolate the saved mounted jetpack for a clear material close-up.
        foreach (var renderer in robot.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = sources.Any(source => source.name == renderer.name);
        string report = "Saved JetpackFlyer prefab material validation\n";
        foreach (var source in sources)
        {
            var target = robot.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == source.name);
            if (target.GetComponent<MeshFilter>().sharedMesh != source.GetComponent<MeshFilter>().sharedMesh)
                throw new Exception("Incorrect jetpack mesh: " + source.name);
            if (!target.sharedMaterials.SequenceEqual(source.sharedMaterials))
                throw new Exception("Material mismatch: " + source.name + " expected " + string.Join(",", source.sharedMaterials.Select(m => m ? m.name : "NULL")));
            foreach (var material in target.sharedMaterials)
                if (!material || !material.shader || !material.shader.isSupported || material.shader.name.Contains("Error"))
                    throw new Exception("Missing or unsupported material: " + source.name);
            report += "PASS " + source.name + ": original FBX mesh and materials: " + string.Join(", ", target.sharedMaterials.Select(m => m.name)) + "\n";
        }
        var data = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(data);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.65f, .69f, .75f);
        var sun = new GameObject("Review light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 2.3f;
        sun.transform.rotation = Quaternion.Euler(35, -140, 0);
        var bounds = new Bounds();
        bool first = true;
        foreach (var r in robot.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled))
        {
            if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
        }
        var camera = new GameObject("Review camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.12f, .16f, .21f);
        camera.orthographic = true;
        camera.orthographicSize = bounds.extents.y * 1.22f;
        camera.nearClipPlane = .01f;
        camera.farClipPlane = 100;
        camera.transform.position = bounds.center + new Vector3(2.6f, 1.0f, -6f).normalized * bounds.size.magnitude * 2;
        camera.transform.LookAt(bounds.center);
        var rt = new RenderTexture(1400, 1400, 24);
        camera.targetTexture = rt;
        camera.Render();
        camera.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(1400, 1400, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1400, 1400), 0, 0);
        image.Apply();
        File.WriteAllBytes(output + "/JetpackFlyer.png", image.EncodeToPNG());
        File.WriteAllText(output + "/Validation.txt", report + "PASS headless URP render of saved flyer prefab\n");
        RenderTexture.active = null;
        camera.targetTexture = null;
        rt.Release();
        Debug.Log(report);
    }
}
