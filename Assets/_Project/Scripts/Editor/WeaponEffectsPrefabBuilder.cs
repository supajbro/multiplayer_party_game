using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Editor
{
    /// <summary>Validates saved projectiles without overwriting Inspector customizations.</summary>
    public static class WeaponEffectsPrefabBuilder
    {
        private const string Root = "Assets/_Project/Prefabs/Weapons";
        private const string ProjectileRoot = Root + "/Projectiles";
        private const string EffectRoot = Root + "/Effects";

        [MenuItem("Couch Guys/Validate Weapon Projectiles and Effects")]
        public static void Build()
        {
            foreach (string name in new[] { "Pistol_Bullet", "AssaultRifle_Bullet", "Shotgun_Pellet" })
                VerifyProjectile(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectileRoot + "/" + name + ".prefab"));
            foreach (string name in new[] { "Impact_TerrainGrass", "Impact_WallDust", "Impact_MetalSparks", "Impact_EnemyHit" })
                if (AssetDatabase.LoadAssetAtPath<GameObject>(EffectRoot + "/" + name + ".prefab") == null)
                    throw new UnityException("Missing saved impact: " + name);
            Debug.Log("PASS: saved projectiles validated; no assets rebuilt.");
        }

        public static void BuildFromCommandLine() => Build();

        private static void VerifyProjectile(GameObject prefab)
        {
            if (prefab == null || prefab.GetComponent<WeaponProjectileVisual>() == null ||
                prefab.GetComponent<Collider>() != null || prefab.GetComponent<MeshFilter>()?.sharedMesh == null)
            {
                throw new UnityException(
                    $"Weapon projectile validation failed for {(prefab != null ? prefab.name : "missing prefab")}.");
            }
        }

    }
}
