// Explicit headless validation; does not save or rebuild project assets.
using System;
using System.IO;
using System.Reflection;
using CouchGuys.Gameplay.Couch;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CouchGrabPointValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Debug.Log("PASS: " + message);
    }

    public static void Run()
    {
        GameObject instance = null, custom = null, fallback = null, legacy = null;
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab");
            instance = Object.Instantiate(prefab);
            var couch = instance.GetComponent<CouchCarryController>();
            var points = instance.GetComponentsInChildren<CouchCarryPoint>();
            var defaults = new Vector3[4];
            foreach (var point in points)
            {
                // Exercise preservation of Inspector edits, rather than hardcoded defaults.
                point.transform.localPosition += new Vector3(.07f, .02f, .04f);
                defaults[point.PointIndex] = point.transform.localPosition;
            }
            instance.transform.SetPositionAndRotation(new Vector3(4, 2, -7), Quaternion.Euler(0, 57, 0));
            instance.transform.localScale = Vector3.one * 1.3f;
            points[0].transform.parent.localPosition = new Vector3(.2f, 0, -.1f);

            custom = new GameObject("Custom visual");
            var profile = custom.AddComponent<CouchVisualBounds>();
            var data = new SerializedObject(profile);
            data.FindProperty("m_overrideGrabPoints").boolValue = true;
            var fields = new[] { "m_frontLeftGrabPosition", "m_frontRightGrabPosition", "m_rearLeftGrabPosition", "m_rearRightGrabPosition" };
            var positions = new[] { new Vector3(-1.3f, .4f, -.7f), new Vector3(1.3f, .4f, -.7f),
                new Vector3(-1.3f, .4f, 1.2f), new Vector3(1.3f, .4f, .7f) };
            for (int i = 0; i < 4; i++) data.FindProperty(fields[i]).vector3Value = positions[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            Check(!profile.TryGetGrabPosition(-1, out _) && !profile.TryGetGrabPosition(4, out _), "Invalid indices rejected");
            fallback = new GameObject("Default visual");
            var fallbackProfile = fallback.AddComponent<CouchVisualBounds>();
            Check(!fallbackProfile.TryGetGrabPosition(0, out _), "New profiles default to shared positions");
            legacy = new GameObject("Legacy visual without profile");
            typeof(CouchCarryController).GetField("m_modelPrefabs", Private).SetValue(couch, new[] { custom, fallback, legacy });
            var apply = typeof(CouchCarryController).GetMethod("ApplyModelVariant", Private);
            var visual = typeof(CouchCarryController).GetField("m_modelInstance", Private);
            foreach (int variant in new[] { 0, 1, 0, 2 })
            {
                // Edit-mode cleanup between swaps; runtime uses deferred Destroy as usual.
                if (visual.GetValue(couch) is GameObject old) Object.DestroyImmediate(old);
                visual.SetValue(couch, null);
                apply.Invoke(couch, new object[] { variant });
                foreach (var point in points)
                {
                    int index = point.PointIndex;
                    Vector3 expected = variant == 0 ? instance.transform.TransformPoint(positions[index]) :
                        point.transform.parent.TransformPoint(defaults[index]);
                    Check(Vector3.Distance(point.transform.position, expected) < .0001f,
                        $"Variant {variant}, point {index}: " + (variant == 0 ? "model override applied" : "authored default restored"));
                }
            }
            Directory.CreateDirectory("Artifacts/CouchGrabPoints");
            File.WriteAllText("Artifacts/CouchGrabPoints/Validation.txt", "PASS: opt-in defaults, invalid indices, four overrides, transformed parents, repeated model switches, fallback profiles and legacy models.\n");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        finally
        {
            if (instance != null) Object.DestroyImmediate(instance);
            if (custom != null) Object.DestroyImmediate(custom);
            if (fallback != null) Object.DestroyImmediate(fallback);
            if (legacy != null) Object.DestroyImmediate(legacy);
        }
    }
}
