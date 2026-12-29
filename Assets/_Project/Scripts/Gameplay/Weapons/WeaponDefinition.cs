using System;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    [Serializable]
    public sealed class WeaponDefinition
    {
        [SerializeField] private PlayerWeaponType m_type;
        [SerializeField] private string m_displayName = "Weapon";
        [SerializeField] private bool m_automatic;
        [SerializeField, Min(0.02f)] private float m_fireInterval = 0.3f;
        [SerializeField, Min(1f)] private float m_range = 40f;
        [SerializeField, Min(1)] private int m_pellets = 1;
        [SerializeField, Min(0f)] private float m_spreadDegrees = 1f;
        [SerializeField, Min(0f)] private float m_damagePerPellet = 20f;
        [SerializeField, Range(0f, 1f)] private float m_minimumDamageMultiplier = 1f;
        [SerializeField, Range(0f, 1f)] private float m_falloffStart = 0.5f;
        [SerializeField, Min(0f)] private float m_recoil = 5f;
        [SerializeField, Min(1)] private int m_magazineCapacity = 12;
        [SerializeField, Min(0)] private int m_startingReserve = 60;
        [SerializeField, Min(0.05f)] private float m_reloadDuration = 1.25f;
        [SerializeField, Min(0f)] private float m_knockback = 3f;

        [Header("Reticle")]
        [SerializeField] private ReticleSettings m_reticleSettings;

        [Header("Grapple (Range and Fire Interval above set maximum range and cooldown)")]
        [SerializeField, Min(0f)] private float m_pullForce = 45f;
        [SerializeField, Min(0f)] private float m_pullSpeed = 12f;
        public float PullForce => m_pullForce;
        public float PullSpeed => m_pullSpeed;

        [Header("Gnome Railgun - energy and heat (no reload)")]
        [SerializeField, Min(.05f)] private float m_chargeTime = 2.5f;
        [SerializeField, Min(1)] private int m_energyCapacity = 100;
        [SerializeField, Min(1)] private int m_energyPerShot = 20;
        [SerializeField, Min(.01f)] private float m_heatPerShot = 36f;
        [SerializeField, Min(.01f)] private float m_maximumHeat = 100f;
        [SerializeField, Min(0f)] private float m_coolingRate = 18f;
        [SerializeField, Range(0f, .95f)] private float m_overheatRecoveryFraction = .35f;
        public float ChargeTime => Mathf.Max(.05f, m_chargeTime);
        public int EnergyCapacity => Mathf.Max(1, m_energyCapacity);
        public int EnergyPerShot => Mathf.Clamp(m_energyPerShot, 1, EnergyCapacity);
        public float HeatPerShot => Mathf.Max(.01f, m_heatPerShot);
        public float MaximumHeat => Mathf.Max(.01f, m_maximumHeat);
        public float CoolingRate => Mathf.Max(0f, m_coolingRate);
        public float OverheatRecoveryFraction => Mathf.Clamp(m_overheatRecoveryFraction, 0f, .95f);

        [Header("Rocket Launcher")]
        [SerializeField, Min(0f)] private float m_explosionDamage = 80f;
        [SerializeField, Min(0.1f), Tooltip("Blast damage radius in world metres. Rocket explosion visuals scale automatically to this radius.")]
        private float m_explosionRadius = 5f;
        [SerializeField, Min(0.01f)] private float m_projectileCollisionRadius = 0.09f;
        [SerializeField, Min(0f)] private float m_explosionUpwardForce = 10f;
        public float ExplosionDamage => m_explosionDamage;
        public float ExplosionRadius => m_explosionRadius;
        public float ProjectileCollisionRadius => m_projectileCollisionRadius;
        public float ExplosionUpwardForce => m_explosionUpwardForce;

        [Header("Projectile Visuals")]
        [SerializeField] private GameObject m_bulletPrefab;
        [SerializeField, Min(1f)] private float m_bulletSpeed = 70f;
        [SerializeField, Min(0.05f)] private float m_bulletLifetime = 1f;
        [SerializeField] private Vector3 m_bulletSize = new(0.07f, 0.07f, 0.28f);
        [SerializeField] private Color m_bulletColour = new(1f, 0.72f, 0.12f, 1f);
        [SerializeField, Min(0.001f)] private float m_trailWidth = 0.025f;
        [SerializeField] private Color m_trailColour = new(1f, 0.55f, 0.08f, 0.85f);

        [Header("Shot Feedback")]
        [SerializeField] private GameObject m_muzzleFlashPrefab;
        [SerializeField] private GameObject m_shellEjectionPrefab;
        [SerializeField, Min(0f)] private float m_recoilDistance = 0.035f;
        [SerializeField, Min(0f)] private float m_cameraShake = 0.04f;
        [SerializeField, Range(0.25f, 3f)] private float m_impactScale = 1f;

        public PlayerWeaponType Type => m_type;
        public string DisplayName => m_displayName;
        public bool Automatic => m_automatic;
        public float FireInterval => m_fireInterval;
        public float Range => m_range;
        public int Pellets => m_pellets;
        public float SpreadDegrees => m_spreadDegrees;
        public float DamagePerPellet => m_damagePerPellet;
        public float Recoil => m_recoil;
        public int MagazineCapacity => m_magazineCapacity;
        public int StartingReserve => m_startingReserve;
        public float ReloadDuration => m_reloadDuration;
        public float Knockback => m_knockback;
        public ReticleSettings ReticleSettings => m_reticleSettings;
        public GameObject BulletPrefab => m_bulletPrefab;
        public float BulletSpeed => m_bulletSpeed;
        public float BulletLifetime => m_bulletLifetime;
        public Vector3 BulletSize => m_bulletSize;
        public Color BulletColour => m_bulletColour;
        public float TrailWidth => m_trailWidth;
        public Color TrailColour => m_trailColour;
        public GameObject MuzzleFlashPrefab => m_muzzleFlashPrefab;
        public GameObject ShellEjectionPrefab => m_shellEjectionPrefab;
        public float RecoilDistance => m_recoilDistance;
        public float CameraShake => m_cameraShake;
        public float ImpactScale => m_impactScale;

        public float DamageAtDistance(float distance)
        {
            float falloff = Mathf.InverseLerp(m_range * m_falloffStart, m_range, distance);
            return m_damagePerPellet * Mathf.Lerp(1f, m_minimumDamageMultiplier, falloff);
        }

        public static WeaponDefinition[] CreateDefaults()
        {
            return new[]
            {
                Create(PlayerWeaponType.Pistol, "Pistol", false, 0.42f, 45f, 1, 0.8f, 28f, 0.8f, 0.72f, 8f, 12, 60, 1.25f, 2.5f, 75f, new Vector3(0.065f, 0.065f, 0.24f), 0.035f, 0.045f, 1f),
                Create(PlayerWeaponType.AssaultRifle, "Assault Rifle", true, 0.095f, 55f, 1, 1.8f, 12f, 0.65f, 0.55f, 3f, 30, 120, 1.8f, 1.5f, 105f, new Vector3(0.045f, 0.045f, 0.34f), 0.018f, 0.022f, 0.8f),
                Create(PlayerWeaponType.Shotgun, "Shotgun", false, 0.9f, 28f, 9, 7.5f, 11f, 0.22f, 0.3f, 14f, 6, 36, 2.2f, 12f, 62f, new Vector3(0.055f, 0.055f, 0.055f), 0.075f, 0.1f, 1.5f),
                Create(PlayerWeaponType.GrappleGun, "Grapple Gun", false, 0.4f, 30f, 1, 0f, 0f, 1f, 1f, 0f, 1, 0, 1f, 0f, 70f, Vector3.one, 0f, 0f, 1f),
                Create(PlayerWeaponType.RocketLauncher, "Rocket Launcher", false, 1.5f, 150f, 1, 0f, 60f, 1f, 1f, 12f, 1, 5, 2.5f, 24f, 25f, new Vector3(.14f, .14f, .55f), .09f, .11f, 1f),
                Create(PlayerWeaponType.BaseballBat, "Baseball Bat", false, 2f, 1.8f, 1, 0f, 5f, 1f, 1f, 0f, 1, 0, 1f, 24f, 1f, Vector3.one, 0f, 0f, 1f)
            };
        }

        public static WeaponDefinition CreateBalloonGun() =>
            Create(PlayerWeaponType.BalloonGun, "Balloon Gun", false, .65f, 45f, 1, 0f, 0f,
                1f, 1f, 3f, 6, 30, 1.5f, 0f, 45f, new Vector3(.06f,.06f,.12f), .025f, .025f, .5f);

        internal static WeaponDefinition CreateGrillnade(GrillnadeSettings settings) => new WeaponDefinition
        {
            m_type = PlayerWeaponType.Grillnade, m_displayName = "Grillnade",
            m_magazineCapacity = 1, m_startingReserve = 0, m_damagePerPellet = 0,
            m_explosionDamage = settings.Damage, m_explosionRadius = settings.Radius,
            m_projectileCollisionRadius = settings.BodyRadius, m_knockback = settings.Push,
            m_explosionUpwardForce = settings.Lift
        };

        public static WeaponDefinition CreateGnomeRailgun() =>
            Create(PlayerWeaponType.GnomeRailgun, "Gnome Railgun", true, .18f, 120f, 1, 0f, 180f,
                1f, 1f, 12f, 100, 0, 1f, 24f, 700f, new Vector3(.1f,.1f,.8f), .065f, .075f, 1.4f);

        private static WeaponDefinition Create(PlayerWeaponType type, string name, bool automatic,
            float interval, float range, int pellets, float spread, float damage,
            float minimumDamage, float falloffStart, float recoil, int magazine,
            int reserve, float reload, float knockback, float bulletSpeed, Vector3 bulletSize,
            float recoilDistance, float cameraShake, float impactScale)
        {
            return new WeaponDefinition
            {
                m_type = type, m_displayName = name, m_automatic = automatic,
                m_fireInterval = interval, m_range = range, m_pellets = pellets,
                m_spreadDegrees = spread, m_damagePerPellet = damage,
                m_minimumDamageMultiplier = minimumDamage, m_falloffStart = falloffStart,
                m_recoil = recoil, m_magazineCapacity = magazine,
                m_startingReserve = reserve, m_reloadDuration = reload,
                m_knockback = knockback, m_bulletSpeed = bulletSpeed, m_bulletSize = bulletSize,
                m_recoilDistance = recoilDistance, m_cameraShake = cameraShake, m_impactScale = impactScale,
                m_bulletLifetime = type == PlayerWeaponType.RocketLauncher ? 6f : 1f
            };
        }
    }
}
