using System;
using System.Reflection;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ValidateGoldenCouchSpawnSections
{
    const string PrefabPath = "Assets/_Project/Prefabs/Environment/GoldenCouchCatapult.prefab";
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Debug.Log("PASS " + message);
    }

    public static void Run()
    {
        GameObject root = null, source = null;
        GoldenCouchCatapultSettings settings = null;
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var catapult = prefab.GetComponent<GoldenCouchCatapult>();
            foreach (SuburbZone zone in Enum.GetValues(typeof(SuburbZone)))
                Check(catapult.CanSpawnInZone(zone) == (zone == SuburbZone.Easy), "saved default: " + zone);
            root = new GameObject("Spawn section QA");
            var generator = root.AddComponent<NeighbourhoodGenerator>();
            typeof(NeighbourhoodGenerator).GetField("m_generateOnStart", Fields).SetValue(generator, false);
            var region = AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset");
            foreach (int seed in new[] { 72139, 38107, 95123 })
                GenerateAndCheck(generator, region, seed, SuburbZone.Easy);

            // Edit an isolated prefab contents scene, keeping the saved prefab untouched.
            source = PrefabUtility.LoadPrefabContents(PrefabPath);
            settings = Object.Instantiate(Resources.Load<GoldenCouchCatapultSettings>("GoldenCouchCatapultSettings"));
            var config = new SerializedObject(settings);
            config.FindProperty("m_prefab").objectReferenceValue = source;
            config.ApplyModifiedPropertiesWithoutUndo();
            typeof(NeighbourhoodGenerator).GetField("m_catapultSettings", Fields).SetValue(generator, settings);
            var sections = new SerializedObject(source.GetComponent<GoldenCouchCatapult>());
            string[] names = { "m_spawnInEasy", "m_spawnInMedium", "m_spawnInHilly", "m_spawnInOuter" };
            SuburbZone[] zones = { SuburbZone.Easy, SuburbZone.Medium, SuburbZone.Hilly, SuburbZone.Outer };
            for (int index = 0; index < names.Length; index++)
            {
                for (int option = 0; option < names.Length; option++)
                    sections.FindProperty(names[option]).boolValue = index == option;
                sections.ApplyModifiedPropertiesWithoutUndo();
                GenerateAndCheck(generator, region, 72139, zones[index]);
            }
            foreach (string name in names) sections.FindProperty(name).boolValue = false;
            sections.ApplyModifiedPropertiesWithoutUndo();
            generator.Generate(region, 72139);
            Check(generator.LastValidationSucceeded && generator.IsGenerationReady && generator.SpawnedCatapult == null,
                "all sections disabled: valid generation without catapult");
            Debug.Log("Golden couch spawn section validation passed.");
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
        finally
        {
            if (root != null) Object.DestroyImmediate(root);
            if (source != null) PrefabUtility.UnloadPrefabContents(source);
            if (settings != null) Object.DestroyImmediate(settings);
        }
    }

    static void GenerateAndCheck(NeighbourhoodGenerator generator, RegionDefinition region, int seed, SuburbZone expected)
    {
        generator.Generate(region, seed);
        Check(generator.LastValidationSucceeded && generator.IsGenerationReady, "valid generation " + expected + " seed " + seed);
        Check(generator.SpawnedCatapult != null, "catapult spawned");
        Check(generator.GetComponentsInChildren<GoldenCouchCatapult>(true).Length == 1, "exactly one catapult");
        Check(generator.GetProgressionZone(generator.SpawnedCatapult.transform.position) == expected, "spawned in " + expected);
    }
}
