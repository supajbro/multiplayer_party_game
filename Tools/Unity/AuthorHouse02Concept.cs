// Explicit batch commands only. Preserves all existing gameplay, access and collision objects.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class AuthorHouse02Concept
{
    public const string Prefab="Assets/_Project/Prefabs/Houses/House_02.prefab";
    const string Model="Assets/_Project/Models/Houses/SmallHouses/House02Concept/House02_Concept.fbx";
    const string Art="Assets/_Project/Art/Houses/House02Concept";
    [Serializable] public class MaterialSpec { public float[] color;public float roughness,metallic; }
    [Serializable] public class MaterialEntry {public string name;public MaterialSpec spec;}
    [Serializable] public class Palette {public MaterialEntry[] materials;}
    static readonly long[] budgets={70000,25000,8000,3000};
    static bool Under(Transform item,Transform parent)=>parent && (item==parent||item.IsChildOf(parent));
    public static void Run()
    {
        try
        {
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).transform.Find("VisualRoot/House02_ConceptVisuals"))
                throw new Exception("House concept is already installed; edit the saved prefab instead of rebuilding.");
            Directory.CreateDirectory(Art);AssetDatabase.Refresh();
            var importer=(ModelImporter)AssetImporter.GetAtPath(Model);
            importer.importCameras=false;importer.importLights=false;importer.importAnimation=false;
            importer.generateMeshLods=false;importer.isReadable=true;importer.importVisibility=false;
            importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;importer.SaveAndReimport();
            foreach(string name in new[]{"H02C_Siding","H02C_RoofTiles","H02C_WindowReflection"})
            {
                var ti=(TextureImporter)AssetImporter.GetAtPath(Art+"/"+name+".png");
                ti.sRGBTexture=true;ti.mipmapEnabled=true;ti.anisoLevel=8;ti.filterMode=FilterMode.Trilinear;
                ti.wrapMode=name.Contains("Window")?TextureWrapMode.Clamp:TextureWrapMode.Repeat;ti.maxTextureSize=1024;ti.textureCompression=TextureImporterCompression.CompressedHQ;ti.SaveAndReimport();
            }
            var materials=new Dictionary<string,Material>();
            var palette=JsonUtility.FromJson<Palette>(File.ReadAllText("house02-palette.json"));
            foreach(var entry in palette.materials)
            {
                var s=entry.spec;var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="H02C_"+entry.name};
                m.SetColor("_BaseColor",new Color(s.color[0],s.color[1],s.color[2]));
                m.SetFloat("_Smoothness",1-s.roughness);m.SetFloat("_Metallic",s.metallic);m.enableInstancing=true;
                string texture=entry.name=="WallSheet"?"H02C_Siding":entry.name=="RoofSheet"?"H02C_RoofTiles":entry.name=="Window"?"H02C_WindowReflection":null;
                if(texture!=null)m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/"+texture+".png"));
                if(entry.name=="Lamp") {m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",new Color(1,.65f,.23f)*1.5f);}
                AssetDatabase.CreateAsset(m,Art+"/"+m.name+".mat");materials.Add(m.name,m);
            }
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            var visual=root.transform.Find("VisualRoot");var group=visual.GetComponent<LODGroup>();
            var modules=root.GetComponent<HouseExteriorModuleSet>();int legacyHidden=0;
            var collisionBefore=root.GetComponentsInChildren<Collider>(true).Length;
            foreach(var r in visual.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(Under(r.transform,modules.DrivewaySlabTemplate)||Under(r.transform,modules.FootpathSlabTemplate)||Under(r.transform,modules.PathLightTemplate))continue;
                r.enabled=false;legacyHidden++;
            }
            var sourceAsset=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var replacement=(GameObject)PrefabUtility.InstantiatePrefab(sourceAsset,visual);
            replacement.name="House02_ConceptVisuals";replacement.transform.localPosition=sourceAsset.transform.localPosition;
            replacement.transform.localRotation=sourceAsset.transform.localRotation;replacement.transform.localScale=sourceAsset.transform.localScale;
            foreach(var nested in replacement.GetComponentsInChildren<LODGroup>(true))Object.DestroyImmediate(nested);
            var renderers=replacement.GetComponentsInChildren<MeshRenderer>(true);
            foreach(var r in renderers)
            {
                r.sharedMaterials=r.sharedMaterials.Select(m=>materials.TryGetValue(m.name,out var saved)?saved:throw new Exception("Unmapped material: "+m.name)).ToArray();
                r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;r.lightProbeUsage=LightProbeUsage.BlendProbes;
            }
            var lods=new LOD[4];long[] triangles=new long[4];
            for(int i=0;i<4;i++)
            {
                var rs=renderers.Where(r=>r.name.Contains("H02_Concept_L"+i)).ToArray();
                if(rs.Length!=1)throw new Exception("Expected one saved material-batched mesh at LOD "+i+", found "+rs.Length);
                var mesh=rs[0].GetComponent<MeshFilter>().sharedMesh;triangles[i]=mesh.triangles.LongLength/3;
                if(triangles[i]<=0||triangles[i]>budgets[i])throw new Exception("Geometry budget exceeded at LOD "+i+": "+triangles[i]);
                lods[i]=new LOD(new[]{.6f,.3f,.12f,.01f}[i],rs);
            }
            group.SetLODs(lods);group.RecalculateBounds();
            if(collisionBefore!=root.GetComponentsInChildren<Collider>(true).Length)throw new Exception("Collision count changed");
            if(!modules.IsConfigured)throw new Exception("Access module references lost");
            PrefabUtility.SaveAsPrefabAsset(root,Prefab);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/House02ConceptBuild.txt",$"PASS: saved House_02 prefab updated in place. Authored Blender LOD triangles: {string.Join(", ",triangles)}. Disabled {legacyHidden} legacy visual renderers; existing collider and access objects retained. Collider count={collisionBefore}. Material references saved. No runtime model/prefab builders.\n");
            CapturePrefab();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static Camera Camera()
    {
        var cam=new GameObject("House prefab review camera").AddComponent<Camera>();cam.fieldOfView=40;cam.farClipPlane=200;cam.nearClipPlane=.15f;cam.allowHDR=true;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.22f,.29f,.37f);
        var data=cam.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
        return cam;
    }
    public static void RepairImportTransform()
    {
        try
        {
            var root=PrefabUtility.LoadPrefabContents(Prefab);var model=root.transform.Find("VisualRoot/House02_ConceptVisuals");
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Model).transform;
            Debug.Log($"Imported source transform: position={source.localPosition} rotation={source.localEulerAngles} scale={source.localScale}");
            model.localPosition=source.localPosition;model.localRotation=source.localRotation;model.localScale=source.localScale;
            var renderer=model.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.Contains("H02_Concept_L0"));
            Debug.Log($"Corrected house render bounds: {renderer.bounds}");
            root.GetComponentInChildren<LODGroup>().RecalculateBounds();
            PrefabUtility.SaveAsPrefabAsset(root,Prefab);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();CapturePrefab();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Capture(Camera cam,Vector3 position,Vector3 target,string name)
    {
        cam.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
        var rt=new RenderTexture(1920,1440,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);rt.Create();cam.targetTexture=rt;
        var old=RenderTexture.active;for(int i=0;i<5;i++)cam.Render();RenderTexture.active=rt;
        var image=new Texture2D(1920,1440,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1440),0,0);image.Apply();File.WriteAllBytes("Logs/"+name,image.EncodeToPNG());
        Object.DestroyImmediate(image);cam.targetTexture=null;RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);
    }
    public static void CapturePrefab()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var lod=root.GetComponentInChildren<LODGroup>();lod.ForceLOD(0);
            var region=AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset");var lighting=region.Environment.Lighting;
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=lighting.AmbientSkyColour;RenderSettings.ambientEquatorColor=lighting.AmbientEquatorColour;RenderSettings.ambientGroundColor=lighting.AmbientGroundColour;RenderSettings.fog=false;
            var light=new GameObject("Prefab studio warm key").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(35,140,0);light.color=lighting.SunColour;light.intensity=lighting.SunIntensity;light.shadows=LightShadows.Soft;
            var fill=new GameObject("Prefab studio fill").AddComponent<Light>();fill.type=LightType.Directional;fill.color=new Color(.68f,.80f,1);fill.intensity=.35f;fill.transform.rotation=Quaternion.Euler(35,-120,0);fill.shadows=LightShadows.None;
            var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);ground.transform.position=new Vector3(0,-.03f,0);ground.transform.localScale=Vector3.one*10;
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetColor("_BaseColor",new Color(.29f,.36f,.30f));mat.SetFloat("_Smoothness",.12f);ground.GetComponent<Renderer>().sharedMaterial=mat;
            var volume=new GameObject("Review post processing").AddComponent<Volume>();volume.isGlobal=true;volume.sharedProfile=lighting.PostProcessingProfile;
            ShaderUtil.allowAsyncCompilation=false;
            var cam=Camera();Capture(cam,new Vector3(-23,13,29),new Vector3(0,3.3f,-1.8f),"House02_Concept_Prefab.png");
            Capture(cam,new Vector3(22,11,26),new Vector3(0,3.2f,-1.8f),"House02_Concept_Prefab_Alternate.png");
            Validate();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Validate()
    {
        try
        {
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);var group=root.GetComponentInChildren<LODGroup>();var levels=group.GetLODs();
            if(levels.Length!=4)throw new Exception("Expected four house LODs");
            var property=root.GetComponent<GeneratedProperty>();var modules=root.GetComponent<HouseExteriorModuleSet>();
            if(!property || !modules || !modules.IsConfigured || !property.DeliveryPoint || !property.RoadConnection || !property.VisualRoot)throw new Exception("Gameplay or access references missing");
            long previous=long.MaxValue;
            for(int i=0;i<4;i++)
            {
                long count=0;
                foreach(var r in levels[i].renderers)
                {
                    if(!r || r.sharedMaterials.Any(m=>!m || !m.shader))throw new Exception("Missing LOD renderer/material");
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;if(!mesh || mesh.vertexCount==0)throw new Exception("Missing LOD mesh");
                    count+=mesh.triangles.LongLength/3;
                    if(i==0 && (r.bounds.size.x<18 || r.bounds.size.x>25 || r.bounds.size.y<7 || r.bounds.size.y>11))
                        throw new Exception("Imported house dimensions do not match the existing prefab: "+r.bounds.size);
                }
                if(count<=0 || count>=previous || count>budgets[i])throw new Exception("Invalid LOD reduction/budget");previous=count;
            }
            File.WriteAllText("Logs/House02ConceptValidation.txt","PASS: saved prefab, all four authored LODs and all materials resolve; strictly decreasing geometry within budgets; existing delivery, road and access template references resolve. Prefab photos captured from the saved asset using region lighting plus a studio fill.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
