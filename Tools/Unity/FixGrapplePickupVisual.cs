// Explicit authoring of the existing pickup asset, run only in the private batch project.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using FishNet.Component.Transforming;
using Object=UnityEngine.Object;

public static class FixGrapplePickupVisual
{
    const string Pickup="Assets/_Project/Resources/WeaponPickups/GrappleGun.prefab";
    const string Weapon="Assets/_Project/Prefabs/Weapons/GrappleGun.prefab";
    const string Mesh="Assets/_Project/Models/Weapons/GrappleGun/CG_GrappleGun.fbx";
    static string Report { get { var a=Environment.GetCommandLineArgs();return a[Array.IndexOf(a,"-pickupReport")+1]; } }
    static void Require(bool ok,string message) { if(!ok)throw new Exception(message); }
    public static void Run()
    {
        Directory.CreateDirectory(Report);
        try
        {
            var root=PrefabUtility.LoadPrefabContents(Pickup);
            try
            {
                var old=root.transform.Find("Weapon_GrappleGun");Require(old,"Original pickup visual missing");Object.DestroyImmediate(old.gameObject);
                var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Weapon),root.transform);
                model.name="Weapon_GrappleGun";model.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);model.transform.localScale=Vector3.one;
                var group=model.GetComponent<LODGroup>();var renderers=group.GetLODs()[0].renderers;
                var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
                Vector3 lo=root.transform.InverseTransformPoint(bounds.min),hi=root.transform.InverseTransformPoint(bounds.max);
                var collider=root.GetComponent<BoxCollider>();collider.center=(lo+hi)*.5f;collider.size=hi-lo;
                PrefabUtility.SaveAsPrefabAsset(root,Pickup);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();var prefab=Resources.Load<GameObject>("WeaponPickups/GrappleGun");Require(prefab,"Runtime Resources lookup failed");
            var visual=prefab.transform.Find("Weapon_GrappleGun");Require(visual,"Weapon child missing");
            Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(visual.gameObject)==Weapon,"Saved weapon was not reused");
            var filters=prefab.GetComponentsInChildren<MeshFilter>(true);Require(filters.Length==12&&filters.All(f=>f.sharedMesh&&AssetDatabase.GetAssetPath(f.sharedMesh)==Mesh),"Placeholder or incorrect mesh retained");
            var lods=visual.GetComponent<LODGroup>().GetLODs();Require(lods.Length==3&&lods.All(l=>l.renderers.Length==4),"Weapon LODs missing");
            Require(prefab.GetComponentsInChildren<MeshRenderer>(true).All(r=>r.sharedMaterials.All(m=>m&&m.shader)),"Missing weapon material");
            Require(prefab.GetComponent<WeaponPickup>()&&prefab.GetComponent<NetworkObject>()&&prefab.GetComponent<NetworkTransform>(),"Pickup/network components lost");
            Require(!prefab.GetComponent<Rigidbody>().isKinematic&&!prefab.GetComponent<Collider>().isTrigger,"Pickup physics changed");
            Require(new SerializedObject(prefab.GetComponent<WeaponPickup>()).FindProperty("m_weaponType").intValue==(int)PlayerWeaponType.GrappleGun,"Wrong pickup type");
            Require(!new SerializedObject(prefab.GetComponent<NetworkTransform>()).FindProperty("_clientAuthoritative").boolValue,"Pickup must remain server authoritative");
            Capture(prefab);
            File.WriteAllText(Path.Combine(Report,"Validation.txt"),"PASS: Resources pickup reuses the saved grapple-gun prefab; all 12 meshes reference CG_GrappleGun.fbx, with no primitive placeholder.\nPASS: three LODs with four renderers each and valid weapon materials.\nPASS: existing pickup type, rigidbody, collider, NetworkObject and server-authoritative NetworkTransform retained.\nPASS: collider fitted to the actual weapon; headless URP render captured from the saved pickup.\n");
            Debug.Log("GRAPPLE_PICKUP_VISUAL_PASS");EditorApplication.Exit(0);
        }
        catch(Exception e) { File.WriteAllText(Path.Combine(Report,"Failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1); }
    }
    static void Capture(GameObject prefab)
    {
        ShaderUtil.allowAsyncCompilation=false;
        var data=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(data);
        GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
        var go=Object.Instantiate(prefab);go.GetComponent<Rigidbody>().isKinematic=true;
        foreach(var group in go.GetComponentsInChildren<LODGroup>(true))group.ForceLOD(0);
        var levels=go.GetComponentInChildren<LODGroup>().GetLODs()[0].renderers;
        var bounds=levels[0].bounds;foreach(var r in levels.Skip(1))bounds.Encapsulate(r.bounds);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.24f,.26f,.30f);
        var light=new GameObject("Pickup review light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=.85f;light.transform.rotation=Quaternion.Euler(40,150,0);
        var camera=new GameObject("Pickup review camera").AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.04f,.05f,.08f);camera.orthographic=true;
        camera.orthographicSize=bounds.size.magnitude*.52f;camera.nearClipPlane=.01f;camera.farClipPlane=100;
        camera.transform.position=bounds.center+new Vector3(-2,1.2f,2.2f).normalized*3;camera.transform.LookAt(bounds.center);
        var rt=new RenderTexture(1100,900,24);camera.targetTexture=rt;camera.Render();camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(1100,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1100,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Report,"GrappleGunPickup.png"),image.EncodeToPNG());
        RenderTexture.active=null;camera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(light.gameObject);Object.DestroyImmediate(go);
    }
}
