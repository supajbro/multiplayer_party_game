using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CouchGuys.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static class SpeedBoostVfxAuthoring
{
    const string Prefab="Assets/_Project/Prefabs/VFX/PlayerSpeedBoostVFX.prefab";
    const string MeshPath="Assets/_Project/Art/VFX/SpeedBoostLightning.asset";
    const string MaterialPath="Assets/_Project/Materials/SpeedBoostLightning.mat";
    static readonly string[] Players={"Player","Players/Player","Players/WheeliePlayer"};
    static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Pass01()
    {
        Directory.CreateDirectory("Assets/_Project/Prefabs/VFX");Directory.CreateDirectory("Assets/_Project/Art/VFX");AssetDatabase.Refresh();
        if(File.Exists(Prefab))throw new Exception("VFX already exists; do not overwrite artist customizations.");
        var mesh=new Mesh {name="Speed boost ribbon seeds"};
        var vertices=new List<Vector3>();var uv=new List<Vector2>();var ids=new List<Vector2>();var triangles=new List<int>();
        for(int bolt=0;bolt<21;bolt++)
        {
            int start=vertices.Count;
            for(int node=0;node<9;node++)for(int side=0;side<2;side++)
            {vertices.Add(Vector3.zero);uv.Add(new Vector2(node/8f,side==0?-1:1));ids.Add(new Vector2(bolt,0));}
            for(int node=0;node<8;node++){int a=start+node*2;triangles.AddRange(new[]{a,a+1,a+2,a+2,a+1,a+3});}
        }
        mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,ids);mesh.SetTriangles(triangles,0);
        mesh.bounds=new Bounds(new Vector3(0,1,0),new Vector3(6,5,6));AssetDatabase.CreateAsset(mesh,MeshPath);
        var shader=Shader.Find("Couch Guys/VFX/Speed Boost Lightning");if(shader==null)throw new Exception("Shader missing");
        var material=new Material(shader){name="SpeedBoostLightning"};AssetDatabase.CreateAsset(material,MaterialPath);
        var go=new GameObject("PlayerSpeedBoostVFX",typeof(MeshFilter),typeof(MeshRenderer),typeof(PlayerSpeedBoostVfx));
        try
        {
            go.GetComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;renderer.enabled=false;
            var data=new SerializedObject(go.GetComponent<PlayerSpeedBoostVfx>());data.FindProperty("m_lightning").objectReferenceValue=renderer;data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(go,Prefab);
        }
        finally{Object.DestroyImmediate(go);}
        foreach(string player in Players)
        {
            string path="Assets/_Project/Prefabs/"+player+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var child=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab),root.transform);
                child.transform.localPosition=Vector3.zero;child.transform.localRotation=Quaternion.identity;child.transform.localScale=Vector3.one;
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();Capture(1);EditorApplication.Exit(0);
    }
    public static void Pass02() {Tune(2);Capture(2);EditorApplication.Exit(0);}
    public static void Pass03() {Tune(3);Capture(3);EditorApplication.Exit(0);}
    static void Tune(int pass)
    {
        var root=PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var d=new SerializedObject(root.GetComponent<PlayerSpeedBoostVfx>());
            if(pass==2)
            {
                d.FindProperty("m_width").floatValue=.06f;
                d.FindProperty("m_dashLength").floatValue=.75f;
                d.FindProperty("m_radius").floatValue=.8f;
                d.FindProperty("m_centre").vector3Value=new Vector3(0,1.15f,0);
                d.FindProperty("m_orbitHeight").floatValue=.48f;
                d.FindProperty("m_coreColour").colorValue=new Color(1,.58f,.58f,1);
            }
            else
            {
                d.FindProperty("m_lightningDensity").intValue=12;
                d.FindProperty("m_width").floatValue=.05f;
                d.FindProperty("m_dashLength").floatValue=.58f;
                d.FindProperty("m_intensity").floatValue=1.4f;
                d.FindProperty("m_trailIntensity").floatValue=.2f;
                d.FindProperty("m_trailLength").floatValue=.65f;
                d.FindProperty("m_coreColour").colorValue=new Color(1,.72f,.72f,1);
            }
            d.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(root,Prefab);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();
    }
    static void Capture(int pass)
    {
        ShaderUtil.allowAsyncCompilation=false;
        string folder=Path.GetFullPath("../../Artifacts/SpeedBoostVFX/Pass0"+pass);Directory.CreateDirectory(folder);
        Shot(folder,"Stationary-Front",new Vector3(3,2.15f,-4),.15f,Vector3.zero);
        Shot(folder,"Stationary-Side",new Vector3(4,1.8f,0),.23f,Vector3.zero);
        Shot(folder,"Gameplay-High",new Vector3(3,5,-4),.31f,Vector3.zero);
        Shot(folder,"Moving",new Vector3(3,2.15f,-4),.42f,new Vector3(0,0,10));
        Shot(folder,"Motion-01",new Vector3(3,2.15f,-4),.15f,Vector3.zero);
        Shot(folder,"Motion-02",new Vector3(3,2.15f,-4),.20f,Vector3.zero);
        Shot(folder,"Motion-03",new Vector3(3,2.15f,-4),.25f,Vector3.zero);
    }
    static void Shot(string folder,string name,Vector3 cameraPosition,float time,Vector3 velocity)
    {
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;var previous=RenderTexture.active;
        try
        {
            var player=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab"),scene);
            foreach(var cam in player.GetComponentsInChildren<Camera>(true))cam.enabled=false;
            foreach(var lamp in player.GetComponentsInChildren<Light>(true))lamp.enabled=false;
            // Disable other locally simulated effects only in the unsaved preview.
            foreach(var p in player.GetComponentsInChildren<ParticleSystem>(true)){p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);p.gameObject.SetActive(false);}
            var effect=player.GetComponentInChildren<PlayerSpeedBoostVfx>(true);
            typeof(PlayerSpeedBoostVfx).GetMethod("Apply",Hidden).Invoke(effect,new object[]{time,velocity});
            var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);SceneManager.MoveGameObjectToScene(floor,scene);floor.transform.position=new Vector3(0,-.03f,0);
            var floorMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));floorMaterial.SetColor("_BaseColor",new Color(.065f,.085f,.12f));floor.GetComponent<Renderer>().sharedMaterial=floorMaterial;
            var lightRoot=new GameObject("Key",typeof(Light));SceneManager.MoveGameObjectToScene(lightRoot,scene);var light=lightRoot.GetComponent<Light>();light.type=LightType.Directional;light.intensity=.9f;light.transform.rotation=Quaternion.Euler(35,-35,0);
            var fillRoot=new GameObject("Fill",typeof(Light));SceneManager.MoveGameObjectToScene(fillRoot,scene);var fill=fillRoot.GetComponent<Light>();fill.type=LightType.Directional;fill.intensity=.4f;fill.transform.rotation=Quaternion.Euler(20,145,0);
            var cameraRoot=new GameObject("Capture",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraRoot,scene);var camera=cameraRoot.GetComponent<Camera>();
            camera.transform.position=cameraPosition;camera.transform.LookAt(new Vector3(0,.9f,0));camera.orthographic=true;camera.orthographicSize=1.75f;camera.backgroundColor=new Color(.025f,.035f,.055f);camera.clearFlags=CameraClearFlags.SolidColor;
            camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.allowHDR=true;
            target=new RenderTexture(1024,1024,24);camera.targetTexture=target;camera.Render();camera.Render();RenderTexture.active=target;
            var image=new Texture2D(1024,1024,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,1024,1024),0,0);image.Apply();File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());Object.DestroyImmediate(image);Object.DestroyImmediate(floorMaterial);
            if(UnityEditor.ShaderUtil.ShaderHasError(Shader.Find("Couch Guys/VFX/Speed Boost Lightning")))throw new Exception("Lightning shader has compilation errors");
        }
        finally{RenderTexture.active=previous;if(target!=null)Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
