// Copy into the isolated balloon-gameplay-unity Assets/Editor directory and invoke Run in batch mode.
using System;
using System.IO;
using System.Reflection;
using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using FishNet.Component.Transforming;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AuthorBalloonGunGameplay
{
    const string Folder="Assets/_Project/Prefabs/Weapons/BalloonGun/";
    const string SettingsPath="Assets/_Project/Resources/Weapons/BalloonGun.asset";
    static void Set(Object target,string property,Object value)
    { var so=new SerializedObject(target);so.FindProperty(property).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo(); }
    static void NetworkSerialization(GameObject go)
    {
        var nob=go.GetComponent<NetworkObject>();
        nob.NetworkBehaviours=new System.Collections.Generic.List<NetworkBehaviour>();
        foreach(var behaviour in go.GetComponents<NetworkBehaviour>())
        {
            byte index=(byte)nob.NetworkBehaviours.Count;nob.NetworkBehaviours.Add(behaviour);
            typeof(NetworkBehaviour).GetMethod("SerializeComponents",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(behaviour,new object[]{nob,index});
        }
        typeof(NetworkObject).GetMethod("ReserializeEditorSetValues",BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(go.GetComponent<NetworkObject>(),new object[]{true,false});
    }
    public static void Run()
    {
        try
        {
            if(!Application.dataPath.Replace('\\','/').EndsWith("/.utmp/balloon-gameplay-unity/Assets")) throw new Exception("Isolated staging project required");
            Directory.CreateDirectory("Assets/_Project/Resources/Weapons");
            var settings=AssetDatabase.LoadAssetAtPath<BalloonGunSettings>(SettingsPath);
            if(settings==null) {settings=ScriptableObject.CreateInstance<BalloonGunSettings>();AssetDatabase.CreateAsset(settings,SettingsPath);}
            var gun=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"BalloonGun.prefab");
            var balloon=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"InflatedBalloon.prefab");
            if(gun==null || balloon==null) throw new Exception("Missing saved visual models");

            var pulse=GameObject.CreatePrimitive(PrimitiveType.Sphere);pulse.name="BalloonGunShot";
            Object.DestroyImmediate(pulse.GetComponent<Collider>());
            pulse.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Weapons/BalloonGun/BG_Cyan.mat");
            pulse.AddComponent<WeaponProjectileVisual>();
            var trail=pulse.AddComponent<TrailRenderer>();trail.time=.12f;trail.minVertexDistance=.025f;
            trail.sharedMaterial=pulse.GetComponent<Renderer>().sharedMaterial;trail.startWidth=.025f;trail.endWidth=0;trail.emitting=false;
            var shot=PrefabUtility.SaveAsPrefabAsset(pulse,Folder+"BalloonGunShot.prefab");Object.DestroyImmediate(pulse);

            var lift=new GameObject("BalloonLiftEffect");lift.AddComponent<NetworkObject>();
            var effect=lift.AddComponent<BalloonLiftEffect>();
            var visual=(GameObject)PrefabUtility.InstantiatePrefab(balloon,lift.transform);
            Set(effect,"m_balloon",visual.transform);Set(effect,"m_settings",settings);NetworkSerialization(lift);
            var liftAsset=PrefabUtility.SaveAsPrefabAsset(lift,Folder+"BalloonLiftEffect.prefab");Object.DestroyImmediate(lift);

            var pickup=new GameObject("BalloonGunPickup");
            pickup.AddComponent<NetworkObject>();var body=pickup.AddComponent<Rigidbody>();body.mass=1.25f;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            var collider=pickup.AddComponent<BoxCollider>();collider.center=new Vector3(0,.078f,.09f);collider.size=new Vector3(.22f,.41f,.59f);
            var nt=pickup.AddComponent<NetworkTransform>();
            var ntSo=new SerializedObject(nt);ntSo.FindProperty("_clientAuthoritative").boolValue=false;ntSo.ApplyModifiedPropertiesWithoutUndo();
            var weapon=pickup.AddComponent<WeaponPickup>();var data=new SerializedObject(weapon);
            data.FindProperty("m_weaponType").intValue=(int)PlayerWeaponType.BalloonGun;data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.InstantiatePrefab(gun,pickup.transform);NetworkSerialization(pickup);
            var pickupAsset=PrefabUtility.SaveAsPrefabAsset(pickup,Folder+"BalloonGunPickup.prefab");Object.DestroyImmediate(pickup);

            Set(settings,"m_equippedPrefab",gun);Set(settings,"m_pickupPrefab",pickupAsset);
            Set(settings,"m_liftPrefab",liftAsset.GetComponent<BalloonLiftEffect>());
            var so=new SerializedObject(settings);
            so.FindProperty("m_weapon").FindPropertyRelative("m_bulletPrefab").objectReferenceValue=shot;
            so.FindProperty("m_weapon").FindPropertyRelative("m_bulletColour").colorValue=new Color(.08f,.85f,1,1);
            so.FindProperty("m_weapon").FindPropertyRelative("m_trailColour").colorValue=new Color(.1f,.8f,1,.7f);
            so.ApplyModifiedPropertiesWithoutUndo();
            const string icon="Assets/_Project/Art/Weapon/Slot/BalloonGun.png";
            if(File.Exists(icon))
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(icon);importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=SpriteImportMode.Single;importer.maxTextureSize=256;importer.mipmapEnabled=false;importer.SaveAndReimport();
                Set(settings,"m_slotIcon",AssetDatabase.LoadAssetAtPath<Sprite>(icon));
            }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            var pickupNetwork=pickupAsset.GetComponent<NetworkObject>();
            var liftNetwork=liftAsset.GetComponent<NetworkObject>();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(pickupNetwork,out string pickupGuid,out long pickupId);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(liftNetwork,out string liftGuid,out long liftId);
            File.WriteAllText("BalloonPrefabEntries.txt",$"  - {{fileID: {pickupId}, guid: {pickupGuid}, type: 3}}\n  - {{fileID: {liftId}, guid: {liftGuid}, type: 3}}\n");
            if(pickupNetwork.NetworkBehaviours.Count!=2 || liftNetwork.NetworkBehaviours.Count!=1) throw new Exception("Invalid serialized network behaviour lists");
            File.WriteAllText("AuthorResult.txt","SUCCESS: Saved Balloon Gun settings, physical pickup, networked lift with saved InflatedBalloon child, shot visual and hotbar icon.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e) {Debug.LogException(e);File.WriteAllText("AuthorResult.txt",e.ToString());EditorApplication.Exit(1);}
    }
}
