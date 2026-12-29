using System.Collections.Generic;
using FishNet;
using CouchGuys.Gameplay.Healing;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Component.Transforming;
using CouchGuys.Gameplay.Sled;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.Gameplay.Weapons
{
    public struct SledPickupAttachment
    {
        public NetworkObject Sled;
        public int Slot;
        public Vector3 ReleasePosition;
        public Quaternion ReleaseRotation;
    }

    /// <summary>One server-owned physical weapon. Claims are serialized on the server.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(NetworkObject))]
    public sealed partial class WeaponPickup : NetworkBehaviour
    {
        internal static readonly HashSet<WeaponPickup> ActivePickups = new();
        private bool m_enemyDrop;
        internal bool AvailableEnemyDrop => m_enemyDrop && IsSpawned && CanBePickedUp &&
            !m_guidedThrow && !m_fountainDropping.Value && MountedSled == null;
        internal static event System.Action<Vector3, Scene> FountainRewardSpawnedClient;
        private void OnEnable() => ActivePickups.Add(this);
        private void OnDisable() => ActivePickups.Remove(this);

        [SerializeField] private PlayerWeaponType m_weaponType;
        [SerializeField] private HealingItemSettings m_healingItem;
        [SerializeField, Range(0f, .35f)] private float m_pickupPopSeconds = .16f;
        [Tooltip("Optional downed flyer. Its jetpack is collectible only after landing; the body remains for cleanup.")]
        [SerializeField] private CouchGuys.Gameplay.Enemies.JetpackFlyerController m_jetpackRecoverySource;
        [Header("Sled Cargo")]
        [SerializeField] private bool m_allowSledStorage = true;
        [SerializeField] private Vector3 m_sledPositionOffset;
        [SerializeField] private Vector3 m_sledRotationOffset;
        private readonly SyncVar<SledPickupAttachment> m_sledAttachment = new();
        private readonly SyncVar<bool> m_fountainDropping = new();
        private float m_fountainLandingY;
        private float m_fountainFallSpeed;
        private bool m_fountainFloating;
        private Vector3 m_fountainFloatCentre;
        private Vector3 m_fountainFloatOffset;
        private float m_fountainFloatAge;
        private float m_fountainBobHeight;
        private float m_fountainOrbitSpeed;
        private Quaternion m_fountainFloatRotation;
        private SledController m_appliedSled;
        private Rigidbody m_body;
        public SledController MountedSled => m_sledAttachment.Value.Sled != null
            ? m_sledAttachment.Value.Sled.GetComponent<SledController>() : null;
        internal int SledSlot => m_sledAttachment.Value.Slot;
        public HealingItemSettings HealingSettings => m_healingItem;
        private float m_jetpackFuel = -1f;
        private float m_jetpackReadyAt;
        private int m_magazine = -1;
        private int m_reserve = -1;
        private bool m_claimed;
        private float m_railgunHeat;
        private bool m_railgunOverheated;
        public bool CanBePickedUp => !m_claimed && (m_jetpackRecoverySource == null || m_jetpackRecoverySource.CanRecover);
        public Vector3 InteractionPosition => m_jetpackRecoverySource != null ? m_jetpackRecoverySource.InteractionPosition : transform.position;
        public string DisplayName => m_healingItem != null ? m_healingItem.DisplayName : m_weaponType == PlayerWeaponType.GnomeRailgun ? "Gnome Railgun" : m_weaponType == PlayerWeaponType.BalloonGun ? "Balloon Gun" : m_weaponType == PlayerWeaponType.BaseballBat ? "Baseball Bat" : m_weaponType == PlayerWeaponType.RocketLauncher ? "Rocket Launcher" :
            m_weaponType == PlayerWeaponType.GrappleGun ? "Grapple Gun" :
            m_weaponType == PlayerWeaponType.AssaultRifle ? "Assault Rifle" : m_weaponType.ToString();

        private void Awake()
        {
            m_body = GetComponent<Rigidbody>();
            m_sledAttachment.OnChange += OnSledAttachmentChanged;
            m_fountainDropping.OnChange += OnFountainDroppingChanged;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized) m_body.isKinematic = true;
            if (IsServerInitialized && (m_fountainDropping.Value || m_fountainFloating))
                ConfigureFountainMotion();
            if (m_fountainDropping.Value) m_body.detectCollisions = false;
            if (MountedSled != null) ApplySledAttachment(false);
        }

        private void OnDestroy()
        {
            m_sledAttachment.OnChange -= OnSledAttachmentChanged;
            m_fountainDropping.OnChange -= OnFountainDroppingChanged;
            if (m_appliedSled != null) m_appliedSled.ForgetWeapon(this);
        }

        public override void OnStopServer()
        {
            if (m_appliedSled != null) m_appliedSled.ForgetWeapon(this);
            m_appliedSled = null;
            base.OnStopServer();
        }

        public override void OnStopClient()
        {
            if (m_appliedSled != null) m_appliedSled.ForgetWeapon(this);
            m_appliedSled = null;
            transform.SetParent(null, true);
            base.OnStopClient();
        }

        private void LateUpdate()
        {
            if (IsServerInitialized && m_weaponType == PlayerWeaponType.GnomeRailgun && m_railgunHeat > 0f)
            {
                var weapon = Resources.Load<GnomeRailgunSettings>(GnomeRailgunSettings.ResourcesPath)?.Weapon;
                if (weapon != null)
                {
                    m_railgunHeat = Mathf.MoveTowards(m_railgunHeat, 0f, weapon.CoolingRate * Time.deltaTime);
                    if (m_railgunHeat <= weapon.MaximumHeat * weapon.OverheatRecoveryFraction) m_railgunOverheated = false;
                }
            }
            // Also retries attachment if the sled spawns after this pickup on a late joiner.
            if (MountedSled != null) ApplySledAttachment(false);
        }

        private void OnSledAttachmentChanged(SledPickupAttachment previous, SledPickupAttachment next, bool asServer) =>
            ApplySledAttachment(true);

        private void ApplySledAttachment(bool applyReleasePose)
        {
            var sled = MountedSled;
            if (m_appliedSled != null && m_appliedSled != sled) m_appliedSled.ForgetWeapon(this);
            m_appliedSled = sled;
            Transform anchor = sled != null ? sled.GetWeaponAnchor(SledSlot) : null;
            var networkTransform = GetComponent<NetworkTransform>();
            if (networkTransform != null)
            {
                networkTransform.SetSynchronizePosition(anchor == null);
                networkTransform.SetSynchronizeRotation(anchor == null);
            }
            if (anchor != null)
            {
                if (!m_body.isKinematic)
                {
                    m_body.linearVelocity = Vector3.zero;
                    m_body.angularVelocity = Vector3.zero;
                }
                m_body.isKinematic = true;
                transform.SetParent(anchor, false);
                transform.localPosition = m_sledPositionOffset;
                transform.localRotation = Quaternion.Euler(m_sledRotationOffset);
                sled.RegisterWeapon(this);
            }
            else
            {
                transform.SetParent(null, true);
                if (applyReleasePose)
                    transform.SetPositionAndRotation(m_sledAttachment.Value.ReleasePosition, m_sledAttachment.Value.ReleaseRotation);
                m_body.isKinematic = !IsServerInitialized;
            }
        }

        [Server]
        internal bool MountOnSledServer(SledController sled, int slot)
        {
            if (!IsServerInitialized || !IsSpawned || !m_allowSledStorage || m_claimed || m_guidedThrow ||
                m_fountainDropping.Value || MountedSled != null ||
                sled == null || !sled.HasCargoSpace || sled.GetWeaponAnchor(slot) == null) return false;
            EndFountainFloat();
            m_sledAttachment.Value = new SledPickupAttachment { Sled = sled.NetworkObject, Slot = slot };
            ApplySledAttachment(false);
            return true;
        }

        [Server]
        internal void UnmountFromSledServer()
        {
            var sled = MountedSled;
            if (sled == null) return;
            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;
            m_sledAttachment.Value = new SledPickupAttachment { Slot = -1, ReleasePosition = position, ReleaseRotation = rotation };
            ApplySledAttachment(true);
            m_body.linearVelocity = sled.SledRigidbody.GetPointVelocity(position);
            GetComponent<NetworkTransform>()?.Teleport();
        }

        internal static GameObject ResolvePickupPrefab(PlayerWeaponType type)
        {
            return type == PlayerWeaponType.Grillnade ? GrillnadeSettings.Load()?.Pickup :
                type == PlayerWeaponType.GnomeRailgun
                ? Resources.Load<GnomeRailgunSettings>(GnomeRailgunSettings.ResourcesPath)?.PickupPrefab
                : type == PlayerWeaponType.BalloonGun
                ? Resources.Load<BalloonGunSettings>(BalloonGunSettings.ResourcesPath)?.PickupPrefab
                : type == PlayerWeaponType.Jetpack
                ? Resources.Load<JetpackSettings>(JetpackSettings.ResourcesPath)?.PickupPrefab
                : type == PlayerWeaponType.BaseballBat
                ? Resources.Load<BaseballBatAssets>(BaseballBatAssets.ResourcesPath)?.PickupPrefab
                : type == PlayerWeaponType.RocketLauncher
                ? Resources.Load<RocketLauncherAssets>("Weapons/RocketLauncherAssets")?.PickupPrefab
                : Resources.Load<GameObject>($"WeaponPickups/{type}");
        }

        private static WeaponPickup InstantiateWeapon(PlayerWeaponType type, Vector3 position, Quaternion rotation)
        {
            GameObject prefab = ResolvePickupPrefab(type);
            if (prefab == null) { Debug.LogError($"Missing weapon pickup prefab: {type}"); return null; }
            return Instantiate(prefab, position, rotation).GetComponent<WeaponPickup>();
        }

        public static WeaponPickup SpawnServer(PlayerWeaponType type, Vector3 position, Quaternion rotation,
            Vector3 velocity, int magazine = -1, int reserve = -1,
            float jetpackFuel = -1f, float jetpackReadyAt = 0f, float railgunHeat = 0f, bool railgunOverheated = false,
            Scene scene = default, bool enemyDrop = false)
        {
            if (!InstanceFinder.IsServerStarted) return null;
            WeaponPickup pickup = InstantiateWeapon(type, position, rotation);
            if (pickup == null) return null;
            pickup.m_enemyDrop = enemyDrop;
            pickup.m_jetpackFuel = jetpackFuel;
            pickup.m_jetpackReadyAt = jetpackReadyAt;
            pickup.m_magazine = magazine;
            pickup.m_reserve = reserve;
            pickup.m_railgunHeat = railgunHeat; pickup.m_railgunOverheated = railgunOverheated;
            if (scene.IsValid() && scene.isLoaded) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pickup.gameObject, scene);
            InstanceFinder.ServerManager.Spawn(pickup.NetworkObject);
            pickup.GetComponent<Rigidbody>().linearVelocity = velocity;
            return pickup;
        }

        internal static void DropIntoFountainServer(PlayerWeaponType type, HealingItemSettings healing,
            Vector3 surface, Scene scene, Vector3 fountainPosition, float bobHeight, float orbitSpeed)
        {
            if (!InstanceFinder.IsServerStarted) return;
            Vector3 start = surface + Vector3.up * 12f;
            Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            WeaponPickup pickup = healing != null
                ? (healing.PickupPrefab != null ? Instantiate(healing.PickupPrefab, start, rotation) : null)
                : InstantiateWeapon(type, start, rotation);
            if (pickup == null) return;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pickup.gameObject, scene);
            Collider shape = pickup.GetComponent<Collider>();
            float clearance = shape != null ? Mathf.Max(0f, start.y - shape.bounds.min.y) : 0f;
            // Keep the entire visible model above the water, even when its pivot is off-centre.
            foreach (Renderer renderer in pickup.GetComponentsInChildren<Renderer>())
                clearance = Mathf.Max(clearance, start.y - renderer.bounds.min.y);
            pickup.m_fountainLandingY = surface.y + clearance + .035f;
            pickup.m_fountainFloatCentre = new Vector3(fountainPosition.x, pickup.m_fountainLandingY, fountainPosition.z);
            pickup.m_fountainFloatOffset = new Vector3(surface.x - fountainPosition.x, 0f, surface.z - fountainPosition.z);
            pickup.m_fountainBobHeight = bobHeight;
            pickup.m_fountainOrbitSpeed = orbitSpeed;
            pickup.m_fountainFloatRotation = rotation;
            pickup.m_fountainFallSpeed = 2f;
            pickup.m_fountainDropping.Value = true;
            InstanceFinder.ServerManager.Spawn(pickup.NetworkObject);
            // The existing server-authoritative NetworkTransform replicates the fall and its final pose.
            pickup.ConfigureFountainMotion();
            pickup.m_body.detectCollisions = false;
            pickup.PlayFountainRewardSoundObserversRpc(fountainPosition);
        }

        // An unbuffered spawn event avoids replaying the sound for late joiners.
        [ObserversRpc]
        private void PlayFountainRewardSoundObserversRpc(Vector3 fountainPosition) =>
            FountainRewardSpawnedClient?.Invoke(fountainPosition, gameObject.scene);

        private void OnFountainDroppingChanged(bool previous, bool dropping, bool asServer) =>
            m_body.detectCollisions = !dropping;

        private void StepFountainDrop()
        {
            ConfigureFountainMotion();
            m_fountainFallSpeed += 12f * Time.fixedDeltaTime;
            Vector3 point = m_body.position;
            point.y = Mathf.Max(m_fountainLandingY, point.y - m_fountainFallSpeed * Time.fixedDeltaTime);
            m_body.MovePosition(point);
            if (point.y <= m_fountainLandingY)
            {
                m_fountainFloating = true;
                m_fountainFloatAge = 0f;
                m_fountainDropping.Value = false;
            }
        }

        private void StepFountainFloat()
        {
            ConfigureFountainMotion();
            m_fountainFloatAge += Time.fixedDeltaTime;
            Quaternion orbit = Quaternion.Euler(0f, m_fountainFloatAge * m_fountainOrbitSpeed, 0f);
            m_body.MovePosition(m_fountainFloatCentre + orbit * m_fountainFloatOffset +
                Vector3.up * (Mathf.Sin(m_fountainFloatAge * 2f) * m_fountainBobHeight));
            m_body.MoveRotation(orbit * m_fountainFloatRotation);
        }

        private void ConfigureFountainMotion()
        {
            // NetworkTransform configures server bodies as dynamic during client/ownership callbacks.
            // Fountain motion owns this body until pickup, sled storage or recycling takes over.
            if (!m_body.isKinematic) m_body.isKinematic = true;
            if (m_body.interpolation != RigidbodyInterpolation.Interpolate)
                m_body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void EndFountainFloat()
        {
            if (!m_fountainFloating) return;
            m_fountainFloating = false;
            m_body.isKinematic = false;
        }

        public static WeaponPickup SpawnHealingServer(HealingItemSettings settings, Vector3 position,
            Quaternion rotation, Vector3 velocity)
        {
            if (!InstanceFinder.IsServerStarted || settings == null || settings.PickupPrefab == null) return null;
            var pickup = Instantiate(settings.PickupPrefab, position, rotation);
            InstanceFinder.ServerManager.Spawn(pickup.NetworkObject);
            pickup.GetComponent<Rigidbody>().linearVelocity = velocity;
            return pickup;
        }

        [Server]
        public bool TryPickupServer(PlayerWeaponController player)
        {
            if (!CanBePickedUp || m_guidedThrow || m_fountainDropping.Value || !IsSpawned ||
                player == null || !player.CanHandleWeaponServer ||
                (InteractionPosition - player.transform.position).sqrMagnitude > 2.15f * 2.15f) return false;
            Vector3 origin = player.transform.position + Vector3.up;
            Vector3 offset = InteractionPosition - origin;
            foreach (RaycastHit hit in Physics.RaycastAll(origin, offset.normalized, offset.magnitude,
                         ~0, QueryTriggerInteraction.Ignore))
                if (hit.transform.root != player.transform.root && hit.transform.root != transform.root) return false;

            m_claimed = true;
            if (!(m_healingItem != null ? player.AcquireHealingItemServer(m_healingItem) :
                m_weaponType == PlayerWeaponType.Jetpack ? player.AcquireJetpackServer(
                    m_jetpackRecoverySource != null ? m_jetpackRecoverySource.Settings.RecoveredFuelSeconds : m_jetpackFuel, m_jetpackReadyAt) :
                player.AcquireWeaponServer(m_weaponType, m_magazine, m_reserve, m_railgunHeat, m_railgunOverheated)))
            {
                m_claimed = false;
                return false;
            }
            if (m_jetpackRecoverySource != null)
            {
                player.PlayPickupAudioServer();
                m_jetpackRecoverySource.RecoverJetpackServer();
                return true;
            }
            UnmountFromSledServer();
            PickupPopObserversRpc(player.NetworkObject);
            Despawn(NetworkObject);
            player.PlayPickupAudioServer();
            return true;
        }

        // Keep the server claim and despawn immediate. Only the last visible mesh
        // poses travel to the collector, with no copied colliders or network objects.
        [ObserversRpc]
        private void PickupPopObserversRpc(NetworkObject collector)
        {
            if (collector == null || !collector.isActiveAndEnabled || m_pickupPopSeconds <= 0f ||
                UI.GameSettings.ReducedMotion) return;
            var parts = new List<(Mesh mesh, Material material, int submesh, Matrix4x4 pose, int layer)>();
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || !renderer.isVisible || !renderer.TryGetComponent(out MeshFilter filter) ||
                    filter.sharedMesh == null) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < Mathf.Min(materials.Length, filter.sharedMesh.subMeshCount); i++)
                    if (materials[i] != null)
                        parts.Add((filter.sharedMesh, materials[i], i, renderer.localToWorldMatrix, renderer.gameObject.layer));
            }
            if (parts.Count > 0)
                collector.StartCoroutine(DrawPickup(collector.transform, transform.position, parts, m_pickupPopSeconds));
        }

        private static System.Collections.IEnumerator DrawPickup(Transform collector, Vector3 start,
            List<(Mesh mesh, Material material, int submesh, Matrix4x4 pose, int layer)> parts, float duration)
        {
            float began = Time.time;
            yield return null;
            while (collector != null && Time.time - began < duration && !UI.GameSettings.ReducedMotion)
            {
                float t = (Time.time - began) / duration;
                float pop = Mathf.Sin(t * Mathf.PI);
                Vector3 position = Vector3.Lerp(start, collector.position + Vector3.up, t * t) + Vector3.up * (.24f * pop);
                float size = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, 1f, t));
                Vector3 scale = size * new Vector3(1f - .05f * pop, 1f + .1f * pop, 1f - .05f * pop);
                Matrix4x4 motion = Matrix4x4.TRS(position, Quaternion.identity, scale) * Matrix4x4.Translate(-start);
                foreach (var part in parts)
                {
                    if (part.mesh == null || part.material == null) continue;
                    var draw = new RenderParams(part.material) { layer = part.layer };
                    Graphics.RenderMesh(draw, part.mesh, part.submesh, motion * part.pose);
                }
                yield return null;
            }
        }
    }
}
