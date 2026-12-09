using System;
using System.IO;
using CouchGuys.Gameplay.Gnomes;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit batch authoring only. Never runs on import, reload, or Play mode entry.
public static class AuthorGnomeRunSmoke
{
    public const string SmokePath = "Assets/_Project/Prefabs/VFX/GnomeRunSmoke.prefab";
    public const string MaterialPath = "Assets/_Project/Prefabs/VFX/GnomeRunSmoke.mat";
    public const string GnomePath = "Assets/_Project/Prefabs/Enemies/Gnomes/AngryGnome.prefab";
    public static void Run()
    {
        try { Author(); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void Author()
    {
        Directory.CreateDirectory("Assets/_Project/Prefabs/VFX");
        AssetDatabase.Refresh();
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Prefabs/VFX/DragDustPuffs.mat");
            if (source == null) throw new Exception("Existing dust puff material is missing.");
            material = new Material(source) { name = "GnomeRunSmoke" };
            material.SetColor("_Tint", new Color(.95f, .96f, .98f, .78f));
            material.SetColor("_Shade", new Color(.70f, .73f, .78f, 1f));
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        var saved = AssetDatabase.LoadAssetAtPath<GameObject>(SmokePath);
        if (saved == null)
        {
            var root = new GameObject("GnomeRunSmoke");
            var puffs = root.AddComponent<ParticleSystem>();
            puffs.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = puffs.main;
            main.loop = true; main.playOnAwake = false; main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .75f);
            main.startSize = new ParticleSystem.MinMaxCurve(.22f, .34f);
            main.startSpeed = 0f; main.startColor = Color.white;
            main.startRotation = new ParticleSystem.MinMaxCurve(-.18f, .18f);
            main.gravityModifier = 0f; main.maxParticles = 24;
            var emission = puffs.emission; emission.enabled = false;
            var shape = puffs.shape; shape.enabled = false;
            var size = puffs.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .65f, 1f, 1.8f));
            var color = puffs.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.9f, .08f), new GradientAlphaKey(.6f, .45f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = puffs.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var smoke = root.AddComponent<GnomeRunSmoke>();
            var so = new SerializedObject(smoke);
            so.FindProperty("m_puffs").objectReferenceValue = puffs;
            so.ApplyModifiedPropertiesWithoutUndo();
            saved = PrefabUtility.SaveAsPrefabAsset(root, SmokePath);
            Object.DestroyImmediate(root);
        }
        var gnome = PrefabUtility.LoadPrefabContents(GnomePath);
        try
        {
            var so = new SerializedObject(gnome.GetComponent<AngryGnome>());
            var reference = so.FindProperty("m_runSmoke");
            if (reference.objectReferenceValue == null)
            {
                var child = (GameObject)PrefabUtility.InstantiatePrefab(saved, gnome.transform);
                child.transform.localPosition = new Vector3(0f, .12f, -.18f);
                reference.objectReferenceValue = child.GetComponent<GnomeRunSmoke>();
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(gnome, GnomePath);
            }
        }
        finally { PrefabUtility.UnloadPrefabContents(gnome); }
        AssetDatabase.SaveAssets();
    }
}
