// Copy into an isolated project's Assets/Editor and run headlessly with
// -batchmode -nographics -executeMethod ValidateFountainRewards.Run -quit.
using System;
using System.Reflection;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEngine;

public static class ValidateFountainRewards
{
    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/Environment/ParkFountainV2/park_fountain_v2.prefab");
        Check(prefab != null, "Saved fountain prefab loads");
        var fountain = prefab.GetComponent<ParkFountain>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var field = typeof(ParkFountain).GetField("m_rewards", flags);
        var select = typeof(ParkFountain).GetMethod("SelectReward", flags);
        var entries = (ParkFountain.RewardEntry[])field.GetValue(fountain);
        ParkFountain.RewardEntry Sample(float roll) =>
            (ParkFountain.RewardEntry)select.Invoke(fountain, new object[] { roll });
        Check(entries.Length == 7, "All seven original rewards are serialized");
        try
        {
            var counts = new int[entries.Length];
            for (int i = 0; i < 10000; i++)
            {
                var chosen = Sample((i + .5f) / 10000f);
                int index = Array.IndexOf(entries, chosen);
                Check(index >= 0, "Every roll selects a configured item");
                counts[index]++;
            }
            for (int i = 0; i < entries.Length; i++)
                Check(counts[i] == (i < 3 ? 3000 : 250), "Exact configured probability for entry " + i);
            Check(Sample(0) == entries[0] && Sample(1) == entries[6], "Random endpoints select valid rewards");

            var enabled = new ParkFountain.RewardEntry { Kind = ParkFountain.RewardKind.Weapon,
                Weapon = PlayerWeaponType.GrappleGun, DropWeight = 7 };
            field.SetValue(fountain, new[] { null,
                new ParkFountain.RewardEntry { DropWeight = 100 }, // Missing healing asset.
                new ParkFountain.RewardEntry { Kind = ParkFountain.RewardKind.Weapon, DropWeight = 0 },
                new ParkFountain.RewardEntry { Kind = ParkFountain.RewardKind.Weapon, DropWeight = -1 },
                new ParkFountain.RewardEntry { Kind = ParkFountain.RewardKind.Weapon, DropWeight = float.NaN },
                new ParkFountain.RewardEntry { Kind = ParkFountain.RewardKind.Weapon, DropWeight = float.PositiveInfinity },
                new ParkFountain.RewardEntry { Kind = ParkFountain.RewardKind.Weapon,
                    Weapon = (PlayerWeaponType)255, DropWeight = 100 }, enabled });
            Check(Sample(0) == enabled && Sample(.5f) == enabled && Sample(1) == enabled,
                "Invalid and disabled entries cannot become accidental weapon drops");
            field.SetValue(fountain, Array.Empty<ParkFountain.RewardEntry>());
            Check(Sample(.5f) == null, "Empty table produces no reward");
            field.SetValue(fountain, null);
            Check(Sample(.5f) == null, "Unset table produces no reward");
        }
        finally { field.SetValue(fountain, entries); }
        Debug.Log("FOUNTAIN REWARDS PASS: 90% healing, 10% weapons; all entries, endpoints and invalid tables verified.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
