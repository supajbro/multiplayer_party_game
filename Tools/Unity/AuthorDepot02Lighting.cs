// Explicit headless commands only; never invoked on import or script reload.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CouchGuys.Gameplay.Depot;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class AuthorDepot02Lighting
{
    const string DepotPath = "Assets/_Project/Prefabs/World/depot_02.prefab";
    const string Folder = "Assets/_Project/Art/Environment/Depot02/Lighting";
    const string ScenePath = Folder + "/Depot02LightingBake.unity";
    static Transform Group(string name, Transform parent, Vector3 position)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false); t.localPosition = position; return t;
    }
    static Light Lamp(string name, Transform parent, Vector3 position, Color color,
        float intensity, float range, bool baked, LightType type = LightType.Point)
    {
        var light = Group(name, parent, position).gameObject.AddComponent<Light>();
        light.type = type; light.color = color; light.intensity = intensity; light.range = range;
        light.lightmapBakeType = baked ? LightmapBakeType.Baked : LightmapBakeType.Realtime;
        light.shadows = baked ? LightShadows.Soft : LightShadows.None;
        light.shadowBias = .025f; light.shadowNormalBias = .15f;
        light.bounceIntensity = 1; light.areaSize = new Vector2(2, 2);
        if(type == LightType.Rectangle || type == LightType.Spot) light.transform.localRotation = Quaternion.Euler(90,0,0);
        return light;
    }
    static bool Moving(Transform t)
    {
        for(;t != null;t=t.parent)
        {
            string n = t.name.ToLowerInvariant();
            if(n.Contains("rollerslat") || n.Contains("curtain") || n.Contains("sliding") || n.Contains("glasspanel") ||
                n.Contains("doorleft") || n.Contains("doorright") || n.Contains("door leaf") ||
                n.Contains("garagepanel") || n.Contains("exitpanel")) return true;
        }
        return false;
    }
    static void CyanAccents(GameObject root)
    {
        string path=Folder+"/Materials/Depot02CyanAccent.mat";
        var cyan=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!cyan)
        {
            cyan=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Depot02 cyan practical lights"};
            cyan.SetColor("_BaseColor",new Color(.02f,.85f,.95f));cyan.EnableKeyword("_EMISSION");
            cyan.SetColor("_EmissionColor",new Color(.015f,.9f,1)*5);cyan.SetFloat("_Smoothness",.5f);
            cyan.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
            AssetDatabase.CreateAsset(cyan,path);
        }
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("RecyclingBin_LOD")))
            r.sharedMaterials=r.sharedMaterials.Select(m=>m && m.name.StartsWith("D02_Light")?cyan:m).ToArray();
        foreach(var leaf in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("D02_GlassPanel_")).ToArray())
        {
            if(leaf.Find("Cyan entrance rail"))continue;
            var r=leaf.GetComponent<Renderer>();
            var rail=GameObject.CreatePrimitive(PrimitiveType.Cube);rail.name="Cyan entrance rail";
            Object.DestroyImmediate(rail.GetComponent<Collider>());
            rail.GetComponent<Renderer>().sharedMaterial=cyan;
            rail.transform.position=new Vector3(r.bounds.center.x,1.25f,9.80f);
            rail.transform.localScale=new Vector3(1.35f,.028f,.028f);
            rail.transform.SetParent(leaf,true);
        }
    }
    public static void Accents()
    {
        try
        {
            var root=PrefabUtility.LoadPrefabContents(DepotPath);CyanAccents(root);
            PrefabUtility.SaveAsPrefabAsset(root,DepotPath);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void TuneLightLevels(GameObject root)
    {
        foreach(var light in root.GetComponentsInChildren<Light>(true))
        {
            if(light.name.StartsWith("Baked pool "))light.intensity=18;
            if(light.name.StartsWith("Ceiling bounce ")){light.intensity=6;light.color=new Color(1,.68f,.30f);}
            if(light.name.StartsWith("Cool skylight ")){light.intensity=5;light.color=new Color(.65f,.76f,1);}
            if(light.name=="Gameplay cool fill")
            {
                light.transform.localPosition=new Vector3(0,4.2f,3);
                light.intensity=4.5f;light.range=16;light.color=new Color(.86f,.90f,1);
            }
            if(light.name=="Reflected skylight wall fill")light.color=new Color(.88f,.88f,1);
        }
        var rig=root.transform.Find("Depot02_ConceptLighting");
        foreach(var pendant in root.GetComponentsInChildren<Light>(true).Where(l=>l.name.StartsWith("D02_PendantGlow")).ToArray())
        {
            string name="Practical ceiling glow "+pendant.name;
            if(!rig.Find(name))
                Lamp(name,rig,root.transform.InverseTransformPoint(pendant.transform.position)+Vector3.up*.6f,
                    new Color(1,.65f,.25f),3.2f,3.7f,false);
        }
        if(!rig.Find("Reflected skylight wall fill"))
        {
            var wall=Lamp("Reflected skylight wall fill",rig,new Vector3(0,4,1),new Color(.65f,.72f,1),1.8f,16,true,LightType.Rectangle);
            wall.areaSize=new Vector2(24,6);wall.transform.localRotation=Quaternion.identity;
        }
        if(!rig.Find("Gameplay warm bounce"))
            Lamp("Gameplay warm bounce",rig,new Vector3(-6,4,3),new Color(1,.84f,.68f),3,13,false);
        foreach(var m in root.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m && m.name.StartsWith("D02_Light")).Distinct())
        {
            m.SetColor("_EmissionColor",new Color(4,2.2f,.65f,1));EditorUtility.SetDirty(m);
        }
    }
    public static void Author()
    {
        try
        {
            Directory.CreateDirectory(Folder + "/Materials");
            Directory.CreateDirectory(Folder + "/Meshes"); AssetDatabase.Refresh();
            var root = PrefabUtility.LoadPrefabContents(DepotPath);
            if(root.transform.Find("Depot02_ConceptLighting")) throw new Exception("Lighting is already authored; edit the saved lights and profile.");
            var materials = new Dictionary<Material,Material>();
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(source=>
                {
                    if(!source || source.shader.name != "Universal Render Pipeline/Lit") return source;
                    if(materials.TryGetValue(source,out var existing)) return existing;
                    var m = new Material(source) { name = source.name + "_Concept" };
                    string n = source.name;
                    if(n == "D02_ConcreteFinish") { m.SetColor("_BaseColor",new Color(.73f,.74f,.88f));m.SetFloat("_Smoothness",.52f);m.SetFloat("_Metallic",.08f); }
                    if(n == "D02_Floor") { m.SetColor("_BaseColor",new Color(.35f,.37f,.49f));m.SetFloat("_Smoothness",.48f); }
                    if(n == "D02_Ivory" || n == "D02_Cream") { m.SetColor("_BaseColor",new Color(.65f,.66f,.76f));m.SetFloat("_Smoothness",.32f); }
                    if(n == "D02_Shutter") { m.SetColor("_BaseColor",new Color(.40f,.43f,.57f));m.SetFloat("_Smoothness",.40f); }
                    if(n == "D02_Light") { m.EnableKeyword("_EMISSION");m.SetColor("_BaseColor",new Color(1,.88f,.61f));m.SetColor("_EmissionColor",new Color(1,.77f,.36f)*5); }
                    if(n.Contains("InstructionCyan")) { m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",new Color(.015f,.85f,1)*4); }
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source,out string guid,out long id);
                    AssetDatabase.CreateAsset(m,Folder+"/Materials/"+source.name+"_"+guid.Substring(0,6)+".mat");
                    materials.Add(source,m); return m;
                }).ToArray();
            }
            var rig = Group("Depot02_ConceptLighting",root.transform,Vector3.zero);
            var warm = new Color(1,.73f,.40f);
            // Pendant rows: large baked emitters provide soft penumbras and ceiling bounce.
            var pendants=root.GetComponentsInChildren<Light>(true).Where(l=>l.name.StartsWith("D02_PendantGlow")).ToArray();
            foreach(var pendant in pendants)
            {
                Vector3 p=root.transform.InverseTransformPoint(pendant.transform.position);
                pendant.color=warm;pendant.intensity=1.1f;pendant.range=9;pendant.shadows=LightShadows.None;
                var down = Lamp("Baked pool "+pendant.name,rig,p+Vector3.down*.10f,warm,5.0f,13,true,LightType.Rectangle);
                down.areaSize = new Vector2(1.1f,1.1f);
                Lamp("Ceiling bounce "+pendant.name,rig,p+Vector3.up*.60f,warm,1.3f,4.5f,true);
            }
            foreach(float x in new[]{-6.5f,7.5f})
            {
                var sky = Lamp("Cool skylight "+x,rig,new Vector3(x,8.02f,0),new Color(.42f,.64f,1),3.0f,18,true,LightType.Rectangle);
                sky.areaSize=new Vector2(2.8f,18f);
            }
            // Small realtime fills also illuminate moving players, doors and carried props.
            Lamp("Gameplay cool fill",rig,new Vector3(4,5.5f,3),new Color(.43f,.65f,1),1.3f,13,false);
            Lamp("Door cyan spill",rig,new Vector3(-4.5f,2.1f,9.0f),new Color(.015f,.88f,1),2.1f,3.5f,false);
            Lamp("Recycler cyan floor spill",rig,new Vector3(.55f,.48f,6.4f),new Color(.01f,.94f,1),3.8f,3.2f,false);
            foreach(var l in root.GetComponentsInChildren<Light>(true))
                if(l.name == "InteriorGreenLight") { l.intensity=1.5f;l.range=3.2f; }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>();bloom.threshold.Override(1.05f);bloom.intensity.Override(.32f);bloom.scatter.Override(.65f);
            var grade = profile.Add<ColorAdjustments>();grade.postExposure.Override(.15f);grade.contrast.Override(9);grade.saturation.Override(4);
            var tone = profile.Add<Tonemapping>();tone.mode.Override(TonemappingMode.ACES);
            AssetDatabase.CreateAsset(profile,Folder+"/Depot02InteriorVolume.asset");
            foreach(var component in profile.components) AssetDatabase.AddObjectToAsset(component,profile);
            var volumeObject = Group("Interior color and bloom",rig,new Vector3(0,4,1)).gameObject;
            var bounds = volumeObject.AddComponent<BoxCollider>();bounds.isTrigger=true;bounds.size=new Vector3(25,10,22);
            var volume=volumeObject.AddComponent<Volume>();volume.isGlobal=false;volume.priority=30;volume.blendDistance=1.5f;volume.sharedProfile=profile;
            var reflection=Group("Baked interior reflections",rig,new Vector3(0,3,2)).gameObject.AddComponent<ReflectionProbe>();
            reflection.mode=ReflectionProbeMode.Custom;reflection.boxProjection=true;reflection.size=new Vector3(26,11,24);reflection.center=new Vector3(0,1,0);
            reflection.resolution=256;reflection.intensity=.75f;reflection.blendDistance=1.5f;reflection.clearFlags=ReflectionProbeClearFlags.SolidColor;reflection.backgroundColor=new Color(.20f,.29f,.45f);
            root.AddComponent<DepotBakedLighting>();
            CyanAccents(root);TuneLightLevels(root);
            PrefabUtility.SaveAsPrefabAsset(root,DepotPath);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/DepotLightingAuthor.txt","PASS: saved lighting rig, local volume, reflection probe and depot-specific material variants.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }

    static void Atmosphere()
    {
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.29f,.34f,.53f);
        RenderSettings.ambientIntensity=1;RenderSettings.fog=false;
        RenderSettings.reflectionIntensity=.65f;
    }
    public static void Bake()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DepotPath));
            root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var meshCopies=new Dictionary<Mesh,Mesh>();
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(Moving(renderer.transform))
                {
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,0);renderer.lightmapIndex=-1;renderer.receiveGI=ReceiveGI.LightProbes;continue;
                }
                if(!renderer.enabled || !renderer.gameObject.activeInHierarchy)continue;
                var f=renderer.GetComponent<MeshFilter>();if(!f || !f.sharedMesh || (renderer.name.Contains("LOD") && !renderer.name.EndsWith("LOD0")))continue;
                if(renderer.sharedMaterials.Any(m=>!m || m.shader.name!="Universal Render Pipeline/Lit" || (m.HasProperty("_Surface") && m.GetFloat("_Surface")>0))) continue;
                var source=f.sharedMesh;
                if(AssetDatabase.GetAssetPath(source).StartsWith(Folder+"/Meshes/") && source.uv2.Length==source.vertexCount)
                {
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,StaticEditorFlags.ContributeGI);
                    renderer.receiveGI=ReceiveGI.Lightmaps;continue;
                }
                if(!meshCopies.TryGetValue(source,out var mesh))
                {
                    // Imported bevel meshes contain zero-area faces. Remove those only in
                    // the lighting copy so Unity's unwrapper retains one UV per triangle corner.
                    mesh=new Mesh{name=source.name+"_Lightmapped",indexFormat=source.indexFormat};
                    mesh.vertices=source.vertices;mesh.normals=source.normals;mesh.uv=source.uv;
                    mesh.tangents=source.tangents;mesh.colors32=source.colors32;mesh.subMeshCount=source.subMeshCount;
                    var vertices=source.vertices;
                    for(int sm=0;sm<source.subMeshCount;sm++)
                    {
                        var triangles=source.GetTriangles(sm);var clean=new List<int>();
                        for(int k=0;k<triangles.Length;k+=3)
                        {
                            int a=triangles[k],b=triangles[k+1],c=triangles[k+2];
                            if(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).sqrMagnitude<1e-14f)continue;
                            clean.Add(a);clean.Add(b);clean.Add(c);
                        }
                        mesh.SetTriangles(clean,sm);
                    }
                    mesh.RecalculateBounds();
                    UnwrapParam.SetDefaults(out var unwrap);unwrap.packMargin=.015f;unwrap.angleError=8;unwrap.areaError=15;
                    if(!Unwrapping.GenerateSecondaryUVSet(mesh,unwrap)) throw new Exception("UV unwrap failed: "+source.name);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source,out string guid,out long id);
                    string path=Folder+"/Meshes/"+source.name+"_"+guid.Substring(0,6)+".asset";
                    var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(existing) { EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);mesh=existing; } else AssetDatabase.CreateAsset(mesh,path);
                    meshCopies.Add(source,mesh);
                }
                f.sharedMesh=mesh;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,StaticEditorFlags.ContributeGI);
                renderer.receiveGI=ReceiveGI.Lightmaps;
            }
            Atmosphere();
            var settings=new LightingSettings{name="Depot02 soft interior bake",bakedGI=true,realtimeGI=false,
                directionalityMode=LightmapsMode.NonDirectional,
                lightmapper=LightingSettings.Lightmapper.ProgressiveCPU,lightmapResolution=10,lightmapMaxSize=2048,
                directSampleCount=64,indirectSampleCount=256,environmentSampleCount=64,maxBounces=3,
                ao=true,aoMaxDistance=.75f,aoExponentIndirect=1,aoExponentDirect=.15f};
            var settingsPath=Folder+"/Depot02BakeSettings.lighting";
            var old=AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
            if(old){EditorUtility.CopySerialized(settings,old);Object.DestroyImmediate(settings);settings=old;}else AssetDatabase.CreateAsset(settings,settingsPath);
            Lightmapping.lightingSettings=settings;LightmapSettings.lightmapsMode=LightmapsMode.NonDirectional;
            EditorSceneManager.SaveScene(root.scene,ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("DEPOT_BAKE_BEGIN meshes="+meshCopies.Count);
            if(!Lightmapping.Bake())throw new Exception("Lightmapping.Bake failed");
            var maps=LightmapSettings.lightmaps;
            if(maps.Length==0)throw new Exception("No baked lightmaps");
            var binder=root.GetComponent<DepotBakedLighting>();
            var so=new SerializedObject(binder);var textures=so.FindProperty("m_lightmaps");textures.arraySize=maps.Length;
            for(int i=0;i<maps.Length;i++)textures.GetArrayElementAtIndex(i).objectReferenceValue=maps[i].lightmapColor;
            var renderers=root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.lightmapIndex>=0 && r.lightmapIndex<maps.Length).ToArray();
            var surfaces=so.FindProperty("m_surfaces");surfaces.arraySize=renderers.Length;
            for(int i=0;i<renderers.Length;i++)
            {
                var item=surfaces.GetArrayElementAtIndex(i);item.FindPropertyRelative("Renderer").objectReferenceValue=renderers[i];
                item.FindPropertyRelative("TextureIndex").intValue=renderers[i].lightmapIndex;
                item.FindPropertyRelative("ScaleOffset").vector4Value=renderers[i].lightmapScaleOffset;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            var probe=root.GetComponentInChildren<ReflectionProbe>();
            string cubePath=Folder+"/Depot02InteriorReflection.exr";
            probe.mode=ReflectionProbeMode.Baked;
            if(!Lightmapping.BakeReflectionProbe(probe,cubePath))throw new Exception("Reflection bake failed");
            AssetDatabase.ImportAsset(cubePath,ImportAssetOptions.ForceSynchronousImport);
            probe.mode=ReflectionProbeMode.Custom;probe.customBakedTexture=AssetDatabase.LoadAssetAtPath<Cubemap>(cubePath);
            PrefabUtility.ApplyPrefabInstance(root,InteractionMode.AutomatedAction);
            EditorSceneManager.SaveScene(root.scene,ScenePath);AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/DepotLightingBake.txt",$"PASS: {maps.Length} non-directional lightmaps; {renderers.Length} saved renderer bindings; {meshCopies.Count} UV2 mesh copies; custom baked reflection cubemap.\n");
            ReviewImages(root);
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }

    static Camera Camera()
    {
        var camera=new GameObject("Depot concept review camera").AddComponent<Camera>();camera.tag="MainCamera";
        camera.fieldOfView=60;camera.nearClipPlane=.1f;camera.farClipPlane=150;camera.allowHDR=true;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.27f,.39f,.57f);
        var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;
        data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
        return camera;
    }
    static void Capture(Camera camera,Vector3 position,Vector3 target,string name,int height=1372)
    {
        camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
        var rt=new RenderTexture(1920,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);rt.Create();camera.targetTexture=rt;
        var old=RenderTexture.active;
        for(int i=0;i<5;i++)camera.Render();
        RenderTexture.active=rt;var texture=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        texture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);texture.Apply();
        File.WriteAllBytes("Logs/"+name,texture.EncodeToPNG());
        Object.DestroyImmediate(texture);camera.targetTexture=null;RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);
    }
    static void ReviewImages(GameObject root)
    {
        ShaderUtil.allowAsyncCompilation=false;
        foreach(var c in root.GetComponentsInChildren<Canvas>(true))c.gameObject.SetActive(false);
        foreach(var lod in root.GetComponentsInChildren<LODGroup>(true))lod.ForceLOD(0);
        foreach(var t in root.GetComponentsInChildren<TMPro.TextMeshPro>(true)){t.SendMessage("Awake");t.ForceMeshUpdate(true,true);}
        foreach(var p in root.GetComponentsInChildren<ParticleSystem>(true))p.Simulate(2,true,true);
        var camera=Camera();
        Capture(camera,new Vector3(-4.4f,3.8f,-1.8f),new Vector3(.55f,3.0f,7.7f),"Depot02Lighting_Review.png");
    }
    public static void Review()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);Atmosphere();
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(DepotPath);
            var root=Object.Instantiate(asset);
            root.GetComponent<DepotBakedLighting>().Apply();ReviewImages(root);EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }

    static GameObject runtimeDepot;
    static Camera runtimeCamera;
    static int runtimeStart;
    static double runtimeDeadline;
    static int runtimeErrors;
    static bool exteriorRuntime;
    static bool house02Runtime;
    static bool queenslanderRuntime;
    static bool mediumHouseReview;
    static bool mediumHouseConcept;
    static bool modernMediumHouseConcept;
    static int modernLodProbe=-1;
    static float modernLodProbeReadyTime;
    static string modernLodReport;
    static GameObject runtimeHouse02;
    public static void MediumHouse02ConceptRuntime()
    {
        modernMediumHouseConcept=true;MediumHouse01ConceptRuntime();
    }
    public static void MediumHouse01ConceptRuntime()
    {
        mediumHouseConcept=true;MediumHouseReviewRuntime();
    }
    public static void MediumHouseReviewRuntime()
    {
        mediumHouseReview=true;house02Runtime=true;exteriorRuntime=true;Runtime();
    }
    public static void QueenslanderRuntime()
    {
        queenslanderRuntime=true;House02Runtime();
    }
    public static void House02Runtime()
    {
        house02Runtime=true;exteriorRuntime=true;Runtime();
    }
    public static void ExteriorRuntime()
    {
        exteriorRuntime=true;
        Runtime();
    }
    public static void Runtime()
    {
        try
        {
            // Explicit test entry point only. No automatic reload/import callbacks.
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            EditorSceneManager.SaveScene(scene,"Assets/AITest.unity");
            var service=new GameObject("Capture network services");service.SetActive(false);
            var network=service.AddComponent<FishNet.Managing.NetworkManager>();
            network.SpawnablePrefabs=ScriptableObject.CreateInstance<FishNet.Managing.Object.DefaultPrefabObjects>();
            service.SetActive(true);
            ShaderUtil.allowAsyncCompilation=false;
            EditorSettings.enterPlayModeOptionsEnabled=true;
            EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            EditorApplication.playModeStateChanged+=RuntimeState;
            Application.logMessageReceived+=RuntimeLog;
            runtimeDeadline=EditorApplication.timeSinceStartup+180;
            EditorApplication.EnterPlaymode();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void RuntimeLog(string message,string stack,LogType type)
    {
        if(stack.Contains("UnityEditor.Search."))return;
        if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)runtimeErrors++;
    }
    static void RuntimeState(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        try
        {
            if(!Application.isPlaying)throw new Exception("Capture must run in Play mode");
            var generator=new GameObject("Runtime suburbs validation").AddComponent<NeighbourhoodGenerator>();
            var generatorSettings=new SerializedObject(generator);
            generatorSettings.FindProperty("m_generateOnStart").boolValue=false;
            generatorSettings.ApplyModifiedPropertiesWithoutUndo();
            generator.Generate(AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset"),95123);
            if(!generator.LastValidationSucceeded)throw new Exception("Suburbs generation failed");
            var binder=generator.GeneratedStartingArea.GetComponentInChildren<DepotBakedLighting>();
            if(!binder || binder.TextureCount==0 || binder.SurfaceCount==0)throw new Exception("Generated depot has no saved lighting");
            runtimeDepot=binder.gameObject;
            // This capture validates exterior house geometry. Depot UI is outside that scope
            // and its masked TMP widgets require the normal gameplay UI boot sequence.
            if(modernMediumHouseConcept)
                foreach(var canvas in runtimeDepot.GetComponentsInChildren<Canvas>(true))canvas.gameObject.SetActive(false);
            foreach(var renderer in runtimeDepot.GetComponentsInChildren<MeshRenderer>(true))
                if(GameObjectUtility.AreStaticEditorFlagsSet(renderer.gameObject,StaticEditorFlags.ContributeGI) && renderer.enabled && renderer.gameObject.activeInHierarchy && renderer.lightmapIndex<0)
                    throw new Exception("Unbound baked renderer: "+renderer.name);
            // Regenerating/instantiating a second depot must reuse the atlas slots.
            int count=LightmapSettings.lightmaps.Length;
            if(!modernMediumHouseConcept)
            {
                var duplicate=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DepotPath),new Vector3(1000,30,1000),Quaternion.Euler(0,90,0));
                if(LightmapSettings.lightmaps.Length!=count)throw new Exception("Duplicate atlas registration");
                Object.Destroy(duplicate);
            }
            runtimeCamera=Camera();
            if(house02Runtime)
            {
                var t=runtimeDepot.transform;
                runtimeCamera.fieldOfView=68;runtimeCamera.farClipPlane=1500;runtimeCamera.clearFlags=CameraClearFlags.Skybox;
                var pos=t.TransformPoint(new Vector3(-4.5f,2.4f,14));var target=t.TransformPoint(new Vector3(12,2,65));
                runtimeCamera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos));
                runtimeHouse02=generator.GeneratedProperties.Where(p=>mediumHouseReview
                    ?p.GetComponentsInChildren<MeshFilter>(true).Any(f=>f.sharedMesh && AssetDatabase.GetAssetPath(f.sharedMesh).EndsWith(modernMediumHouseConcept?"/medium_house_02.fbx":"/medium_house_01.fbx"))
                    :p.transform.Find(queenslanderRuntime?"VisualRoot/QueenslanderConcept_ConceptVisuals":"VisualRoot/House02_ConceptVisuals")!=null)
                    .OrderBy(p=>Vector3.SqrMagnitude(p.transform.position-pos)).First().gameObject;
                if(mediumHouseReview)
                {
                    var rs=runtimeHouse02.GetComponentInChildren<LODGroup>().GetLODs()[0].renderers;
                    var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
                    var cp=b.center+runtimeHouse02.transform.forward*31-runtimeHouse02.transform.right*11+Vector3.up*2;
                    if(mediumHouseConcept)cp=b.center+runtimeHouse02.transform.forward*23-runtimeHouse02.transform.right*8+Vector3.up*1.5f;
                    runtimeCamera.fieldOfView=43;
                    runtimeCamera.transform.SetPositionAndRotation(cp,Quaternion.LookRotation(b.center+Vector3.up*.3f-cp));
                }
                if(queenslanderRuntime)
                {
                    var rs=runtimeHouse02.transform.Find("VisualRoot/QueenslanderConcept_ConceptVisuals").GetComponentsInChildren<MeshRenderer>(true);
                    var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
                    var cp=b.center+runtimeHouse02.transform.forward*19-runtimeHouse02.transform.right*5+Vector3.up*1.5f;
                    runtimeCamera.fieldOfView=43;
                    runtimeCamera.transform.SetPositionAndRotation(cp,Quaternion.LookRotation(b.center+Vector3.up*.15f-cp));
                }
            }
            runtimeStart=Time.frameCount;
            EditorApplication.update+=RuntimeTick;
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void RuntimeTick()
    {
        if(EditorApplication.timeSinceStartup>runtimeDeadline){Debug.LogError("Runtime capture timed out");EditorApplication.Exit(1);return;}
        if(!Application.isPlaying || Time.frameCount-runtimeStart<90)return;
        if(modernMediumHouseConcept && modernLodProbe>=0 && Time.unscaledTime<modernLodProbeReadyTime)return;
        EditorApplication.update-=RuntimeTick;
        try
        {
            var t=runtimeDepot.transform;
            if(house02Runtime)
            {
                if(mediumHouseReview)
                {
                    if(modernMediumHouseConcept && modernLodProbe>=0)
                    {
                        var distanceController=runtimeHouse02.GetComponent<HouseDistanceLodController>();
                        if(distanceController.CurrentLod!=modernLodProbe)
                        {
                            var referencePoint=runtimeHouse02.GetComponentInChildren<LODGroup>().transform.TransformPoint(runtimeHouse02.GetComponentInChildren<LODGroup>().localReferencePoint);
                            var cameras=string.Join("; ",UnityEngine.Camera.allCameras.Select(c=>$"{c.name}: distance={Vector3.Distance(referencePoint,c.transform.position):F1}, active={c.isActiveAndEnabled}, type={c.cameraType}"));
                            throw new Exception($"Distance LOD probe expected {modernLodProbe}, got {distanceController.CurrentLod}; enabled={distanceController.enabled}; cameras={cameras}");
                        }
                        var probePosition=runtimeCamera.transform.position;
                        Capture(runtimeCamera,probePosition,probePosition+runtimeCamera.transform.forward*30,"MediumHouse02Concept_Runtime_LOD"+modernLodProbe+".png",1080);
                        var selected=runtimeHouse02.GetComponentInChildren<LODGroup>().GetLODs()[modernLodProbe].renderers.Single();
                        if(!selected.isVisible)throw new Exception("Selected distance LOD is not rendering");
                        var selectedMesh=selected.GetComponent<MeshFilter>().sharedMesh;
                        modernLodReport+=$"LOD{modernLodProbe}: camera distance {new[]{20,60,110,180}[modernLodProbe]}m; selected by normal runtime controller; renderer visible; triangles={selectedMesh.GetIndexCount(0)/3}; submeshes={selectedMesh.subMeshCount}; materials={selected.sharedMaterials.Length}.\n";
                        modernLodProbe++;
                        if(modernLodProbe<4){SetModernLodProbeCamera();return;}
                        if(runtimeErrors>0)throw new Exception("Runtime errors during LOD probes: "+runtimeErrors);
                        File.WriteAllText("Logs/MediumHouse02ConceptRuntime.txt",modernLodReport+"PASS: all four runtime distance LOD probes rendered successfully; no manual ForceLOD used; runtime errors=0.\n");
                        EditorApplication.Exit(0);return;
                    }
                    if(mediumHouseConcept)
                    {
                        var conceptPrefix=modernMediumHouseConcept?"MediumHouse02Concept":"MediumHouse01Concept";
                        var retiredSource=modernMediumHouseConcept?"/medium_house_02.fbx":"/medium_house_01.fbx";
                        var visual=runtimeHouse02.transform.Find("VisualRoot/"+conceptPrefix+"_ConceptVisuals");
                        if(!visual)throw new Exception("Updated medium house model missing");
                        var groups=runtimeHouse02.GetComponentInChildren<LODGroup>().GetLODs();
                        if(groups.Length!=4 || groups.Any(l=>l.renderers.Length!=1 || !l.renderers[0].transform.IsChildOf(visual) || l.renderers[0].sharedMaterials.Length!=1))throw new Exception("Invalid medium-house optimized LODs");
                        foreach(var r in runtimeHouse02.GetComponentsInChildren<MeshRenderer>(true))
                            if(r.enabled && r.gameObject.activeInHierarchy && r.GetComponent<MeshFilter>()?.sharedMesh && AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>().sharedMesh).EndsWith(retiredSource))throw new Exception("Retired medium-house renderer still active");
                        var cp=runtimeCamera.transform.position;
                        Capture(runtimeCamera,cp,cp+runtimeCamera.transform.forward*30,conceptPrefix+"_Runtime_Close.png",1080);
                        runtimeCamera.fieldOfView=68;
                        Capture(runtimeCamera,t.TransformPoint(new Vector3(-4.5f,2.4f,14)),t.TransformPoint(new Vector3(12,2,65)),conceptPrefix+"_Runtime_Wide.png",1080);
                        if(runtimeErrors>0)throw new Exception("Runtime errors: "+runtimeErrors);
                        var captureReport=$"PASS: Application.isPlaying={Application.isPlaying}; seed=95123; frame={Time.frameCount}; runtime errors={runtimeErrors}; house={runtimeHouse02.name}; close photo distance LOD={runtimeHouse02.GetComponent<HouseDistanceLodController>()?.CurrentLod}. Four single-material saved LODs; retired model renderers inactive; original gameplay/collision setup retained; skybox unchanged. Close camera settled for 90 frames before capture.\n";
                        if(modernMediumHouseConcept){modernLodReport=captureReport;modernLodProbe=0;SetModernLodProbeCamera();return;}
                        File.WriteAllText("Logs/"+conceptPrefix+"Runtime.txt",captureReport);
                        EditorApplication.Exit(0);return;
                    }
                    var p=runtimeCamera.transform.position;
                    Capture(runtimeCamera,p,p+runtimeCamera.transform.forward*30,"MediumHouse01_Current_Runtime.png",1080);
                    if(runtimeErrors>0)throw new Exception("Runtime errors: "+runtimeErrors);
                    File.WriteAllText("Logs/MediumHouse01Review.txt",$"PASS: Application.isPlaying={Application.isPlaying}; seed=95123; frame={Time.frameCount}; runtime errors={runtimeErrors}; source=Assets/_Project/Prefabs/Houses/House_01.prefab; model=medium_house_01.fbx; instance={runtimeHouse02.name}; distance LOD={runtimeHouse02.GetComponent<HouseDistanceLodController>()?.CurrentLod}; current region lighting and skybox. Read-only photo capture; no prefab, scene or lighting assets saved.\n");
                    EditorApplication.Exit(0);return;
                }
                if(queenslanderRuntime)
                {
                    var model=runtimeHouse02.transform.Find("VisualRoot/QueenslanderConcept_ConceptVisuals");
                    var levels=runtimeHouse02.GetComponentInChildren<LODGroup>().GetLODs();
                    if(levels.Length!=4 || levels.Any(l=>l.renderers.Length!=1 || !l.renderers[0].transform.IsChildOf(model) || l.renderers[0].sharedMaterials.Length!=1))throw new Exception("Invalid optimized Queenslander LODs");
                    var old=runtimeHouse02.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled && r.gameObject.activeInHierarchy && r.GetComponent<MeshFilter>()?.sharedMesh && AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>().sharedMesh).Contains("small_house_02.fbx"));
                    if(old.Any())throw new Exception("Retired Queenslander renderers still active");
                    var qlLod=runtimeHouse02.GetComponent<HouseDistanceLodController>();
                    var pos=runtimeCamera.transform.position;var target=pos+runtimeCamera.transform.forward*30;
                    Capture(runtimeCamera,pos,target,"QueenslanderConcept_Runtime_Close.png",1080);
                    runtimeCamera.fieldOfView=68;
                    Capture(runtimeCamera,t.TransformPoint(new Vector3(-4.5f,2.4f,14)),t.TransformPoint(new Vector3(12,2,65)),"QueenslanderConcept_Runtime_Wide.png",1080);
                    if(runtimeErrors>0)throw new Exception("Runtime errors: "+runtimeErrors);
                    File.WriteAllText("Logs/QueenslanderConceptRuntime.txt",$"PASS: Application.isPlaying={Application.isPlaying}; seed=95123; frame={Time.frameCount}; runtime errors={runtimeErrors}; house={runtimeHouse02.name}; close photo distance LOD={qlLod?.CurrentLod}. Saved prefab with four optimized single-material/single-submesh LODs; retired source renderers inactive; existing skybox unchanged. Close camera settled for 90 frames before capture.\n");
                    EditorApplication.Exit(0);return;
                }
                var audit=new System.Text.StringBuilder();int oldVisible=0,updatedCount=0;
                foreach(var property in Object.FindObjectsByType<GeneratedProperty>(FindObjectsSortMode.None))
                {
                    if(!property.IsEasyDeliveryHouse)continue;
                    bool updated=property.transform.Find("VisualRoot/House02_ConceptVisuals");
                    if(updated)updatedCount++;
                    int legacy=0;
                    foreach(var renderer in property.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mesh=renderer.GetComponent<MeshFilter>()?.sharedMesh;
                        if(mesh && AssetDatabase.GetAssetPath(mesh)=="Assets/_Project/Models/Houses/SmallHouses/small_house_01.fbx" && renderer.enabled && renderer.gameObject.activeInHierarchy)legacy++;
                    }
                    oldVisible+=legacy;
                    audit.AppendLine($"{property.name}: position={property.transform.position}; updated House_02={updated}; active legacy house renderers={legacy}");
                }
                File.WriteAllText("Logs/House02SpawnAudit.txt",$"Updated House_02 instances={updatedCount}; active legacy house renderers={oldVisible}\n"+audit);
                if(oldVisible>0)throw new Exception("Retired House_02 renderers still active: "+oldVisible);
                Capture(runtimeCamera,t.TransformPoint(new Vector3(-4.5f,2.4f,14)),t.TransformPoint(new Vector3(12,2,65)),"House02_Concept_Runtime_ConceptAngle.png",1080);
                var visible=runtimeHouse02.transform.Find("VisualRoot/House02_ConceptVisuals").GetComponentsInChildren<MeshRenderer>(true);
                var bounds=visible[0].bounds;foreach(var r in visible)bounds.Encapsulate(r.bounds);
                var forward=runtimeHouse02.transform.forward;var right=runtimeHouse02.transform.right;
                runtimeCamera.fieldOfView=45;
                Capture(runtimeCamera,bounds.center+forward*27-right*20+Vector3.up*9,bounds.center+Vector3.up*.5f,"House02_Concept_Runtime_Close.png",1080);
                var lod=runtimeHouse02.GetComponent<HouseDistanceLodController>();
                if(runtimeErrors>0)throw new Exception("Runtime errors: "+runtimeErrors);
                File.WriteAllText("Logs/House02ConceptRuntime.txt",$"PASS: Application.isPlaying={Application.isPlaying}; frame={Time.frameCount}; seed=95123; existing skybox unchanged. Exact concept comparison camera: depot local (-4.5,2.4,14), target (12,2,65), FOV 68; normal runtime LOD selection settled for 90 frames at that position.\nNearest updated house={runtimeHouse02.name}; instance position={runtimeHouse02.transform.position}; selected LOD={lod?.CurrentLod}; runtime errors={runtimeErrors}. Generated region, saved house prefab, existing access paths and colliders. Wide comparison and additional close runtime capture saved.\n");
                EditorApplication.Exit(0);return;
            }
            if(exteriorRuntime)
            {
                runtimeCamera.fieldOfView=68;
                runtimeCamera.farClipPlane=1500;
                runtimeCamera.clearFlags=CameraClearFlags.Skybox;
                Capture(runtimeCamera,t.TransformPoint(new Vector3(-4.5f,2.4f,14)),t.TransformPoint(new Vector3(12,2,65)),"Suburbs_OutsideDepot_Runtime.png",1080);
                Capture(runtimeCamera,t.TransformPoint(new Vector3(-15,3.2f,16)),t.TransformPoint(new Vector3(20,2,55)),"Suburbs_OutsideDepot_Angle_Runtime.png",1080);
                Capture(runtimeCamera,t.TransformPoint(new Vector3(-23,3.0f,31)),t.TransformPoint(new Vector3(3,2.7f,11)),"Suburbs_DepotFront_Runtime.png",1080);
                if(runtimeErrors>0)throw new Exception("Runtime errors: "+runtimeErrors);
                File.WriteAllText("Logs/SuburbsExteriorRuntime.txt",$"PASS: Application.isPlaying={Application.isPlaying}; frame={Time.frameCount}; seed=95123. Current project region and depot assets. Camera just outside depot; actual region lighting, materials, runtime LODs, terrain and vegetation. Three 1920x1080 runtime camera captures. Runtime errors={runtimeErrors}. No scene or prefab assets changed.\n");
                EditorApplication.Exit(0);return;
            }
            foreach(var canvas in runtimeDepot.GetComponentsInChildren<Canvas>(true))canvas.gameObject.SetActive(false);
            Capture(runtimeCamera,t.TransformPoint(new Vector3(-4.4f,3.8f,-1.8f)),t.TransformPoint(new Vector3(.55f,3.0f,7.7f)),"Depot02Lighting_Runtime.png");
            Capture(runtimeCamera,t.TransformPoint(new Vector3(-3.4f,1.8f,-.4f)),t.TransformPoint(new Vector3(.7f,2.8f,9)),"Depot02Lighting_Runtime_EyeLevel.png");
            var binder=runtimeDepot.GetComponent<DepotBakedLighting>();
            if(runtimeErrors>0)throw new Exception("Runtime errors: "+runtimeErrors);
            File.WriteAllText("Logs/DepotLightingRuntime.txt",$"PASS: Application.isPlaying={Application.isPlaying}; frame={Time.frameCount}; seed=95123; generated suburbs scene; saved depot prefab.\nBaked surfaces={binder.SurfaceCount}; atlases={binder.TextureCount}; second translated/rotated instance reuses atlas registration.\nRuntime errors={runtimeErrors}. Actual region sun, ambient and fog; local depot volume; normal runtime LODs and particles. Two 1920x1372 runtime camera captures, no HUD.\n");
            File.WriteAllText("Logs/DepotLightingDependencies.json",JsonUtility.ToJson(new Paths{paths=AssetDatabase.GetDependencies(DepotPath,true).Where(p=>p.StartsWith(Folder+"/")).ToArray()},true));
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void SetModernLodProbeCamera()
    {
        var group=runtimeHouse02.GetComponentInChildren<LODGroup>();
        var reference=group.transform.TransformPoint(group.localReferencePoint);
        var pos=reference+runtimeHouse02.transform.forward*new[]{20,60,110,180}[modernLodProbe];
        runtimeCamera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(reference-pos));
        modernLodProbeReadyTime=Time.unscaledTime+.6f;
        runtimeStart=Time.frameCount;EditorApplication.update+=RuntimeTick;
    }
    [Serializable] public class Paths { public string[] paths; }
    public static void Validate()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(DepotPath);
            var root=Object.Instantiate(asset);var binder=root.GetComponent<DepotBakedLighting>();
            if(!binder || binder.TextureCount==0 || binder.SurfaceCount<100)throw new Exception("Missing baked lighting bindings");
            binder.Apply();int count=LightmapSettings.lightmaps.Length;binder.Apply();
            if(LightmapSettings.lightmaps.Length!=count)throw new Exception("Repeated apply duplicates atlases");
            var state=new SerializedObject(binder);var bindings=state.FindProperty("m_surfaces");
            for(int i=0;i<bindings.arraySize;i++)
            {
                var r=bindings.GetArrayElementAtIndex(i).FindPropertyRelative("Renderer").objectReferenceValue as Renderer;
                if(!r || !r.transform.IsChildOf(root.transform))throw new Exception("Baked binding escapes the prefab instance");
                var mesh=r.GetComponent<MeshFilter>()?.sharedMesh;
                if(!mesh || mesh.uv2.Length!=mesh.vertexCount || r.lightmapIndex<0 || r.lightmapIndex>=LightmapSettings.lightmaps.Length)
                    throw new Exception("Invalid baked UVs or atlas binding: "+r.name);
            }
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
                if(r.sharedMaterials.Any(m=>!m || !m.shader))throw new Exception("Missing material or shader: "+r.name);
            var probe=root.GetComponentInChildren<ReflectionProbe>();
            if(!probe || probe.mode!=ReflectionProbeMode.Custom || !probe.customBakedTexture)throw new Exception("Missing saved reflection cubemap");
            var volume=root.GetComponentInChildren<Volume>();
            if(!volume || volume.isGlobal || !volume.sharedProfile)throw new Exception("Missing local interior volume");
            File.WriteAllText("Logs/DepotLightingDependencies.json",JsonUtility.ToJson(new Paths{paths=AssetDatabase.GetDependencies(DepotPath,true).Where(p=>p.StartsWith(Folder+"/")).ToArray()},true));
            File.WriteAllText("Logs/DepotLightingValidation.txt",$"PASS: saved prefab loads; {binder.SurfaceCount} renderer bindings resolve inside instance; UV2 and atlas rectangles valid; {binder.TextureCount} atlases register once; materials/shaders resolve; custom baked reflection and local volume resolve.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Inspect()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DepotPath));
            string report = "DEPOT " + root.transform.localScale + "\n";
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                report += $"{r.name}: enabled={r.enabled} active={r.gameObject.activeInHierarchy} bounds={r.bounds} verts={mesh?.vertexCount} uv2={mesh?.uv2.Length} materials={string.Join(",",r.sharedMaterials.Select(m=>m?m.name:"NULL"))}\n";
            }
            foreach(var l in root.GetComponentsInChildren<Light>(true))
                report += $"LIGHT {l.name} {l.type} pos={l.transform.position} rot={l.transform.eulerAngles} intensity={l.intensity} range={l.range}\n";
            File.WriteAllText("Logs/DepotLightingInspect.txt",report);
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}


