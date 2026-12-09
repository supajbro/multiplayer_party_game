using System;
using System.IO;
using System.Reflection;
using CouchGuys.EditorTools;
using CouchGuys.ProceduralGeneration;
using CouchGuys.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ValidateGameplayLoading
{
    public static void Run()
    {
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var generator = new GameObject("Runtime generator").AddComponent<NeighbourhoodGenerator>();
            var preview = new GameObject("Disposable preview").AddComponent<GeneratedNeighbourhoodRoot>();
            preview.transform.SetParent(generator.transform);
            var authored = new GameObject("Authored scene content");
            authored.transform.SetParent(generator.transform);
            var nested = new GameObject("Nested marker").AddComponent<GeneratedNeighbourhoodRoot>();
            nested.transform.SetParent(authored.transform);
            var manual = new GameObject("Manual world").AddComponent<NeighbourhoodGenerator>();
            typeof(NeighbourhoodGenerator).GetField("m_generateOnStart", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(manual, false);
            var manualPreview = new GameObject("Keep manual preview").AddComponent<GeneratedNeighbourhoodRoot>();
            manualPreview.transform.SetParent(manual.transform);
            var menu = new GameObject("Menu environment").AddComponent<NeighbourhoodGenerator>();
            menu.gameObject.AddComponent<MainMenuEnvironment>();
            var menuPreview = new GameObject("Keep menu preview").AddComponent<GeneratedNeighbourhoodRoot>();
            menuPreview.transform.SetParent(menu.transform);

            new GameplayLoadingBuildProcessor().OnProcessScene(scene, null);
            Check(preview != null, "No mutation outside player build");
            Check(GameplayLoadingBuildProcessor.StripGeneratedPreviews(scene) == 1, "Only owned regenerating preview removed");
            Check(preview == null && authored != null && nested != null && manualPreview != null && menuPreview != null,
                "Authored content, static worlds, nested markers and menu preserved");
            Check(GameplayLoadingBuildProcessor.StripGeneratedPreviews(scene) == 0, "Stripping is idempotent");

            // This scene lives in the isolated validation project. Never save the source project scene.
            scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            var originalGenerators = UnityEngine.Object.FindObjectsByType<NeighbourhoodGenerator>(FindObjectsSortMode.None);
            Check(originalGenerators.Length == 1, "One authored gameplay generator");
            string configuration = EditorJsonUtility.ToJson(originalGenerators[0]);
            int before = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int removed = GameplayLoadingBuildProcessor.StripGeneratedPreviews(scene);
            int after = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Debug.Log($"LOADING actual scene: {removed} preview roots removed; {before} -> {after} transforms.");
            Check(removed > 0 && after < before, "Actual gameplay preview excluded");
            var generators = UnityEngine.Object.FindObjectsByType<NeighbourhoodGenerator>(FindObjectsSortMode.None);
            Check(generators.Length == 1, "Gameplay generator preserved");
            Check(EditorJsonUtility.ToJson(generators[0]) == configuration,
                "All serialized generator settings and references preserved");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/LoadingStrippedValidation.unity");
            Debug.Log($"LOADING serialized scene bytes: {new FileInfo("Assets/Scenes/SampleScene.unity").Length} -> " +
                new FileInfo("Assets/Scenes/LoadingStrippedValidation.unity").Length);
            Debug.Log("LOADING validation passed.");
            EditorApplication.Exit(0);
        }
        catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
        Debug.Log("PASS " + description);
    }
}
