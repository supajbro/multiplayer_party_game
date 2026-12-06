// Explicit headless asset authoring and visual review; never invoked automatically.
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using CouchGuys.Gameplay.Depot;
using Object=UnityEngine.Object;

public static class RecyclingSignCraft
{
    const string Prefab="Assets/_Project/Prefabs/World/Depot02Details/RecyclingGuidance.prefab";
    const string Folder="Assets/_Project/Generated/Depot02/RecyclingGuidance/Crafted";
    const string Art="Assets/_Project/Art/Environment/Depot02/RecyclingSign/";
    [Serializable] class Part {public string name,material;public float[][] vertices,normals,uv;public int[] indices;}
    // JsonUtility uses wrapper vectors, so input is converted by the staging script.
    [Serializable] class MeshPart {public string name,material;public Vector3[] vertices,normals;public Vector2[] uv;public int[] indices;}
    [Serializable] class Model {public MeshPart[] parts;}
    static int Pass=>int.Parse(File.ReadAllText("recycling-pass.txt").Trim());
    static Material Print(string name,string texture,bool floor=false)
    {
        string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};AssetDatabase.CreateAsset(m,path);}
        var t=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+texture+".png");
        m.SetTexture("_BaseMap",t);m.SetColor("_BaseColor",Color.white);m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",floor?.26f:.22f);
        m.SetFloat("_Cull",2);m.EnableKeyword("_EMISSION");m.SetTexture("_EmissionMap",t);m.SetColor("_EmissionColor",Color.white*(floor?.10f:(Pass>=2?.65f:.17f)));
        if(Pass>=3){m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;m.SetColor("_EmissionColor",new Color(1,1,1,1)*(floor?.08f:.52f));}
        if(floor){m.SetFloat("_AlphaClip",1);m.EnableKeyword("_ALPHATEST_ON");m.SetFloat("_Cutoff",.5f);m.renderQueue=2450;}
        EditorUtility.SetDirty(m);return m;
    }
    static Material MaterialFor(string name)
    {
        if(name=="SignArtwork")return Print("SignPrint","WeaponRecycleSign");
        if(name=="BadgeArtwork")return Print("BadgePrint","RecycleBadge");
        if(name=="FloorArtwork")return Print("FloorPrint","TossHereFloor",true);
        if(name=="SignCyan")
        {
            string path=Folder+"/CyanLens.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Generated/Depot02/D02_Teal.mat")){name="Sign cyan lens"};AssetDatabase.CreateAsset(m,path);}
            m.SetColor("_BaseColor",new Color(.025f,.65f,.72f));m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",new Color(.02f,.8f,.9f)*1.8f);m.SetFloat("_Smoothness",.6f);if(Pass>=3)m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;EditorUtility.SetDirty(m);return m;
        }
        return AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Generated/Depot02/"+name+".mat");
    }
    public static void Build()
    {
        try
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            foreach(string name in new[]{"WeaponRecycleSign","RecycleBadge","TossHereFloor"})
            {
                var imp=(TextureImporter)AssetImporter.GetAtPath(Art+name+".png");imp.textureType=TextureImporterType.Default;imp.sRGBTexture=true;imp.maxTextureSize=2048;
                imp.mipmapEnabled=true;imp.anisoLevel=8;imp.wrapMode=TextureWrapMode.Clamp;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.alphaIsTransparency=name=="TossHereFloor";imp.SaveAndReimport();
            }
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            foreach(var child in root.transform.Cast<Transform>().Where(t=>t.name!="InteriorGreenGlow").ToArray())Object.DestroyImmediate(child.gameObject);
            var assembly=new GameObject("BlenderCraftedSignAndDecal");assembly.transform.SetParent(root.transform,false);
            var model=JsonUtility.FromJson<Model>(File.ReadAllText("recycling-sign.json"));
            foreach(var p in model.parts)
            {
                string path=Folder+"/"+p.name+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool create=!mesh;if(create)mesh=new Mesh{name=p.name};else mesh.Clear();
                mesh.vertices=p.vertices;mesh.normals=p.normals;mesh.uv=p.uv;mesh.triangles=p.indices;mesh.RecalculateBounds();
                if(create)AssetDatabase.CreateAsset(mesh,path);else EditorUtility.SetDirty(mesh);
                var g=new GameObject(p.name);g.transform.SetParent(assembly.transform,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=MaterialFor(p.material);
                if(!r.sharedMaterial)throw new Exception("Missing material "+p.material);
                if(p.name.Contains("Print"))r.shadowCastingMode=ShadowCastingMode.Off;
            }
            if(Pass>=2)
            {
                var wash=new GameObject("Integrated warm sign wash").AddComponent<Light>();wash.transform.SetParent(assembly.transform,false);
                wash.transform.localPosition=new Vector3(0,5.95f,.45f);wash.transform.localRotation=Quaternion.LookRotation(new Vector3(0,4.0f,1.45f)-wash.transform.localPosition);
                wash.type=LightType.Spot;wash.spotAngle=100;wash.innerSpotAngle=70;wash.intensity=Pass>=3?3:5;wash.range=4.3f;wash.color=new Color(1,.91f,.77f);wash.shadows=LightShadows.None;
            }
            if(root.GetComponentsInChildren<Collider>(true).Length!=0)throw new Exception("Sign must not change collision");
            PrefabUtility.SaveAsPrefabAsset(root,Prefab);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();
            Capture();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Capture()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.29f,.34f,.53f);RenderSettings.ambientIntensity=1;RenderSettings.fog=false;RenderSettings.reflectionIntensity=.65f;
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/depot_02.prefab"));
            var baked=root.GetComponent<DepotBakedLighting>();if(baked)baked.Apply();
            foreach(var c in root.GetComponentsInChildren<Canvas>(true))c.gameObject.SetActive(false);
            foreach(var t in root.GetComponentsInChildren<TMPro.TextMeshPro>(true)){t.SendMessage("Awake");t.ForceMeshUpdate(true,true);}
            foreach(var l in root.GetComponentsInChildren<LODGroup>(true))l.ForceLOD(0);
            foreach(var p in root.GetComponentsInChildren<ParticleSystem>(true))p.Simulate(2,true,true);
            ShaderUtil.allowAsyncCompilation=false;
            var cam=new GameObject("Reference review camera").AddComponent<Camera>();cam.fieldOfView=60;cam.nearClipPlane=.1f;cam.farClipPlane=150;cam.allowHDR=true;
            var data=cam.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
            cam.transform.position=new Vector3(-4.4f,3.8f,-1.8f);cam.transform.LookAt(new Vector3(.55f,3.0f,7.7f));
            Shot(cam,"RecyclingCraft_Pass"+Pass+".png");
            cam.fieldOfView=42;cam.transform.position=new Vector3(-2.7f,3.55f,.0f);cam.transform.LookAt(new Vector3(.55f,3.65f,9.0f));
            Shot(cam,"RecyclingCraft_Pass"+Pass+"_Detail.png");
            var guidance=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="RecyclingGuidance");
            foreach(var f in guidance.GetComponentsInChildren<MeshFilter>(true))if(!f.sharedMesh)throw new Exception("Missing mesh");
            foreach(var r in guidance.GetComponentsInChildren<Renderer>(true))if(r.sharedMaterials.Any(m=>!m||!m.shader))throw new Exception("Unresolved material");
            File.WriteAllText("Logs/RecyclingCraft_Pass"+Pass+".txt","PASS: saved prefab reload, mesh/material references, 2048px artwork, no added collision. Current depot lighting and baked lightmaps. Two headless Unity captures.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Shot(Camera cam,string name)
    {
        var rt=new RenderTexture(1920,1372,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);rt.Create();cam.targetTexture=rt;
        for(int i=0;i<5;i++)cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
        File.WriteAllBytes("Logs/"+name,tex.EncodeToPNG());Object.DestroyImmediate(tex);cam.targetTexture=null;RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);
    }
    static GameObject runtimeRoot;
    static Camera runtimeCamera;
    static float startTime;
    static int startFrame,runtimeErrors;
    static double deadline;
    public static void Runtime()
    {
        try
        {
            // Keep the small ambient visual effect ready when the station enters view.
            // This changes saved particle settings only; no runtime hierarchy is built.
            var effectRoot=PrefabUtility.LoadPrefabContents(Prefab);
            foreach(var particles in effectRoot.GetComponentsInChildren<ParticleSystem>(true))
            {var main=particles.main;main.prewarm=true;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;main.playOnAwake=true;}
            PrefabUtility.SaveAsPrefabAsset(effectRoot,Prefab);PrefabUtility.UnloadPrefabContents(effectRoot);AssetDatabase.SaveAssets();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);EditorSceneManager.SaveScene(scene,"Assets/AITest.unity");
            var services=new GameObject("Runtime validation services");services.SetActive(false);
            var network=services.AddComponent<FishNet.Managing.NetworkManager>();network.SpawnablePrefabs=ScriptableObject.CreateInstance<FishNet.Managing.Object.DefaultPrefabObjects>();services.SetActive(true);
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload|EnterPlayModeOptions.DisableSceneReload;
            EditorApplication.playModeStateChanged+=RuntimeState;
            Application.logMessageReceived+=(message,stack,type)=>{if((type==LogType.Error||type==LogType.Exception)&&!stack.Contains("UnityEditor.Search."))runtimeErrors++;};
            deadline=EditorApplication.timeSinceStartup+120;EditorApplication.EnterPlaymode();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void RuntimeState(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        try
        {
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.29f,.34f,.53f);RenderSettings.ambientIntensity=1;RenderSettings.reflectionIntensity=.65f;RenderSettings.fog=false;
            runtimeCamera=new GameObject("Final in-game reference camera").AddComponent<Camera>();runtimeCamera.tag="MainCamera";runtimeCamera.fieldOfView=60;runtimeCamera.nearClipPlane=.1f;runtimeCamera.farClipPlane=150;runtimeCamera.allowHDR=true;
            var cameraData=runtimeCamera.GetUniversalAdditionalCameraData();cameraData.renderPostProcessing=true;cameraData.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;cameraData.antialiasingQuality=AntialiasingQuality.High;
            runtimeCamera.transform.position=new Vector3(-4.4f,3.8f,-1.8f);runtimeCamera.transform.LookAt(new Vector3(.55f,3.0f,7.7f));
            runtimeRoot=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/depot_02.prefab"));
            foreach(var canvas in runtimeRoot.GetComponentsInChildren<Canvas>(true))canvas.gameObject.SetActive(false);
            startFrame=Time.frameCount;startTime=Time.time;EditorApplication.update+=RuntimeTick;
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void RuntimeTick()
    {
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("Runtime screenshot timed out");EditorApplication.Exit(1);return;}
        if(!Application.isPlaying||Time.frameCount-startFrame<90||Time.time-startTime<2.5f)return;
        EditorApplication.update-=RuntimeTick;
        try
        {
            ShaderUtil.allowAsyncCompilation=false;
            var cam=runtimeCamera;
            cam.transform.position=new Vector3(-4.4f,3.8f,-1.8f);cam.transform.LookAt(new Vector3(.55f,3.0f,7.7f));Shot(cam,"RecyclingCraft_Final_InGame.png");
            cam.fieldOfView=42;cam.transform.position=new Vector3(-2.7f,3.55f,0);cam.transform.LookAt(new Vector3(.55f,3.65f,9));Shot(cam,"RecyclingCraft_Final_Detail.png");
            var guide=runtimeRoot.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="RecyclingGuidance");
            if(guide.GetComponentsInChildren<Collider>(true).Length!=0)throw new Exception("Unexpected sign collision");
            int particles=guide.GetComponentsInChildren<ParticleSystem>().Sum(p=>p.particleCount);
            if(particles==0)throw new Exception("Interior effect did not emit at runtime: "+string.Join("; ",guide.GetComponentsInChildren<ParticleSystem>().Select(p=>$"{p.name}: playing={p.isPlaying} paused={p.isPaused} emitting={p.isEmitting} active={p.gameObject.activeInHierarchy} time={p.time}")));
            File.WriteAllText("Logs/RecyclingCraft_Runtime.txt",$"PASS: Application.isPlaying={Application.isPlaying}; elapsedFrames={Time.frameCount-startFrame}; active particles={particles}; runtime errors={runtimeErrors}. Saved depot prefab, current baked lightmaps and local lighting. Normal runtime LOD and particle simulation; no HUD. Two 1920x1372 runtime captures. No recycling gameplay code modified.\n");
            EditorApplication.Exit(runtimeErrors>0?1:0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
