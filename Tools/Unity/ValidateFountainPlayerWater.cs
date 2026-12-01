// Run in an isolated project with this file under Assets/Editor using
// -batchmode -nographics -executeMethod ValidateFountainPlayerWater.Run -quit.
using System;
using System.IO;
using System.Reflection;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ValidateFountainPlayerWater
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/Environment/ParkFountainV2/park_fountain_v2.prefab");
        var root = Object.Instantiate(prefab);
        try
        {
            var effects = root.GetComponentInChildren<FountainPlayerWaterEffects>();
            Check(effects != null, "Saved fountain contains player water controller");
            object Call(string name, params object[] args) => effects.GetType().GetMethod(name, Private).Invoke(effects, args);
            object Field(string name) => effects.GetType().GetField(name, Private).GetValue(effects);
            var splash = (ParticleSystem)Field("m_splashes");
            var ripple = (ParticleSystem)Field("m_ripples");
            Check(splash && ripple && splash != ripple, "Saved particle references resolve");
            var fountain = root.GetComponent<ParkFountain>();
            Check(splash != (ParticleSystem)typeof(ParkFountain).GetField("m_droplets", Private).GetValue(fountain),
                "Player splashes are independent of eruption effects");
            Call("Awake");
            object contact = Activator.CreateInstance(effects.GetType().GetNestedType("Contact", BindingFlags.NonPublic), true);
            var position = contact.GetType().GetField("Position");
            position.SetValue(contact, new Vector3(1f, .5f, 0f));
            Call("Sample", contact, new Vector3(1f, .1f, 0f), 1f, .1f);
            Call("Present", 1.15f);
            Check(splash.particleCount > 0 && ripple.particleCount > 0, "Landing produces visible splash and ripple particles");
            Call("ResetEffects");
            contact.GetType().GetField("Wet").SetValue(contact, true);
            contact.GetType().GetField("NextEmission").SetValue(contact, 0f);
            position.SetValue(contact, new Vector3(1f, .1f, 0f));
            Call("Sample", contact, new Vector3(1.1f, .1f, 0f), 2f, .1f);
            Call("Present", 2.15f);
            Check(splash.particleCount > 0 && ripple.particleCount > 0, "Movement produces splash trail");
            Call("ResetEffects");
            Call("Sample", contact, new Vector3(1.1f, .1f, 0f), 4f, .1f);
            Call("Present", 4.15f);
            Check(splash.particleCount == 0 && ripple.particleCount > 0, "Stationary player produces gentle ripples only");
            Call("ResetEffects");
            Call("Sample", contact, new Vector3(1.1f, 1f, 0f), 6f, .1f);
            Call("Present", 6.15f);
            Check(splash.particleCount == 0 && ripple.particleCount == 0, "Airborne player produces no water reactions");
            Check(!(bool)Call("InWater", new Vector3(2.5f, .1f, 0f)), "Rim is excluded");
            Check(!(bool)Call("InWater", new Vector3(0f, .1f, 0f)), "Central opening is excluded");
            Call("ResetEffects");
            position.SetValue(contact, new Vector3(20f, .1f, 0f));
            Call("Sample", contact, new Vector3(1f, .1f, 0f), 8f, .1f);
            Call("Present", 8.15f);
            Check(splash.particleCount == 0, "Teleport corrections do not create exaggerated splashes");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/FountainPlayerWaterResults.txt", "PASS: saved references, independent effects, landing, movement, idle, airborne, basin limits and teleports.\n");
            Debug.Log("Fountain player water validation passed.");
        }
        finally { Object.DestroyImmediate(root); }
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Debug.Log("PASS: " + message);
    }
}
