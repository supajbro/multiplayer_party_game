using System;
using System.IO;
using System.Linq;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit batch entry point. Does not save or modify scene/prefab assets.
public static class CaptureCurrentGrass
{
    public static void WholeSuburb()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root=new GameObject("Whole suburb capture");
            var generator=root.AddComponent<NeighbourhoodGenerator>();
            generator.Generate(AssetDatabase.LoadAssetAtPath<RegionDefinition>(
                "Assets/_Project/Settings/Regions/Region_Suburbs.asset"),95123);
            if(!generator.LastValidationSucceeded) throw new Exception("Generation failed");
            var bounds=generator.GeneratedTerrain.GetComponent<MeshRenderer>().bounds;
            foreach(var road in generator.GeneratedRoads)
                foreach(var renderer in road.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
            foreach(var renderer in generator.GeneratedStartingArea.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(renderer.bounds);
            var camera=new GameObject("Whole suburb camera").AddComponent<Camera>();
            camera.tag="MainCamera";camera.orthographic=true;camera.aspect=2560f/1440;
            camera.nearClipPlane=0.1f;camera.farClipPlane=5000;
            camera.clearFlags=CameraClearFlags.Skybox;
            Quaternion rotation=Quaternion.Euler(67,-18,0);
            Vector3 min=new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity);
            Vector3 max=-min;
            for(int i=0;i<8;i++)
            {
                Vector3 corner=bounds.center+Vector3.Scale(bounds.extents,
                    new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                Vector3 projected=Quaternion.Inverse(rotation)*(corner-bounds.center);
                min=Vector3.Min(min,projected);max=Vector3.Max(max,projected);
            }
            camera.orthographicSize=Mathf.Max((max.y-min.y)*0.5f,(max.x-min.x)*0.5f/camera.aspect)*1.04f;
            Vector3 target=bounds.center+rotation*new Vector3((min.x+max.x)*0.5f,(min.y+max.y)*0.5f,0);
            RenderSettings.fog=false; // Overview presentation only; do not obscure the distant half of the map.
            ShaderUtil.allowAsyncCompilation=false;
            Capture(camera,target-rotation*Vector3.forward*1800,target,"Grass_Whole_Suburb.png",2560,1440);
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Current suburbs capture");
            var generator = root.AddComponent<NeighbourhoodGenerator>();
            generator.Generate(AssetDatabase.LoadAssetAtPath<RegionDefinition>(
                "Assets/_Project/Settings/Regions/Region_Suburbs.asset"), 95123);
            if (!generator.LastValidationSucceeded) throw new Exception("Generation validation failed");
            var camera = new GameObject("Grass capture camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 60; camera.farClipPlane = 1500;
            camera.clearFlags = CameraClearFlags.Skybox;
            ShaderUtil.allowAsyncCompilation = false;
            var property = generator.GeneratedProperties.First(p => p.Zone == SuburbZone.Easy);
            var driveway = property.DrivewayEnd - property.DrivewayStart;
            driveway.y = 0;
            var forward = driveway.sqrMagnitude > 0.01f ? driveway.normalized : property.transform.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            var centre = (property.DrivewayStart + property.DrivewayEnd) * 0.5f;
            Capture(camera, centre - forward * 13 + right * 13 + Vector3.up * 13,
                centre + forward * 4, "Grass_Implemented_Overview.png");
            Capture(camera, centre - forward * 4 + right * 5 + Vector3.up * 2.4f,
                centre + forward * 7 + right * 5, "Grass_Implemented_Close.png");
            var grass = root.GetComponentInChildren<GeneratedGrassTufts>();
            if(grass == null || grass.TuftCount <= 0 || grass.TriangleCount > 20000 || grass.ClusterPrefab == null)
                throw new Exception("Grass budget/prefab validation failed");
            if(root.GetComponentsInChildren<GeneratedGrassTufts>().Length != 1)
                throw new Exception("Expected one saved grass field instance");
            if(grass.LastSubmittedBatchCount == 0 || grass.GetComponentsInChildren<Collider>().Length > 0)
                throw new Exception("Grass must render visible batches without colliders");
            var material=generator.GeneratedTerrain.GetComponent<MeshRenderer>().sharedMaterial;
            if(material.GetTexture("_LawnMask")==null || material.GetTexture("_SurfaceDetail")==null)
                throw new Exception("Lawn surface textures missing");
            File.WriteAllText("Logs/GrassCapture.txt", $"Current project region and grass settings; seed={generator.CurrentSeed}\n" +
                $"Generated scene capture, no players or HUD. Region atmosphere and lighting.\nGrass batches={grass.BatchCount}; visible batches={grass.LastSubmittedBatchCount}; clusters={grass.TuftCount}; triangles={grass.TriangleCount}; terrain vertices={generator.GeneratedTerrain.VertexCount}\n");
            foreach(var seed in new[]{72139,38107})
            {
                generator.Generate(generator.SelectedRegion,seed);
                grass=root.GetComponentInChildren<GeneratedGrassTufts>();
                if(!generator.LastValidationSucceeded || grass==null || grass.TuftCount==0 || grass.TriangleCount>20000)
                    throw new Exception("Grass generation smoke check failed: "+seed);
                File.AppendAllText("Logs/GrassCapture.txt",$"PASS seed={generator.CurrentSeed} clusters={grass.TuftCount} triangles={grass.TriangleCount}\n");
            }
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    private static void Capture(Camera camera, Vector3 position, Vector3 lookAt, string name, int width=1920, int height=1080)
    {
        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt-position));
        var rt = RenderTexture.GetTemporary(width,height,24);
        var previous = RenderTexture.active;
        camera.targetTexture = rt;
        try
        {
            foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                canvas.gameObject.SetActive(false);
            // The runtime culler may have hidden chunks before the capture camera existed.
            foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if(r.name.StartsWith("GrassChunk_")) r.enabled = true;
            for(int i=0;i<4;i++) camera.Render();
            RenderTexture.active = rt;
            var pixels = new Texture2D(width,height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,width,height),0,0); pixels.Apply();
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/"+name,pixels.EncodeToPNG());
            Object.DestroyImmediate(pixels);
        }
        finally { camera.targetTexture=null; RenderTexture.active=previous; RenderTexture.ReleaseTemporary(rt); }
    }
}
