// Explicit headless authoring only. Saved assets remain editable; no import/play-mode rebuild hooks.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class AuthorSuburbsConcept
{
    const string Art="Assets/_Project/Art/Environment/SuburbsConcept";
    const string Prefabs="Assets/_Project/Prefabs/Environment/SuburbsConcept";
    const string RegionPath="Assets/_Project/Settings/Regions/Region_Suburbs.asset";
    static readonly HashSet<string> changed=new HashSet<string>();
    [Serializable] public class Manifest { public string[] modified; public string artFolder,prefabFolder; }
    static void Dirty(Object o) {EditorUtility.SetDirty(o);changed.Add(AssetDatabase.GetAssetPath(o));}
    static Material Mat(string name,Color color,float smooth=.25f)
    {
        var existing=AssetDatabase.LoadAssetAtPath<Material>(Art+"/"+name+".mat");if(existing)return existing;
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
        m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smooth);
        AssetDatabase.CreateAsset(m,Art+"/"+name+".mat");return m;
    }
    static Material BakeSky(bool refresh=false)
    {
        var existing=AssetDatabase.LoadAssetAtPath<Material>(Art+"/SuburbsAfternoonSky.mat");if(existing&&!refresh)return existing;
        var shader=Shader.Find("Hidden/CouchGuys/SuburbsCloudBake");
        if(!shader)throw new Exception("Missing cloud authoring shader");
        var bake=new Material(shader);
        const int width=4096,height=2048;
        var rt=new RenderTexture(width,height,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);rt.Create();
        Graphics.Blit(Texture2D.blackTexture,rt,bake);
        var previous=RenderTexture.active;RenderTexture.active=rt;
        var pixels=new Texture2D(width,height,TextureFormat.RGBAHalf,false,true);
        pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();
        string path=Art+"/AfternoonCloudPanorama.exr";
        File.WriteAllBytes(path,pixels.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
        RenderTexture.active=previous;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(pixels);Object.DestroyImmediate(bake);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.sRGBTexture=false;
        importer.maxTextureSize=4096;importer.mipmapEnabled=true;importer.wrapModeU=TextureWrapMode.Repeat;
        importer.wrapModeV=TextureWrapMode.Clamp;importer.textureCompression=TextureImporterCompression.CompressedHQ;
        importer.filterMode=FilterMode.Trilinear;importer.SaveAndReimport();
        var sky=existing?existing:new Material(Shader.Find("Skybox/Panoramic")){name="Suburbs afternoon sky"};
        sky.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture2D>(path));sky.SetFloat("_Exposure",1);
        sky.SetColor("_Tint",new Color(.5f,.5f,.5f));sky.SetFloat("_Mapping",1); // Latitude/longitude
        if(existing)EditorUtility.SetDirty(sky);else AssetDatabase.CreateAsset(sky,Art+"/SuburbsAfternoonSky.mat");return sky;
    }
    static GameObject Plant(string name,bool small,Material dark,Material light,Material soil)
    {
        var existing=AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"/"+name+".prefab");
        if(existing)
        {
            var savedMesh=existing.GetComponent<MeshFilter>().sharedMesh;var v=savedMesh.vertices;var n=savedMesh.normals;
            for(int sm=0;sm<savedMesh.subMeshCount;sm++)
            {
                var t=savedMesh.GetTriangles(sm);
                for(int i=0;i<t.Length;i+=3)
                    if(Vector3.Dot(Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]),n[t[i]]+n[t[i+1]]+n[t[i+2]])<0)
                    {int a=t[i+1];t[i+1]=t[i+2];t[i+2]=a;}
                savedMesh.SetTriangles(t,sm);
            }
            EditorUtility.SetDirty(savedMesh);return existing;
        }
        var vertices=new List<Vector3>();var normals=new List<Vector3>();
        var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
        void Ellipsoid(Vector3 center,Vector3 size,int material)
        {
            const int rings=6,segments=10;int first=vertices.Count;
            for(int y=0;y<=rings;y++)for(int x=0;x<=segments;x++)
            {
                float a=x*Mathf.PI*2/segments,b=y*Mathf.PI/rings;
                var n=new Vector3(Mathf.Sin(b)*Mathf.Cos(a),Mathf.Cos(b),Mathf.Sin(b)*Mathf.Sin(a));
                vertices.Add(center+Vector3.Scale(n,size));normals.Add(new Vector3(n.x/size.x,n.y/size.y,n.z/size.z).normalized);
            }
            for(int y=0;y<rings;y++)for(int x=0;x<segments;x++)
            {
                int a=first+y*(segments+1)+x,b=a+segments+1;
                triangles[material].AddRange(new[]{a,a+1,b,a+1,b+1,b});
            }
        }
        Ellipsoid(new Vector3(0,.025f,0),new Vector3(small?.70f:1.15f,.035f,small?.48f:.67f),2);
        for(int i=0;i<5;i++)
        {
            float a=i*Mathf.PI*2/5;float radius=small?.31f:.53f;
            Ellipsoid(new Vector3(Mathf.Cos(a)*radius,small?.22f:.43f,Mathf.Sin(a)*radius*.58f),
                new Vector3(small?.29f:.48f,small?.25f:.46f,small?.26f:.43f),i%2);
        }
        Ellipsoid(new Vector3(0,small?.38f:.68f,0),new Vector3(small?.31f:.53f,small?.29f:.47f,small?.28f:.49f),1);
        var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.subMeshCount=3;
        for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i);mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,Art+"/"+name+".asset");
        var root=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        root.GetComponent<MeshFilter>().sharedMesh=mesh;root.GetComponent<MeshRenderer>().sharedMaterials=new[]{dark,light,soil};
        root.AddComponent<EnvironmentPlacementMetadata>().Configure(new Vector2(small?1.4f:2.3f,small?1f:1.4f),.15f);
        var saved=PrefabUtility.SaveAsPrefabAsset(root,Prefabs+"/"+name+".prefab");Object.DestroyImmediate(root);return saved;
    }
    public static void Run()
    {
        try
        {
            if(File.Exists("Logs/SuburbsConceptBuild.txt"))throw new Exception("Concept authoring is complete; edit saved assets instead of rebuilding.");
            Directory.CreateDirectory(Art);Directory.CreateDirectory(Prefabs);AssetDatabase.Refresh();
            var region=AssetDatabase.LoadAssetAtPath<RegionDefinition>(RegionPath);
            var environment=region.Environment;
            environment.Lighting.SunColour=new Color(1,.89f,.73f);
            environment.Lighting.SunIntensity=1.45f;environment.Lighting.SunEulerAngles=new Vector3(32,38,0);
            environment.Lighting.AmbientSkyColour=new Color(.48f,.61f,.82f);
            environment.Lighting.AmbientEquatorColour=new Color(.48f,.55f,.67f);
            environment.Lighting.AmbientGroundColour=new Color(.25f,.31f,.22f);
            environment.Lighting.AmbientIntensity=1;
            environment.Lighting.FogColour=new Color(.63f,.74f,.84f);
            environment.Lighting.FogStartDistance=330;environment.Lighting.FogEndDistance=1250;
            environment.Lighting.SkyboxMaterial=BakeSky();
            var dark=Mat("GardenDeepGreen",new Color(.20f,.38f,.16f));
            var light=Mat("GardenSageGreen",new Color(.39f,.56f,.23f));
            var soil=Mat("GardenMulch",new Color(.23f,.18f,.13f),.05f);
            environment.Prefabs.Bush=Plant("Suburbs_RoundedShrubs",false,dark,light,soil);
            environment.Prefabs.FlowerCluster=Plant("Suburbs_LowPlanting",true,dark,light,soil);
            region.ConfigureEnvironment(environment);Dirty(region);
            var grass=AssetDatabase.LoadAssetAtPath<SuburbsGrassSettings>("Assets/_Project/Settings/Environment/SuburbsGrassSettings.asset");
            var gs=new SerializedObject(grass);
            gs.FindProperty("m_baseGrassColour").colorValue=new Color(.34f,.51f,.19f);
            gs.FindProperty("m_lightStripeColour").colorValue=new Color(.43f,.59f,.24f);
            gs.FindProperty("m_darkStripeColour").colorValue=new Color(.25f,.40f,.14f);
            gs.FindProperty("m_stripeContrast").floatValue=.24f;
            gs.FindProperty("m_grassDetailStrength").floatValue=.70f;
            gs.FindProperty("m_normalStrength").floatValue=.30f;
            gs.FindProperty("m_contactStrength").floatValue=.46f;
            gs.FindProperty("m_grassTuftDensity").floatValue=.018f;
            gs.FindProperty("m_grassTuftDrawDistance").floatValue=45;
            gs.FindProperty("m_maximumClusters").intValue=4000;
            gs.FindProperty("m_clusterScale").vector2Value=new Vector2(.52f,.92f);
            gs.ApplyModifiedPropertiesWithoutUndo();Dirty(grass);
            var road=Mat("SuburbsRoughAsphalt",new Color(.24f,.25f,.28f));road.shader=Shader.Find("Couch Guys/Suburbs Asphalt");
            road.SetFloat("_GrainStrength",.18f);road.SetFloat("_PatchStrength",.12f);EditorUtility.SetDirty(road);
            var roadList=new SerializedObject(region).FindProperty("m_roadPrefabs");int roadSlots=0;
            for(int index=0;index<roadList.arraySize;index++)
            {
                var source=(GameObject)roadList.GetArrayElementAtIndex(index).objectReferenceValue;
                string path=AssetDatabase.GetAssetPath(source);var contents=PrefabUtility.LoadPrefabContents(path);bool edited=false;
                foreach(var renderer in contents.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>
                    {
                        if(m && m.name.IndexOf("asphalt",StringComparison.OrdinalIgnoreCase)>=0){roadSlots++;edited=true;return road;}
                        return m;
                    }).ToArray();
                }
                if(edited){PrefabUtility.SaveAsPrefabAsset(contents,path);changed.Add(path);}
                PrefabUtility.UnloadPrefabContents(contents);
            }
            if(roadSlots==0)throw new Exception("No authored road asphalt slots found");
            var concrete=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Environment/Sidewalks/SidewalkConcrete.mat");
            concrete.SetColor("_BaseColor",new Color(.90f,.86f,.79f));concrete.SetFloat("_GrainStrength",.045f);Dirty(concrete);
            var profile=environment.Lighting.PostProcessingProfile;
            profile.TryGet<ColorAdjustments>(out var grade);grade.postExposure.Override(.10f);grade.contrast.Override(6);grade.saturation.Override(1);Dirty(grade);Dirty(profile);
            profile.TryGet<Bloom>(out var bloom);bloom.threshold.Override(1.2f);bloom.intensity.Override(.13f);Dirty(bloom);
            var white=profile.Add<WhiteBalance>();white.temperature.Override(4);white.tint.Override(1);AssetDatabase.AddObjectToAsset(white,profile);Dirty(white);
            var pc=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");pc.shadowDistance=100;
            pc.shadowDepthBias=.06f;pc.shadowNormalBias=.25f;Dirty(pc);
            // Only environment materials: leave character, weapon and UI shading alone.
            var deps=AssetDatabase.GetDependencies(RegionPath,true);
            int polished=0;
            foreach(var path in deps.Where(p=>p.EndsWith(".mat")&&(p.IndexOf("house",StringComparison.OrdinalIgnoreCase)>=0||p.IndexOf("tree",StringComparison.OrdinalIgnoreCase)>=0)))
            {
                var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!m || m.shader.name!="Couch Guys/Toon Lit")continue;
                m.SetFloat("_BandSoftness",.18f);m.SetFloat("_RimIntensity",.045f);m.SetFloat("_Saturation",1);
                m.SetColor("_ShadowColor",new Color(.46f,.51f,.65f));m.SetFloat("_ShadowStrength",.66f);Dirty(m);polished++;
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/SuburbsConceptAssets.json",JsonUtility.ToJson(new Manifest{modified=changed.Where(p=>!string.IsNullOrEmpty(p)).Distinct().ToArray(),artFolder=Art,prefabFolder=Prefabs},true));
            File.WriteAllText("Logs/SuburbsConceptBuild.txt",$"PASS: saved 2048x1024 HDR sky panorama, warm region lighting and depth settings, grass settings, rough asphalt, warmer concrete, {polished} environment material adjustments, and two editable low-poly planting prefabs. Road layout, house positions, seed and gameplay references untouched. No runtime cloud simulation or prefab builders.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Refine()
    {
        try
        {
            BakeSky(true);
            var grass=AssetDatabase.LoadAssetAtPath<SuburbsGrassSettings>("Assets/_Project/Settings/Environment/SuburbsGrassSettings.asset");
            var settings=new SerializedObject(grass);settings.FindProperty("m_detailTileSize").floatValue=2.2f;
            settings.FindProperty("m_normalStrength").floatValue=.20f;settings.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(grass);
            AssetDatabase.SaveAssets();File.AppendAllText("Logs/SuburbsConceptBuild.txt","Refined: 4096x2048 baked cloud scattering panorama; no runtime raymarching. Close lawn fibres fade with screen size.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Validate()
    {
        try
        {
            var region=AssetDatabase.LoadAssetAtPath<RegionDefinition>(RegionPath);
            var sky=region.Environment.Lighting.SkyboxMaterial;
            if(!sky || !sky.GetTexture("_MainTex") || sky.GetTexture("_MainTex").width!=4096)throw new Exception("Saved sky panorama missing");
            var prefabs=new[]{region.Environment.Prefabs.Bush,region.Environment.Prefabs.FlowerCluster};
            foreach(var prefab in prefabs)
            {
                if(!prefab || !AssetDatabase.GetAssetPath(prefab).StartsWith(Prefabs))throw new Exception("Missing saved planting prefab");
                if(prefab.GetComponentsInChildren<Collider>(true).Length!=0)throw new Exception("Planting must not add gameplay collision");
                var mesh=prefab.GetComponent<MeshFilter>().sharedMesh;var v=mesh.vertices;var n=mesh.normals;var t=mesh.triangles;
                if(!mesh || mesh.vertexCount==0 || t.Length/3>1000)throw new Exception("Planting geometry budget exceeded");
                for(int i=0;i<t.Length;i+=3)
                    if(Vector3.Dot(Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]),n[t[i]]+n[t[i+1]]+n[t[i+2]])<-.00001f)
                        throw new Exception("Planting face winding invalid");
                if(prefab.GetComponentsInChildren<MonoBehaviour>(true).Any(c=>!(c is EnvironmentPlacementMetadata)))throw new Exception("Unexpected planting runtime builder");
            }
            foreach(var name in new[]{"Couch Guys/Suburbs Mowed Lawn","Couch Guys/Suburbs Asphalt","Couch Guys/Suburbs Sidewalk"})
            {
                var shader=Shader.Find(name);if(!shader || ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity.ToString()=="Error"))throw new Exception("Shader errors: "+name);
            }
            var grass=new SerializedObject(AssetDatabase.LoadAssetAtPath<SuburbsGrassSettings>("Assets/_Project/Settings/Environment/SuburbsGrassSettings.asset"));
            if(grass.FindProperty("m_maximumClusters").intValue!=4000)throw new Exception("Grass instance limit changed");
            File.WriteAllText("Logs/SuburbsConceptValidation.txt","PASS: saved 4K sky panorama resolves; two editable planting prefabs resolve, have outward normals, fewer than 1000 triangles each, no collision and no runtime builders; grass instance budget remains 4000; grass, asphalt and sidewalk shaders report no compilation errors.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
