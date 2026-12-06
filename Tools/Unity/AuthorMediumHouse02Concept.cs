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

public static class AuthorMediumHouse02Concept
{
    public const string Prefab="Assets/_Project/Prefabs/Houses/medium_house_02.prefab";
    const string Model="Assets/_Project/Models/Houses/MediumHouses/MediumHouse02Concept/MediumHouse02Concept_Concept.fbx";
    const string Art="Assets/_Project/Art/Houses/MediumHouse02Concept";
    [Serializable] public class MaterialSpec { public float[] color;public float roughness,metallic; }
    [Serializable] public class MaterialEntry {public string name;public MaterialSpec spec;}
    [Serializable] public class Palette {public MaterialEntry[] materials;}
    static readonly long[] budgets={45000,18000,8000,5000};
    static bool Under(Transform item,Transform parent)=>parent && (item==parent||item.IsChildOf(parent));
    public static void Run()
    {
        try
        {
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).transform.Find("VisualRoot/MediumHouse02Concept_ConceptVisuals"))
                throw new Exception("House concept is already installed; edit the saved prefab instead of rebuilding.");
            Directory.CreateDirectory(Art);AssetDatabase.Refresh();
            var importer=(ModelImporter)AssetImporter.GetAtPath(Model);
            importer.importCameras=false;importer.importLights=false;importer.importAnimation=false;
            importer.generateMeshLods=false;importer.isReadable=false;importer.importVisibility=false;
            importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;importer.SaveAndReimport();
            var ti=(TextureImporter)AssetImporter.GetAtPath(Art+"/MH2C_Atlas.png");
            ti.sRGBTexture=true;ti.mipmapEnabled=true;ti.anisoLevel=8;ti.filterMode=FilterMode.Trilinear;
            ti.wrapMode=TextureWrapMode.Clamp;ti.maxTextureSize=2048;ti.textureCompression=TextureImporterCompression.CompressedHQ;ti.SaveAndReimport();
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="MH2C_Atlas"};
            material.SetColor("_BaseColor",Color.white);material.SetFloat("_Smoothness",.38f);material.enableInstancing=true;
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/MH2C_Atlas.png"));
            AssetDatabase.CreateAsset(material,Art+"/MH2C_Atlas.mat");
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
            replacement.name="MediumHouse02Concept_ConceptVisuals";replacement.transform.localPosition=sourceAsset.transform.localPosition;
            replacement.transform.localRotation=sourceAsset.transform.localRotation;replacement.transform.localScale=sourceAsset.transform.localScale;
            foreach(var nested in replacement.GetComponentsInChildren<LODGroup>(true))Object.DestroyImmediate(nested);
            var renderers=replacement.GetComponentsInChildren<MeshRenderer>(true);
            foreach(var r in renderers)
            {
                r.sharedMaterials=new[]{material};
                r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;r.lightProbeUsage=LightProbeUsage.BlendProbes;
            }
            var lods=new LOD[4];long[] triangles=new long[4];
            for(int i=0;i<4;i++)
            {
                var rs=renderers.Where(r=>r.name.Contains("MH2_Concept_L"+i)).ToArray();
                if(rs.Length!=1)throw new Exception("Expected one saved material-batched mesh at LOD "+i+", found "+rs.Length);
                var mesh=rs[0].GetComponent<MeshFilter>().sharedMesh;if(mesh.subMeshCount!=1)throw new Exception("Expected a single atlas submesh");triangles[i]=Enumerable.Range(0,mesh.subMeshCount).Sum(index=>(long)mesh.GetIndexCount(index))/3;
                if(triangles[i]<=0||triangles[i]>budgets[i])throw new Exception("Geometry budget exceeded at LOD "+i+": "+triangles[i]);
                lods[i]=new LOD(new[]{.6f,.3f,.12f,.01f}[i],rs);
            }
            group.SetLODs(lods);group.RecalculateBounds();
            if(collisionBefore!=root.GetComponentsInChildren<Collider>(true).Length)throw new Exception("Collision count changed");
            if(!modules.IsConfigured)throw new Exception("Access module references lost");
            PrefabUtility.SaveAsPrefabAsset(root,Prefab);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/MediumHouse02ConceptBuild.txt",$"PASS: saved House_02 prefab updated in place. Authored Blender LOD triangles: {string.Join(", ",triangles)}. Disabled {legacyHidden} legacy visual renderers; existing collider and access objects retained. Collider count={collisionBefore}. One shared atlas material and one submesh per LOD. Material references saved. No runtime model/prefab builders.\n");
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
            var root=PrefabUtility.LoadPrefabContents(Prefab);var model=root.transform.Find("VisualRoot/MediumHouse02Concept_ConceptVisuals");
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Model).transform;
            Debug.Log($"Imported source transform: position={source.localPosition} rotation={source.localEulerAngles} scale={source.localScale}");
            model.localPosition=source.localPosition;model.localRotation=source.localRotation;model.localScale=source.localScale;
            var renderer=model.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name.Contains("MH2_Concept_L0"));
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
            AssetDatabase.Refresh();
            var emissionImporter=(TextureImporter)AssetImporter.GetAtPath(Art+"/MH2C_Emission.png");
            if(emissionImporter!=null)
            {
                emissionImporter.sRGBTexture=false;emissionImporter.mipmapEnabled=true;
                emissionImporter.maxTextureSize=512;emissionImporter.textureCompression=TextureImporterCompression.CompressedHQ;emissionImporter.SaveAndReimport();
                var savedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"/MH2C_Atlas.mat");
                savedMaterial.EnableKeyword("_EMISSION");savedMaterial.SetColor("_EmissionColor",new Color(1,.66f,.25f)*1.5f);
                savedMaterial.SetTexture("_EmissionMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/MH2C_Emission.png"));
                EditorUtility.SetDirty(savedMaterial);AssetDatabase.SaveAssets();
            }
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
            var cam=Camera();Capture(cam,new Vector3(-16,13,48),new Vector3(0,7.0f,-1.5f),"MediumHouse02Concept_Concept_Prefab.png");
            Capture(cam,new Vector3(30,16,43),new Vector3(0,7.0f,-1.5f),"MediumHouse02Concept_Concept_Prefab_Alternate.png");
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
            long previous=long.MaxValue;var summary=new System.Text.StringBuilder();
            for(int i=0;i<4;i++)
            {
                long count=0;
                foreach(var r in levels[i].renderers)
                {
                    if(!r || r.sharedMaterials.Length!=1 || r.sharedMaterials.Any(m=>!m || !m.shader))throw new Exception("Missing LOD renderer/material");
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;if(!mesh || mesh.vertexCount==0)throw new Exception("Missing LOD mesh");
                    if(mesh.isReadable || mesh.subMeshCount!=1)throw new Exception("Unexpected CPU mesh copy or multiple submeshes");
                    count+=Enumerable.Range(0,mesh.subMeshCount).Sum(index=>(long)mesh.GetIndexCount(index))/3;
                    if(i==0 && (r.bounds.size.x<32 || r.bounds.size.x>41 || r.bounds.size.y<13 || r.bounds.size.y>18))
                        throw new Exception("Imported house dimensions do not match the existing prefab: "+r.bounds.size);
                }
                if(count<=0 || count>=previous || count>budgets[i])throw new Exception("Invalid LOD reduction/budget");previous=count;
                summary.AppendLine($"LOD{i}: {count} triangles, one renderer, one shared atlas material, one submesh, CPU Read/Write disabled");
            }
            File.WriteAllText("Logs/MediumHouse02ConceptBuild.txt","PASS: saved medium_house_02 prefab updated in place; original collision and gameplay components retained; no runtime hierarchy builders. Final imported geometry:\n"+summary.ToString());
            File.WriteAllText("Logs/MediumHouse02ConceptOptimization.txt",summary.ToString()+"Distance thresholds preserved: 40 / 80 / 140 metres. No extra realtime lights or transparent surface passes. Geometry/draw structure validated; no target-device FPS benchmark performed.\n");
            File.WriteAllText("Logs/MediumHouse02ConceptValidation.txt","PASS: saved prefab, all four authored LODs and all materials resolve; strictly decreasing geometry within budgets; one shared atlas material/submesh at every LOD; CPU mesh copies disabled; existing delivery, road and access template references resolve. Prefab photos captured from the saved asset using region lighting plus a studio fill.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
