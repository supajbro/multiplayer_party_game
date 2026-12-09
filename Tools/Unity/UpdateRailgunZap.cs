// Explicit batch authoring/validation only. Never runs on import or Play mode.
using System;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class UpdateRailgunZap
{
    const string Folder = "Assets/_Project/Prefabs/Weapons/Railgun/";
    const string Source = "Assets/ThirdParty/Vefects/Zap VFX URP/VFX/Zap/Particles/VFX_Zap_03_Yellow.prefab";

    public static void Author()
    {
        try
        {
            var zap = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Source));
            zap.name = "RailgunZap";
            foreach (var ps in zap.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = false;
                main.stopAction = ParticleSystemStopAction.None;
                // Preserve the vendor's materials, shapes, colours and lifetime curves.
                // Continuous emission fills the gaps between its original single bursts.
                var emission = ps.emission;
                if (emission.enabled && emission.burstCount > 0)
                {
                    var lifetime = main.startLifetime;
                    float shortestLife = lifetime.mode == ParticleSystemCurveMode.TwoConstants
                        ? Mathf.Min(lifetime.constantMin, lifetime.constantMax) : lifetime.constantMax;
                    emission.rateOverTime = 2f / Mathf.Max(.05f, shortestLife);
                }
            }
            var zapPrefab = PrefabUtility.SaveAsPrefabAsset(zap, Folder + "RailgunZap.prefab");
            Object.DestroyImmediate(zap);

            var equipped = PrefabUtility.LoadPrefabContents(Folder + "GnomeRailgunEquipped.prefab");
            var visual = equipped.GetComponent<RailgunVisual>();
            var so = new SerializedObject(visual);
            var old = so.FindProperty("m_firingEffect").objectReferenceValue as ParticleSystem;
            if (old) Object.DestroyImmediate(old.gameObject);
            var muzzle = equipped.GetComponentsInChildren<Transform>(true).Single(t => t.name == "MuzzleSocket");
            // Keep the effect beside the model instance, preserving the imported model hierarchy.
            var effect = (GameObject)PrefabUtility.InstantiatePrefab(zapPrefab, equipped.transform);
            effect.transform.SetPositionAndRotation(muzzle.position, muzzle.rotation);
            effect.transform.localScale = Vector3.one * .18f;
            so.Update();
            so.FindProperty("m_firingEffect").objectReferenceValue = effect.GetComponent<ParticleSystem>();
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(equipped, Folder + "GnomeRailgunEquipped.prefab");
            PrefabUtility.UnloadPrefabContents(equipped);

            // Retain the shot tracer; the sustained zap replaces the old muzzle particles.
            var pulse = PrefabUtility.LoadPrefabContents(Folder + "RailgunPulse.prefab");
            so = new SerializedObject(pulse.GetComponent<RailgunPulse>());
            var sparks = so.FindProperty("m_sparks").objectReferenceValue as ParticleSystem;
            so.FindProperty("m_sparks").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (sparks) Object.DestroyImmediate(sparks.gameObject);
            PrefabUtility.SaveAsPrefabAsset(pulse, Folder + "RailgunPulse.prefab");
            PrefabUtility.UnloadPrefabContents(pulse);
            AssetDatabase.SaveAssets();
            Validate();
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void Validate()
    {
        var report = new System.Text.StringBuilder();
        GameObject instance = null;
        void Check(bool ok, string message)
        {
            report.AppendLine((ok ? "PASS " : "FAIL ") + message);
            if (!ok) throw new Exception(message);
        }
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "RailgunZap.prefab");
            Check(PrefabUtility.GetCorrespondingObjectFromSource(prefab) == AssetDatabase.LoadAssetAtPath<GameObject>(Source), "Saved variant uses VFX_Zap_03_Yellow");
            instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "GnomeRailgunEquipped.prefab"));
            var visual = instance.GetComponent<RailgunVisual>();
            var effect = (ParticleSystem)new SerializedObject(visual).FindProperty("m_firingEffect").objectReferenceValue;
            Check(effect != null, "Equipped railgun has a saved serialized firing effect");
            var systems = effect.GetComponentsInChildren<ParticleSystem>(true);
            Check(systems.Length > 1 && systems.All(p => p.main.loop && !p.main.playOnAwake), "All zap layers loop and stay off at rest");
            var muzzle = instance.GetComponentsInChildren<Transform>(true).Single(t => t.name == "MuzzleSocket");
            Check(Vector3.Distance(effect.transform.position, muzzle.position) < .001f, "Zap is positioned at the muzzle");
            visual.PresentFiring(true);
            Check(systems.Where(p => p.gameObject.activeInHierarchy).All(p => p.isPlaying), "Sustained firing starts every active layer");
            foreach (float time in new[] { .15f, .7f, 1.3f, 2.4f, 4.2f })
            {
                effect.Simulate(time, true, true, false);
                Check(systems.Where(p => p.name == "Zap Add" || p.name == "Flare").All(p => p.particleCount > 0), "Zap still emits after " + time + " seconds");
            }
            visual.PresentFiring(false);
            Check(systems.All(p => !p.isPlaying && p.particleCount == 0), "Release/overheat/empty firing state stops and clears all layers");
            visual.PresentFiring(true);
            Check(systems.Where(p => p.gameObject.activeInHierarchy).All(p => p.isPlaying), "A new burst restarts all active layers");
            instance.SetActive(false);
            Check(systems.All(p => !p.isPlaying && p.particleCount == 0), "Unequip/disable clears the zap");
            File.WriteAllText("Logs/RailgunZapValidation.txt", report.ToString());
            Debug.Log(report.ToString());
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            File.WriteAllText("Logs/RailgunZapValidation.txt", report + "\n" + e);
            Debug.LogException(e); EditorApplication.Exit(1);
        }
        finally { if (instance) Object.DestroyImmediate(instance); }
    }
}
