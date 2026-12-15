using System;
using System.IO;
using CouchGuys.Gameplay.Healing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class HealingGlowAuthoring
{
    const string Folder = "Assets/_Project/Prefabs/VFX/Healing";
    public static void Author()
    {
        Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
        var shader=Shader.Find("Couch Guys/VFX/Healing Glow"); if(shader==null) throw new Exception("Missing healing shader");
        foreach(bool finish in new[]{false,true})
        {
            string name=finish?"HealingCompleteGlow":"HealingUseGlow";
            if(File.Exists(Folder+"/"+name+".prefab")) throw new Exception("Already authored; preserve Inspector edits");
            var root=new GameObject(name,typeof(HealingGlow));
            var renderers=new Renderer[2];
            for(int i=0;i<2;i++)
            {
                var material=new Material(shader){name=name+(i==0?"Aura":"Ground")};
                material.SetFloat("_Billboard",i==0?1:0); material.SetFloat("_Softness",i==0?3f:2.5f);
                AssetDatabase.CreateAsset(material,Folder+"/"+material.name+".mat");
                var go=GameObject.CreatePrimitive(PrimitiveType.Quad);Object.DestroyImmediate(go.GetComponent<Collider>());
                go.name=i==0?"Soft body aura":"Diffuse ground pool";go.transform.SetParent(root.transform,false);
                go.transform.localPosition=i==0?new Vector3(0,1.05f,0):new Vector3(0,.025f,0);
                go.transform.localScale=i==0?new Vector3(2.5f,2.7f,1):new Vector3(2.4f,2.4f,1);
                if(i==1) go.transform.localRotation=Quaternion.Euler(90,0,0);
                var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;renderers[i]=r;
            }
            var lamp=new GameObject("Green shell bounce",typeof(Light));lamp.transform.SetParent(root.transform,false);lamp.transform.localPosition=new Vector3(0,.85f,-.7f);
            var light=lamp.GetComponent<Light>();light.type=LightType.Point;light.range=3;light.shadows=LightShadows.None;
            var d=new SerializedObject(root.GetComponent<HealingGlow>());var list=d.FindProperty("m_glows");list.arraySize=2;
            for(int i=0;i<2;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=renderers[i];
            d.FindProperty("m_shellLight").objectReferenceValue=light;d.FindProperty("m_completion").boolValue=finish;
            d.FindProperty("m_intensity").floatValue=finish?1.05f:.7f;d.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+name+".prefab");Object.DestroyImmediate(root);
        }
        foreach(string path in Directory.GetFiles("Assets/_Project/Settings/Healing","*.asset"))
        {
            var settings=AssetDatabase.LoadAssetAtPath<HealingItemSettings>(path);if(settings==null)continue;
            var d=new SerializedObject(settings);
            d.FindProperty("m_useEffectPrefab").objectReferenceValue=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/HealingUseGlow.prefab");
            d.FindProperty("m_healEffectPrefab").objectReferenceValue=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/HealingCompleteGlow.prefab");
            d.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(settings);
        }
        AssetDatabase.SaveAssets(); Capture();
    }
    public static void Capture()
    {
        ShaderUtil.allowAsyncCompilation=false;
        string pass=Environment.GetEnvironmentVariable("HEALING_PASS")??"Pass01";
        string folder=Path.GetFullPath("../../Artifacts/HealingGlow/"+pass);Directory.CreateDirectory(folder);
        Shot(folder,"Healing",.35f,false,false);
        Shot(folder,"Healing-Bright",.65f,false,true);
        Shot(folder,"Completed",.2f,true,false);
        Shot(folder,"Completion-Faded",.7f,true,false);
        Shot(folder,"Healing-Start",0,false,false);
        Shot(folder,"Healing-720p",.4f,false,false,1280,720);
        Shot(folder,"Healing-Ultrawide",.8f,false,false,2560,1080);
        Shot(folder,"Healing-4x3",.9f,false,false,1440,1080);
        Shot(folder,"Healing-High",.5f,false,false);
        if(ShaderUtil.ShaderHasError(Shader.Find("Couch Guys/VFX/Healing Glow")))throw new Exception("Healing shader errors");
        EditorApplication.Exit(0);
    }
    public static void Refine()
    {
        foreach(string name in new[]{"HealingUseGlow","HealingCompleteGlow"})
        {
            string path=Folder+"/"+name+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                root.transform.Find("Soft body aura").localPosition=new Vector3(0,1.42f,0);
                root.transform.Find("Soft body aura").localScale=new Vector3(1.9f,1.95f,1);
                var d=new SerializedObject(root.GetComponent<HealingGlow>());
                d.FindProperty("m_intensity").floatValue=name=="HealingUseGlow"?.55f:.8f;
                d.FindProperty("m_lightIntensity").floatValue=1.25f;
                d.FindProperty("m_colour").colorValue=new Color(.28f,1,.55f,1);
                root.transform.Find("Green shell bounce").localPosition=new Vector3(.65f,1.3f,.55f);
                d.FindProperty("m_groundIntensity").floatValue=.5f;
                d.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();Capture();
    }
    static void Shot(string folder,string name,float age,bool finish,bool bright,int width=1920,int height=1080)
    {
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;var previous=RenderTexture.active;
        try
        {
            var player=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab"),scene);
            foreach(var cam in player.GetComponentsInChildren<Camera>(true))cam.enabled=false;
            foreach(var lamp in player.GetComponentsInChildren<Light>(true))lamp.enabled=false;
            var face=player.GetComponent<CouchGuys.Player.RobotFaceDisplay>();
            if(face!=null) foreach(string method in new[]{"Awake","OnEnable","LateUpdate"})
                typeof(CouchGuys.Player.RobotFaceDisplay).GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(face,null);
            foreach(var p in player.GetComponentsInChildren<ParticleSystem>(true)){p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);p.gameObject.SetActive(false);}
            var effect=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+(finish?"/HealingCompleteGlow.prefab":"/HealingUseGlow.prefab")),scene);
            effect.GetComponent<HealingGlow>().Present(age);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);SceneManager.MoveGameObjectToScene(floor,scene);floor.transform.position=new Vector3(0,-.03f,0);floor.transform.localScale=Vector3.one*10;
            var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));mat.SetColor("_BaseColor",bright?new Color(.55f,.57f,.52f):new Color(.035f,.05f,.07f));floor.GetComponent<Renderer>().sharedMaterial=mat;
            foreach(var tuple in new[]{(new Vector3(35,-35,0),bright?1f:.65f),(new Vector3(20,145,0),.25f)})
            {
                var go=new GameObject("Studio light",typeof(Light));SceneManager.MoveGameObjectToScene(go,scene);var l=go.GetComponent<Light>();l.type=LightType.Directional;l.intensity=tuple.Item2;go.transform.rotation=Quaternion.Euler(tuple.Item1);
            }
            var cameraRoot=new GameObject("Capture",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraRoot,scene);var camera=cameraRoot.GetComponent<Camera>();
            camera.transform.position=new Vector3(2.4f,2.3f,5);camera.transform.LookAt(new Vector3(0,1,0));camera.orthographic=true;camera.orthographicSize=1.35f;camera.backgroundColor=bright?new Color(.4f,.48f,.53f):new Color(.018f,.03f,.05f);camera.clearFlags=CameraClearFlags.SolidColor;
            if(name=="Healing-High") {camera.transform.position=new Vector3(3,5,4);camera.transform.LookAt(new Vector3(0,1,0));}
            camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.allowHDR=true;
            target=new RenderTexture(width,height,24);camera.targetTexture=target;camera.Render();camera.Render();RenderTexture.active=target;
            var image=new Texture2D(width,height,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());Object.DestroyImmediate(image);Object.DestroyImmediate(mat);camera.targetTexture=null;
        }
        finally{RenderTexture.active=previous;if(target!=null)Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
