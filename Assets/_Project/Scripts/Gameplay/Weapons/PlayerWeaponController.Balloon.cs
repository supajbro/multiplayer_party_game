using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed partial class PlayerWeaponController
    {
        [Header("Balloon Gun")]
        [SerializeField] private BalloonGunSettings m_balloonSettings;
        public BalloonGunSettings BalloonGunDefinition => m_balloonSettings;

        private void EnsureBalloonModel()
        {
            m_balloonSettings ??= Resources.Load<BalloonGunSettings>(BalloonGunSettings.ResourcesPath);
            int index = (int)PlayerWeaponType.BalloonGun;
            m_weaponModels[index] ??= FindDescendant(transform, "Weapon_BalloonGun");
            if (m_wheelieSettings != null || m_weaponModels[index] != null || m_balloonSettings?.EquippedPrefab == null) return;
            Transform mount = m_weaponModels[(int)PlayerWeaponType.GrappleGun];
            if (mount == null) return;
            var model = Instantiate(m_balloonSettings.EquippedPrefab, mount.parent, false).transform;
            model.name = "Weapon_BalloonGun";
            model.localPosition = mount.localPosition;
            model.localRotation = mount.localRotation;
            Vector3 scale = mount.parent.lossyScale;
            model.localScale = new Vector3(1f / Mathf.Max(.0001f, Mathf.Abs(scale.x)),
                1f / Mathf.Max(.0001f, Mathf.Abs(scale.y)), 1f / Mathf.Max(.0001f, Mathf.Abs(scale.z)));
            m_weaponModels[index] = model;
            m_muzzles[index] = FindDescendant(model, "MuzzleSocket");
        }

        private Vector3[] ResolveBalloonHitServer(Vector3 origin, Vector3 direction, WeaponDefinition weapon,
            out Vector3[] normals, out byte[] surfaces)
        {
            normals = new Vector3[1]; surfaces = new byte[1];
            Vector3 end = origin + direction * weapon.Range;
            if (TryGetNearestNonSelfHit(origin, direction, weapon.Range, out RaycastHit hit))
            {
                end = hit.point; normals[0] = hit.normal;
                // Non-damaging toy feedback, including when a wall blocks the shot.
                surfaces[0] = (byte)WeaponImpactSurface.Terrain;
                BalloonLiftEffect.TryApplyServer(hit.collider, NetworkObject, m_balloonSettings);
            }
            return new[] { end };
        }
    }
}
