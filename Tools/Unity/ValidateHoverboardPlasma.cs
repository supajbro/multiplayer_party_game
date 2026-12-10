// Explicit isolated batch rendering. No hooks, runtime builders, or source asset writes.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class ValidateHoverboardPlasma
{
    public static void Run()
    {
        try
        {
            string output = File.ReadAllText("output-path.txt");
            Directory.CreateDirectory(output);
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            var pipeline = UniversalRenderPipelineAsset.Create(renderer);
            pipeline.msaaSampleCount = 4;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/VFX/HoverboardBlastSphere.prefab");
            if (prefab == null || prefab.GetComponentsInChildren<Renderer>().Length != 2 || prefab.GetComponentInChildren<Collider>() != null)
                throw new Exception("Saved prefab must have sphere + halo renderers and no colliders.");
            var orb = UnityEngine.Object.Instantiate(prefab);
            foreach (var r in orb.GetComponentsInChildren<Renderer>())
                if (r.sharedMaterial == null || UnityEditor.ShaderUtil.ShaderHasError(r.sharedMaterial.shader))
                    throw new Exception("Plasma shader/material failed compilation.");
            var cam = new GameObject("Preview camera").AddComponent<Camera>();
            cam.transform.position = new Vector3(0,0,-3);
            cam.transform.LookAt(Vector3.zero);
            cam.fieldOfView = 32;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.018f,.028f,.038f);
            cam.allowHDR = true;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var volume = new GameObject("Preview bloom").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = volume.sharedProfile.Add<Bloom>();
            bloom.threshold.Override(.8f); bloom.intensity.Override(.65f); bloom.scatter.Override(.65f);
            var rt = new RenderTexture(800,800,24,RenderTextureFormat.ARGBHalf);
            cam.targetTexture = rt;
            for (int frame=0; frame<3; frame++)
            {
                foreach (var r in orb.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_PreviewTime", frame*.7f);
                cam.Render();
                RenderTexture.active = rt;
                var image = new Texture2D(800,800,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,800,800),0,0); image.Apply();
                File.WriteAllBytes(Path.Combine(output,"Plasma-"+frame+".png"),image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
            }
            File.WriteAllText(Path.Combine(output,"Validation.txt"),"PASS: saved sphere + billboard halo; no colliders; URP shader compiled; rendered three animation times.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
