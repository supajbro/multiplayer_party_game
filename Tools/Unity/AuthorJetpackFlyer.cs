using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using FishNet.Component.Transforming;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AuthorJetpackFlyer
{
    const string Equipment="Assets/_Project/Prefabs/Equipment/Jetpack/";
    const string AI="Assets/_Project/Prefabs/AI/JetpackFlyer.prefab";
    const string Settings="Assets/_Project/Resources/Equipment/JetpackFlyers.asset";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly List<string> Changed=new();
    static void Set(Object obj,string field,Object value)
    {
        var so=new SerializedObject(obj);var p=so.FindProperty(field);
        if(p==null)throw new Exception("Missing "+field);p.objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();
    }
    static void Bool(Object obj,string field,bool value)
    {
        var so=new SerializedObject(obj);var p=so.FindProperty(field);if(p==null)throw new Exception(field);
        p.boolValue=value;so.ApplyModifiedPropertiesWithoutUndo();
    }
    static void NetworkSerialization(GameObject go)
    {
        var nob=go.GetComponent<NetworkObject>();nob.NetworkBehaviours=new List<NetworkBehaviour>();
        foreach(var behaviour in go.GetComponents<NetworkBehaviour>())
        {
            byte index=(byte)nob.NetworkBehaviours.Count;nob.NetworkBehaviours.Add(behaviour);
            typeof(NetworkBehaviour).GetMethod("SerializeComponents",Private).Invoke(behaviour,new object[]{nob,index});
        }
        typeof(NetworkObject).GetMethod("ReserializeEditorSetValues",Private).Invoke(nob,new object[]{true,false});
    }
    static void Save(GameObject go,string path){PrefabUtility.SaveAsPrefabAsset(go,path);Changed.Add(path);}
    static Transform FindMount(GameObject player)
    {
        var controller=player.GetComponent<PlayerWeaponController>();
        return controller!=null ? new SerializedObject(controller).FindProperty("m_jetpackModel").objectReferenceValue as Transform : null;
    }
    static float FitMount(GameObject player,Transform mount)
    {
        var torso=player.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r=>r.name=="Torso");
        if(torso==null)return .5f;
        float scale=torso.bounds.size.x/1.24f;
        Vector3 point=torso.bounds.center+new Vector3(0,.14f*scale,-.43f*scale);
        mount.position=point;mount.rotation=Quaternion.identity;mount.localScale=Vector3.one*scale;
        Debug.Log(player.name+" Jetpack mount "+mount.position.ToString("F4")+" scale="+scale);
        return scale;
    }
    public static void Run()
    {
        try
        {
            if(!Application.dataPath.Replace('\\','/').EndsWith("/.utmp/jetpack-flyer-unity/Assets"))throw new Exception("Isolated authoring project only");
            var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Jetpack/CouchGuys_Jetpack.fbx");
            if(!model)throw new Exception("Missing reviewed jetpack model");
            var cube=PrefabUtility.LoadPrefabContents(Equipment+"JetpackCube.prefab");
            foreach(var filter in cube.GetComponents<MeshFilter>())Object.DestroyImmediate(filter);
            foreach(var renderer in cube.GetComponents<MeshRenderer>())Object.DestroyImmediate(renderer);
            // This explicit migration preserves the existing root Transform/file ID and prefab GUID.
            if(cube.transform.childCount==0)
            {
                var child=(GameObject)PrefabUtility.InstantiatePrefab(model,cube.transform);child.name="JetpackVisual";
                child.transform.localPosition=Vector3.zero;child.transform.localRotation=Quaternion.identity;child.transform.localScale=Vector3.one;
            }
            cube.name="JetpackModel";cube.transform.localScale=Vector3.one*.5f;
            Save(cube,Equipment+"JetpackCube.prefab");PrefabUtility.UnloadPrefabContents(cube);
            foreach(string path in new[]{"Assets/_Project/Prefabs/Players/Player.prefab","Assets/_Project/Prefabs/Players/WheeliePlayer.prefab","Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab","Assets/_Project/Prefabs/Player.prefab"})
            {
                var contents=PrefabUtility.LoadPrefabContents(path);var mount=FindMount(contents);
                if(mount!=null){FitMount(contents,mount);Save(contents,path);}PrefabUtility.UnloadPrefabContents(contents);
            }
            var pickup=PrefabUtility.LoadPrefabContents(Equipment+"JetpackPickup.prefab");
            var box=pickup.GetComponent<BoxCollider>();
            if(box!=null)
            {
                var rs=pickup.GetComponentsInChildren<Renderer>(true);var bounds=rs[0].bounds;
                foreach(var r in rs)bounds.Encapsulate(r.bounds);
                box.center=pickup.transform.InverseTransformPoint(bounds.center);box.size=bounds.size+Vector3.one*.06f;
            }
            Save(pickup,Equipment+"JetpackPickup.prefab");PrefabUtility.UnloadPrefabContents(pickup);
            Directory.CreateDirectory("Assets/_Project/Prefabs/AI");
            var settings=AssetDatabase.LoadAssetAtPath<JetpackFlyerSettings>(Settings);
            if(!settings){settings=ScriptableObject.CreateInstance<JetpackFlyerSettings>();AssetDatabase.CreateAsset(settings,Settings);}
            var root=new GameObject("JetpackFlyer");var nob=root.AddComponent<NetworkObject>();
            var body=root.AddComponent<Rigidbody>();body.mass=15f;body.isKinematic=true;body.useGravity=false;
            body.linearDamping=.8f;body.angularDamping=1.2f;body.interpolation=RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            var nt=root.AddComponent<NetworkTransform>();var nts=new SerializedObject(nt);
            nts.FindProperty("_clientAuthoritative").boolValue=false;
            var config=nts.FindProperty("_componentConfiguration");if(config!=null)config.enumValueIndex=(int)NetworkTransform.ComponentConfigurationType.Rigidbody;
            nts.ApplyModifiedPropertiesWithoutUndo();
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
            var original=source.transform.Find("Visual");if(original==null)throw new Exception("Default player's Visual root missing");
            var visual=Object.Instantiate(original.gameObject,root.transform,false);visual.name="DefaultPlayerVisual";
            foreach(var script in visual.GetComponentsInChildren<MonoBehaviour>(true))Object.DestroyImmediate(script);
            foreach(var collider in visual.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(collider);
            foreach(var rb in visual.GetComponentsInChildren<Rigidbody>(true))Object.DestroyImmediate(rb);
            foreach(var t in visual.GetComponentsInChildren<Transform>(true))
                if(t!=null && (t.name.StartsWith("Weapon_") || t.name=="Capsule"))Object.DestroyImmediate(t.gameObject);
            foreach(var a in visual.GetComponentsInChildren<Animator>(true)){a.applyRootMotion=false;a.enabled=false;}
            // The source's saved jetpack instance is copied with its fitted transform.
            var pack=visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>PrefabUtility.GetCorrespondingObjectFromSource(t)?.name=="JetpackModel" || t.name=="JetpackModel" || t.name=="JetpackCube");
            if(pack==null)throw new Exception("Default player mounted jetpack missing");pack.gameObject.SetActive(true);
            var rsBody=visual.GetComponentsInChildren<Renderer>().Where(r=>!r.transform.IsChildOf(pack)).ToArray();
            var bodyBounds=rsBody[0].bounds;foreach(var r in rsBody)bodyBounds.Encapsulate(r.bounds);
            var shape=root.AddComponent<CapsuleCollider>();shape.center=bodyBounds.center;
            shape.radius=Mathf.Max(.25f,Mathf.Max(bodyBounds.size.x,bodyBounds.size.z)*.42f);
            shape.height=Mathf.Max(shape.radius*2f,bodyBounds.size.y);
            var flyer=root.AddComponent<JetpackFlyerController>();Set(flyer,"m_settings",settings);Set(flyer,"m_body",body);
            Set(flyer,"m_bodyCollider",shape);Set(flyer,"m_mountedJetpack",pack.gameObject);
            var flightAudio=AssetDatabase.LoadAssetAtPath<GameObject>(Equipment+"JetpackFlightAudio.prefab");
            var voice=(GameObject)PrefabUtility.InstantiatePrefab(flightAudio,pack);
            Set(flyer,"m_flightAudio",voice.GetComponent<AudioSource>());
            var recovery=root.AddComponent<WeaponPickup>();Set(recovery,"m_jetpackRecoverySource",flyer);
            var recoveryData=new SerializedObject(recovery);recoveryData.FindProperty("m_weaponType").intValue=(int)PlayerWeaponType.Jetpack;
            recoveryData.FindProperty("m_allowSledStorage").boolValue=false;recoveryData.ApplyModifiedPropertiesWithoutUndo();
            NetworkSerialization(root);Save(root,AI);Object.DestroyImmediate(root);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(AI);Set(settings,"m_prefab",asset.GetComponent<NetworkObject>());
            EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();Changed.Add(Settings);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset.GetComponent<NetworkObject>(),out string guid,out long id);
            File.WriteAllText("JetpackFlyerNetworkEntry.txt",$"  - {{fileID: {id}, guid: {guid}, type: 3}}\n");
            File.WriteAllLines("JetpackFlyerChangedAssets.txt",Changed);
            File.WriteAllText("JetpackFlyerAuthorResult.txt","PASS: saved model migration, player mounts, pickup collider, default robot AI, audio, settings and serialized FishNet behaviours.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception ex){Debug.LogException(ex);File.WriteAllText("JetpackFlyerAuthorResult.txt",ex.ToString());EditorApplication.Exit(1);}
    }
}
