using System;
using System.IO;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Explicit one-time authoring, invoked only through headless batch mode.
public static class AuthorWoodlandVerge
{
    public static void Run()
    {
        try
        {
            const string prefabs = "Assets/_Project/Prefabs/Environment/WoodlandVerge";
            const string art = "Assets/_Project/Art/Environment/WoodlandVerge";
            const string models = "Assets/_Project/Models/Environment/WoodlandVerge";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabs + "/WoodlandVergeField.prefab") != null)
                throw new Exception("Saved woodland art already exists; edit it instead of rebuilding Inspector customizations.");
            Directory.CreateDirectory(prefabs); Directory.CreateDirectory(art);
            AssetDatabase.Refresh();
            string[] names = { "BroadGrass", "WispyGrass", "SeedGrass", "VergeRock_1", "VergeRock_2" };
            var saved = new GameObject[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string modelPath = models + "/" + names[i] + ".fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.isReadable = false;
                importer.SaveAndReimport();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (model == null) throw new Exception("Missing Blender FBX: " + modelPath);
                var material = new Material(Shader.Find(i < 3 ? "Couch Guys/Suburbs Grass Tuft" : "Couch Guys/Woodland Rock"))
                    { name = names[i], enableInstancing = true };
                if (i < 3)
                {
                    material.SetColor("_BaseColor", new Color(0.25f, 0.34f, 0.08f));
                    material.SetColor("_TipColor", new Color(0.68f, 0.62f, 0.28f));
                    material.SetFloat("_DrawDistance", 125f);
                    material.SetFloat("_FadeHeight", 1.8f);
                }
                else
                {
                    material.SetColor("_BaseColor", i == 3 ? new Color(0.48f, 0.44f, 0.36f) : new Color(0.43f, 0.40f, 0.33f));
                }
                AssetDatabase.CreateAsset(material, art + "/" + names[i] + ".mat");
                var root = new GameObject(names[i]);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                instance.transform.SetParent(root.transform, false);
                foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                var mesh = instance.GetComponentInChildren<MeshFilter>().sharedMesh;
                if (mesh.subMeshCount != 1) throw new Exception("Expected single-material Blender art");
                saved[i] = PrefabUtility.SaveAsPrefabAsset(root, prefabs + "/" + names[i] + ".prefab");
                Object.DestroyImmediate(root);
            }
            var field = new GameObject("WoodlandVergeField", typeof(GeneratedWoodlandVerge));
            var so = new SerializedObject(field.GetComponent<GeneratedWoodlandVerge>());
            var grass = so.FindProperty("m_grassPrefabs"); grass.arraySize = 3;
            for (int i = 0; i < 3; i++) grass.GetArrayElementAtIndex(i).objectReferenceValue = saved[i];
            var rocks = so.FindProperty("m_rockPrefabs"); rocks.arraySize = 2;
            for (int i = 0; i < 2; i++) rocks.GetArrayElementAtIndex(i).objectReferenceValue = saved[i + 3];
            so.FindProperty("m_shrubPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Environment/SuburbsConcept/Suburbs_RoundedShrubs.prefab");
            so.ApplyModifiedPropertiesWithoutUndo();
            var savedField = PrefabUtility.SaveAsPrefabAsset(field, prefabs + "/WoodlandVergeField.prefab");
            Object.DestroyImmediate(field);
            var settings = AssetDatabase.LoadAssetAtPath<WoodlandVergeSettings>(
                "Assets/_Project/Settings/Environment/WoodlandVergeSettings.asset");
            var config = new SerializedObject(settings);
            config.FindProperty("m_fieldPrefab").objectReferenceValue = savedField.GetComponent<GeneratedWoodlandVerge>();
            config.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("Saved three Blender grass clumps, two rocks, and the woodland field prefab.");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
