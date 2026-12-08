using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class CaptureCharacter03
{
    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Hodaart/HodaartLowPolyCharacterCollection3/Prefabs/Character 03.prefab");
            if (!prefab) throw new Exception("Character 03 prefab missing");
            var model = UnityEngine.Object.Instantiate(prefab);
            foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
            var renderers = model.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            if (renderers.Length == 0) throw new Exception("No visible character meshes");
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(source =>
                {
                    var material = new Material(Shader.Find("Standard"));
                    if (source)
                    {
                        material.mainTexture = source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
                        material.color = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white;
                    }
                    if (!material.mainTexture)
                        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Hodaart/HodaartLowPolyCharacterCollection3/Textures/Characters Color Pallet.png");
                    material.SetFloat("_Glossiness", 0.12f);
                    return material;
                }).ToArray();
            }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.42f, 0.46f);
            AddLight("Key", new Vector3(35, -35, 0), 0.9f);
            AddLight("Fill", new Vector3(15, 145, 0), 0.3f);
            var camera = new GameObject("Capture camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.18f, 0.22f);
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x) * 1.23f;
            camera.transform.position = bounds.center + new Vector3(0.25f, 0.08f, 1f).normalized * bounds.size.magnitude * 2.5f;
            camera.transform.LookAt(bounds.center);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 1000f;
            ShaderUtil.allowAsyncCompilation = false;
            var rt = new RenderTexture(1600, 1600, 24);
            camera.targetTexture = rt;
            for (int i = 0; i < 5; i++) camera.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(1600, 1600, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1600, 1600), 0, 0);
            texture.Apply();
            var output = Path.GetFullPath("../Character_03.png");
            File.WriteAllBytes(output, texture.EncodeToPNG());
            Debug.Log($"Character capture saved: {output}; bounds={bounds}; renderers={renderers.Length}");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    private static void AddLight(string name, Vector3 rotation, float intensity)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.transform.rotation = Quaternion.Euler(rotation);
    }
}
