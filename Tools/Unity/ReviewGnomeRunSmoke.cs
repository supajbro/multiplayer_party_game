using System;
using System.IO;
using CouchGuys.Gameplay.Gnomes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class ReviewGnomeRunSmoke
{
    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var data = ScriptableObject.CreateInstance<UniversalRendererData>();
            var pipeline = UniversalRenderPipelineAsset.Create(data);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.7f, .75f, .85f);
            var sun = new GameObject("Review sunlight").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.5f;
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 3f;
            var groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            groundMaterial.color = new Color(.23f, .30f, .26f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuthorGnomeRunSmoke.GnomePath);
            for (int i = 0; i < 6; i++)
            {
                var gnome = Object.Instantiate(prefab, new Vector3(3.3f - i * 1.2f, .02f, 0f), Quaternion.LookRotation(Vector3.right));
                gnome.transform.localScale = Vector3.one * .75f;
                gnome.GetComponent<AngryGnome>().enabled = false;
                var animator = gnome.GetComponentInChildren<Animator>();
                animator.Play("AngryCharge_Run", 0, i * .13f); animator.Update(0f); animator.enabled = false;
                var effect = gnome.GetComponentInChildren<GnomeRunSmoke>(); effect.enabled = false;
                var ps = effect.GetComponent<ParticleSystem>();
                if (!ps.GetComponent<Renderer>().sharedMaterial.shader.isSupported) throw new Exception("Smoke shader is unsupported.");
                ps.Play(false);
                for (int j = 0; j < 6; j++)
                {
                    ps.Emit(new ParticleSystem.EmitParams
                    {
                        position = effect.transform.position + new Vector3(-j * .15f, .02f, (j % 2 == 0 ? -.04f : .04f)),
                        velocity = new Vector3(-.22f, .08f, 0f),
                        startLifetime = .8f,
                        startSize = .27f + j * .025f
                    }, 1);
                }
                ps.Simulate(.22f, false, false); ps.Pause(false);
            }
            var camera = new GameObject("Review camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(5f, 3.7f, -8f);
            camera.transform.LookAt(new Vector3(.3f, .35f, 0f));
            camera.orthographic = true; camera.orthographicSize = 2.7f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.18f, .24f, .28f);
            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply();
            File.WriteAllBytes(Path.GetFullPath("../GnomeRunSmokeReview.png"), image.EncodeToPNG());
            RenderTexture.active = null; camera.targetTexture = null; target.Release();
            Object.DestroyImmediate(image); Object.DestroyImmediate(target);
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
