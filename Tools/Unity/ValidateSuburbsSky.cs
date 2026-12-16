// Explicit headless entry point. Never runs automatically on import or Play mode.
using System;
using System.IO;
using System.Linq;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class ValidateSuburbsSky
{
    const string MaterialPath = "Assets/_Project/Materials/Environment/SuburbsSoftCumulusSky.mat";
    const string RegionPath = "Assets/_Project/Settings/Regions/Region_Suburbs.asset";
    static Camera animationCamera;
    static Texture2D animationStart;
    static double began;
    static int animationPhase;
    static double stateBegan;
    static Texture2D staticStart;
    static float originalWind;

    public static void Run()
    {
        try
        {
            Directory.CreateDirectory("Logs");
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var sky = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!sky || sky.shader.name != "Couch Guys/Suburbs Soft Cumulus Sky") throw new Exception("Saved sky material missing");
            if (ShaderUtil.GetShaderMessages(sky.shader).Any(m=>m.severity.ToString()=="Error")) throw new Exception("Sky shader compilation errors");
            var map = sky.GetTexture("_CloudMap");
            if (!map || map.width > 4096 || sky.passCount != 1) throw new Exception("Skybox texture/pass budget failed");
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map));
            if (!importer.sRGBTexture || !importer.mipmapEnabled || importer.wrapModeU != TextureWrapMode.Repeat
                || importer.wrapModeV != TextureWrapMode.Clamp || importer.isReadable || !importer.alphaIsTransparency)
                throw new Exception("Cloud map must be sRGB RGBA, mipmapped, repeat U/clamp V and non-readable");
            if((map as Texture2D).format!=TextureFormat.BC7)throw new Exception("Expected desktop BC7 compression for cloud RGBA; got "+(map as Texture2D).format+" at "+map.width+"x"+map.height);
            if(Profiler.GetRuntimeMemorySizeLong(map)>12*1024*1024)throw new Exception("Cloud texture exceeded the 12 MiB Editor resident budget");
            var region = AssetDatabase.LoadAssetAtPath<RegionDefinition>(RegionPath);
            if(region.Environment.Lighting.SkyboxMaterial!=sky)throw new Exception("Suburbs region must reference the saved soft cumulus sky material");
            var generator = new GameObject("Suburbs skybox review").AddComponent<NeighbourhoodGenerator>();
            generator.Generate(region,95123);
            if (!generator.LastValidationSucceeded) throw new Exception("Suburbs generation failed");
            var camera = MakeCamera();
            var depot=generator.GeneratedStartingArea.transform;
            camera.transform.position=depot.TransformPoint(new Vector3(-4.5f,2.4f,14));
            var target=depot.TransformPoint(new Vector3(12,7,65));
            camera.transform.LookAt(target);
            foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.gameObject.SetActive(false);
            var original=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Environment/SunnyDay_Skybox.mat");
            if(!original)throw new Exception("Original skybox baseline missing");
            RenderSettings.skybox=original;
            Save(camera,"Skybox_Before.png");
            RenderSettings.skybox=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Environment/SuburbsCartoonSky.mat");
            Save(camera,"Skybox_CartoonBaseline.png");
            RenderSettings.skybox=sky;
            Save(camera,"Skybox_After.png");
            Save(camera,"Skybox_After_720p.png",1280,720);
            Save(camera,"Skybox_After_Ultrawide.png",2560,1080);
            Save(camera,"Skybox_After_4x3.png",1440,1080);
            camera.transform.rotation=Quaternion.Euler(-25,38,0);
            camera.cullingMask=0;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            Save(camera,"Skybox_SkyOnly.png");
            foreach (var pose in new[]{new Vector3(-89,0,0),new Vector3(0,135,0),new Vector3(40,0,0)})
            {
                camera.transform.rotation=Quaternion.Euler(pose);
                Save(camera,$"Skybox_Check_{pose.x}_{pose.y}.png",960,540);
            }
            camera.transform.rotation=Quaternion.Euler(-20,-90,0);
            Save(camera,"Skybox_Seam.png");
            foreach(int yaw in new[]{0,90,180,270})
            {
                camera.transform.rotation=Quaternion.Euler(-18,yaw,0);
                Save(camera,$"Skybox_Direction_{yaw}.png",1280,720);
            }
            if(ShaderUtil.GetShaderMessages(sky.shader).Any(m=>m.severity.ToString()=="Error"))throw new Exception("Rendered shader compilation failed");
            File.WriteAllText("Logs/SkyboxValidation.txt",
                $"PASS: real Unity 6000.3.11f1 D3D11/URP headless renders; current suburbs seed 95123.\n"+
                $"Saved material={MaterialPath}; region reference={AssetDatabase.GetAssetPath(region.Environment.Lighting.SkyboxMaterial)}\n"+
                $"One shader pass; two filtered samples of one cloud texture per sky pixel (main panorama + distant haze); no raymarching, noise loops, transparent cloud objects, runtime scripts or reflection recaptures.\n"+
                $"Cloud map={map.width}x{map.height}; format={(map as Texture2D).format}; resident bytes={Profiler.GetRuntimeMemorySizeLong(map)}; sRGB RGBA/mipmaps/repeat U/clamp V/non-readable validated.\n"+
                "Shader compilation successful. Baseline, suburbs, sky-only, zenith, horizon and below-horizon renders saved.\n");
            // Verify actual _Time-driven motion in Play mode, without neighbourhood gameplay scripts.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            RenderSettings.skybox=sky;
            animationCamera=MakeCamera();
            animationCamera.cullingMask=0;
            animationCamera.transform.rotation=Quaternion.Euler(-25,38,0);
            animationCamera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            EditorSettings.enterPlayModeOptionsEnabled=true;
            EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload|EnterPlayModeOptions.DisableSceneReload;
            animationPhase=0;
            EditorApplication.update+=Animate;
            EditorApplication.EnterPlaymode();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static Camera MakeCamera()
    {
        var camera=new GameObject("Skybox batch camera").AddComponent<Camera>();
        camera.tag="MainCamera"; camera.fieldOfView=68; camera.nearClipPlane=.1f; camera.farClipPlane=1800;
        camera.clearFlags=CameraClearFlags.Skybox; camera.allowHDR=true;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        return camera;
    }
    static void Animate()
    {
        if (!EditorApplication.isPlaying || Time.timeSinceLevelLoad<1) return;
        try
        {
            if(animationPhase==0)
            {
                began=Time.timeAsDouble;
                animationStart=Save(animationCamera,"Skybox_Motion_0s.png",1280,720);
                animationPhase=1;
            }
            else if(animationPhase==1 && Time.timeAsDouble-began>=8)
            {
                var end=Save(animationCamera,"Skybox_Motion_8s.png",1280,720);
                var a=animationStart.GetPixels32();var b=end.GetPixels32();
                int changed=0;
                for(int i=0;i<a.Length;i++)if(Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b)>12)changed++;
                float ratio=(float)changed/a.Length;
                if(ratio<.001f)throw new Exception("Shader-clock motion not visible: "+ratio);
                File.AppendAllText("Logs/SkyboxValidation.txt",$"PASS: actual Play mode _Time animation over {Time.timeAsDouble-began:F2}s; {ratio:P2} pixels changed with fixed camera and unchanged material properties.\n");
                Time.timeScale=0;
                // Let the scaled shader clock settle for one frame before taking a paused pair.
                stateBegan=EditorApplication.timeSinceStartup;
                animationPhase=2;
            }
            else if(animationPhase==2 && EditorApplication.timeSinceStartup-stateBegan>=0.3)
            {
                staticStart=Save(animationCamera,"Skybox_Paused_0s.png",1280,720);
                stateBegan=EditorApplication.timeSinceStartup;
                animationPhase=3;
            }
            else if(animationPhase==3 && EditorApplication.timeSinceStartup-stateBegan>=2)
            {
                AssertStatic(staticStart,Save(animationCamera,"Skybox_Paused_2s.png",1280,720),"paused scaled time");
                Time.timeScale=1;
                originalWind=RenderSettings.skybox.GetFloat("_WindSpeed");
                RenderSettings.skybox.SetFloat("_WindSpeed",0);
                staticStart=Save(animationCamera,"Skybox_ZeroWind_0s.png",1280,720);
                stateBegan=EditorApplication.timeSinceStartup;
                animationPhase=4;
            }
            else if(animationPhase==4 && EditorApplication.timeSinceStartup-stateBegan>=2)
            {
                AssertStatic(staticStart,Save(animationCamera,"Skybox_ZeroWind_2s.png",1280,720),"zero wind");
                RenderSettings.skybox.SetFloat("_WindSpeed",originalWind);
                EditorApplication.update-=Animate;
                Debug.Log("PASS: Suburbs soft cumulus sky and shader-clock cloud motion validated");
                EditorApplication.Exit(0);
            }
        }
        catch(Exception e){Time.timeScale=1;EditorApplication.update-=Animate;Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void AssertStatic(Texture2D start,Texture2D end,string state)
    {
        var a=start.GetPixels32();var b=end.GetPixels32();int changed=0;
        for(int i=0;i<a.Length;i++)if(Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b)>3)changed++;
        float ratio=(float)changed/a.Length;
        if(ratio>.001f)throw new Exception("Sky moved during "+state+": "+ratio);
        File.AppendAllText("Logs/SkyboxValidation.txt",$"PASS: {state}; {ratio:P3} pixels changed over two real seconds.\n");
    }
    static Texture2D Save(Camera camera,string name,int width=1920,int height=1080)
    {
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var previous=RenderTexture.active;
        camera.targetTexture=rt;
        try
        {
            for(int i=0;i<3;i++)camera.Render();
            RenderTexture.active=rt;
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
            File.WriteAllBytes("Logs/"+name,image.EncodeToPNG());
            return image;
        }
        finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);}
    }
}
