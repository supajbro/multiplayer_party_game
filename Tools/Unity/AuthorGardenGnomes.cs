// Explicit, one-time batch authoring. Never invoked by import, reload or Play mode.
using System;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Gnomes;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AuthorGardenGnomes
{
    public const string Folder = "Assets/_Project/Prefabs/Environment/Gnomes/";
    public const string Settings = "Assets/_Project/Resources/GardenGnomeSettings.asset";
    static void Ref(Object obj, string property, Object value)
    {var so=new SerializedObject(obj);so.FindProperty(property).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    static void Ensure(string path)
    {if(AssetDatabase.IsValidFolder(path))return;Ensure(Path.GetDirectoryName(path).Replace('\\','/'));AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\','/'),Path.GetFileName(path));}
    public static void Run()
    {
        try
        {
            Ensure(Folder.TrimEnd('/'));Ensure("Assets/_Project/Resources");
            if(File.Exists(Settings)||File.Exists(Folder+"NormalGnome.prefab"))throw new Exception("Gnome assets already exist. Preserve Inspector customizations; author only into a fresh staging directory.");
            var settings=ScriptableObject.CreateInstance<GardenGnomeSettings>();AssetDatabase.CreateAsset(settings,Settings);
            var fractured=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Gnomes/NormalGnome_Fractured.fbx");
            if(!fractured)throw new Exception("Missing fractured normal model");
            var debris=(GameObject)PrefabUtility.InstantiatePrefab(fractured);
            PrefabUtility.UnpackPrefabInstance(debris,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            debris.name="NormalGnome_Fractured";
            var effect=debris.AddComponent<GardenGnomeDebris>();
            var shards=debris.GetComponentsInChildren<MeshFilter>(true);if(shards.Length!=42)throw new Exception("Expected 42 authored shards");
            var so=new SerializedObject(effect);var pieces=so.FindProperty("m_pieces");pieces.arraySize=shards.Length;
            for(int i=0;i<shards.Length;i++)pieces.GetArrayElementAtIndex(i).objectReferenceValue=shards[i].transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            var debrisAsset=PrefabUtility.SaveAsPrefabAsset(debris,Folder+"NormalGnome_Fractured.prefab");Object.DestroyImmediate(debris);
            var root=new GameObject("NormalGnome");var gnome=root.AddComponent<GardenGnome>();
            var body=root.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Gnomes/NormalGnome.fbx");if(!model)throw new Exception("Missing normal model");
            var visual=(GameObject)PrefabUtility.InstantiatePrefab(model,root.transform);visual.name="NormalGnomeVisual";
            var renderers=visual.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            var collider=root.AddComponent<BoxCollider>();collider.center=bounds.center;collider.size=bounds.size;
            Ref(gnome,"m_settings",settings);Ref(gnome,"m_visual",visual);
            so=new SerializedObject(gnome);so.FindProperty("m_hurtboxes").arraySize=1;so.FindProperty("m_hurtboxes").GetArrayElementAtIndex(0).objectReferenceValue=collider;so.ApplyModifiedPropertiesWithoutUndo();
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"NormalGnome.prefab");Object.DestroyImmediate(root);
            Ref(settings,"m_prefab",prefab.GetComponent<GardenGnome>());Ref(settings,"m_fracturedPrefab",debrisAsset.GetComponent<GardenGnomeDebris>());
            AssetDatabase.SaveAssets();
            // The installer appends this exact serialized reference without reserializing other registered prefabs.
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab.GetComponent<NetworkObject>(),out string guid,out long id);
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/GnomeNetworkReference.txt",$"  - {{fileID: {id}, guid: {guid}, type: 3}}\n");
            File.WriteAllText("Logs/GnomeAuthoring.txt","PASS: saved normal network prefab, 42-piece cosmetic fracture prefab and serialized spawn/destruction settings.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
