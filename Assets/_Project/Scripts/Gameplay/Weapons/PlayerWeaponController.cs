using System.Collections.Generic;
using CouchGuys.Gameplay.Healing;
using CouchGuys.Gameplay.Sled;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Input;
using CouchGuys.Player;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Owner input with server-authoritative ammo, hitscan damage, and knockback.</summary>
    // The orbit camera finalises its pose in LateUpdate. Run afterwards so a shot
    // uses the same camera orientation that renders the centre-screen reticle.
    [DefaultExecutionOrder(100)]
    // Input and couch interaction are optional for server-owned combat-only teammates.
    [RequireComponent(typeof(PlayerHealth))]
    [DisallowMultipleComponent]
    public sealed partial class PlayerWeaponController : NetworkBehaviour
    {
        private const int WeaponCount = 12; // 6-8 remain reserved for healing inventory IDs.
        public const int InventorySlotCount = 5;
        private const int RaycastBufferSize = 16;

        [Header("References")]
        [SerializeField] private PlayerInputReader m_input;
        [SerializeField] private PlayerHealth m_health;
        [SerializeField] private PlayerCouchCarrier m_couchCarrier;
        [SerializeField] private CouchGuyAnimationDriver m_animationDriver;
        private CouchGuys.Feedback.PlayerGameFeel m_gameFeel;
        [SerializeField] private Camera m_aimCamera;
        [SerializeField] private Transform[] m_weaponModels = new Transform[WeaponCount];
        [SerializeField] private Transform[] m_muzzles = new Transform[WeaponCount];
        [Tooltip("Authoritative rocket origin. Keep this socket directly under the player root, outside the animated visual hierarchy. Hand muzzles remain cosmetic.")]
        [SerializeField] private Transform m_rocketLaunchSocket;
        [SerializeField] private PlayerWeaponEffects m_effects;
        [SerializeField] private WeaponAudioEmitter m_audio;
        private RobotHoverVFX m_hoverVfx;
        private RobotFaceExpressionController m_faceExpression;

        [Header("Weapons")]
        [SerializeField] private WeaponDefinition[] m_weapons = new WeaponDefinition[WeaponCount];
        [SerializeField] private LayerMask m_hitMask = ~0;
        [SerializeField, Min(0f)] private float m_switchDuration = 0.18f;
        // Must cover the third-person camera's 4.5 m boom plus its shoulder offset.
        [SerializeField, Min(0.5f)] private float m_maximumAimOriginDistance = 6f;

        private readonly SyncVar<int> m_equippedIndex = new(-1);
        private readonly SyncList<int> m_inventory = new();
        private readonly int[] m_storedMagazines = new int[InventorySlotCount];
        private readonly int[] m_storedReserves = new int[InventorySlotCount];
        [Header("Unarmed")]
        [SerializeField, Min(0f)] private float m_punchDamage = 25f;
        [SerializeField, Min(0.1f)] private float m_punchRange = 1.65f;
        [Tooltip("Recovery cooldown after the cross only.")]
        [SerializeField, Min(0f)] private float m_punchCooldown = 0.6f;
        [SerializeField, Min(0f)] private float m_punchKnockback = 2.5f;
        [Tooltip("Time after jab recovery during which another press starts the cross. Earlier presses are buffered.")]
        [SerializeField, Min(0f)] private float m_punchComboWindow = 0.25f;
        [SerializeField, Min(0f)] private float m_crossDamageMultiplier = 1.5f;
        [SerializeField, Min(0f)] private float m_crossKnockbackMultiplier = 3f;
        [SerializeField, Min(0f)] private float m_crossThiefLift = 2.5f;
        private readonly SyncVar<int> m_selectedHotbarSlot = new();
        private readonly int[] m_magazine = new int[WeaponCount];
        private readonly int[] m_reserve = new int[WeaponCount];
        private readonly int[] m_pendingLocalShots = new int[WeaponCount];
        private readonly float[] m_nextServerFireTime = new float[WeaponCount];
        private readonly RaycastHit[] m_hits = new RaycastHit[RaycastBufferSize];
        private readonly Dictionary<Component, RaycastHit> m_bloodHits = new(8);
        private readonly Dictionary<PlayerHealth, float> m_playerDamage = new(8);
        private readonly Dictionary<DeliveryNPC, float> m_dispatcherHits = new();
        private readonly Dictionary<CouchGuys.Gameplay.Balloon.BalloonBuddy, float> m_balloonBuddyDamage = new(4);
        private readonly Dictionary<ThiefHealth, float> m_thiefDamage = new(8);
        private readonly Dictionary<CouchGuys.Gameplay.Pedestrians.PedestrianController, float> m_pedestrianDamage = new(8);
        private readonly Dictionary<TruckController, float> m_truckDamage = new(4);
        private readonly Dictionary<MagneticHoverboardController, float> m_hoverboardDamage = new(4);
        private readonly Dictionary<TrafficVehicleController, float> m_trafficVehicleDamage = new(4);
        private float m_switchCompleteAt;
        private float m_reloadCompleteAt;
        private int m_reloadingIndex = -1;
        private float m_nextLocalRequestTime;
        private int m_pendingHotbarSlot = -1;
        private float m_pendingHotbarUntil;
        private bool m_localReloading;
        private int m_localReloadIndex = -1;
        private float m_localReloadCompleteAt;
        private float m_localReloadDuration;
        private readonly Quaternion[] m_weaponBaseRotations = new Quaternion[WeaponCount];
        private readonly Vector3[] m_weaponBasePositions = new Vector3[WeaponCount];
        private float m_visualRecoil;
        private float m_visualRecoilDistance;
        private float m_lastServerRifleShotTime;
        private bool m_localRifleBurstActive;
        private bool m_serverRifleBurstActive;

        public event System.Action<PlayerWeaponType> LocalShotFired;
        public event System.Action<PlayerWeaponType> ShotPresented;
        private readonly Dictionary<Component, DamageSample> m_damageSamples = new();
        public event System.Action<bool> LocalHitConfirmed;
        public event System.Action<ReticleSettings> LocalReticleChanged;

        public PlayerWeaponType EquippedWeapon => (PlayerWeaponType)Mathf.Clamp(m_equippedIndex.Value, 0, WeaponCount - 1);
        public string EquippedWeaponName => JetpackSelected ? "Jetpack" : EquippedHealingItem?.DisplayName ?? GetWeapon(m_equippedIndex.Value)?.DisplayName ?? "None";
        public int CurrentMagazine => ValidIndex(m_equippedIndex.Value)
            ? Mathf.Max(0, m_magazine[m_equippedIndex.Value] - m_pendingLocalShots[m_equippedIndex.Value])
            : 0;
        public int CurrentReserve => ValidIndex(m_equippedIndex.Value) ? m_reserve[m_equippedIndex.Value] : 0;
        public bool IsReloading => HasEquippedWeapon && (IsServerInitialized
            ? m_reloadingIndex == m_equippedIndex.Value
            : m_localReloading && m_localReloadIndex == m_equippedIndex.Value);
        // Presentation follows the gameplay deadline; completion/cancellation still comes from the server.
        public float ReloadProgress
        {
            get
            {
                if (!IsReloading) return 0f;
                float duration = IsServerInitialized ? ReloadDuration(GetWeapon(m_reloadingIndex)) : m_localReloadDuration;
                float deadline = IsServerInitialized ? m_reloadCompleteAt : m_localReloadCompleteAt;
                return duration > 0f ? Mathf.Clamp01(1f - (deadline - Time.time) / duration) : 1f;
            }
        }
        public bool HasEquippedWeapon => ValidIndex(m_equippedIndex.Value);
        public bool EmoteIncompatibleAction => IsReloading || RailgunChargeFraction > 0f || m_grappleAttached.Value || m_punchStage != 0 ||
            m_batSwinging || Time.time < m_switchCompleteAt;
        public bool CanHandleWeaponServer => m_wheelieSettings == null && IsServerInitialized && m_health != null && m_health.IsAlive &&
            !(TryGetComponent(out PlayerHoverboardInteractor hoverboard) && hoverboard.IsMounted) &&
            !m_health.IsKnockedDown && !(m_couchCarrier != null && m_couchCarrier.HandsBusy) &&
            !(TryGetComponent(out PlayerTruckInteractor truck) && (truck.CurrentPatrol != null || truck.CurrentTruck != null || truck.CurrentFlameCouch != null));
        public int SelectedHotbarSlot => Mathf.Clamp(m_selectedHotbarSlot.Value, 0, InventorySlotCount - 1);
        public int GetInventoryWeaponIndex(int slot) => slot >= 0 && slot < m_inventory.Count ? m_inventory[slot] : -1;
        public ReticleSettings CurrentReticleSettings => GetWeaponReticle(m_equippedIndex.Value);
        public ReticleSettings AssaultRifleReticleSettings => GetWeaponReticle((int)PlayerWeaponType.AssaultRifle);
        public WeaponDefinition AssaultRifleDefinition => GetWeapon((int)PlayerWeaponType.AssaultRifle);
        public float CurrentWeaponRange => m_equippedIndex.Value == (int)PlayerWeaponType.GrappleGun && m_grappleSettings != null
            ? m_grappleSettings.MaximumRange : GetWeapon(m_equippedIndex.Value)?.Range ?? 60f;

        private void Awake()
        {
            m_input ??= GetComponent<PlayerInputReader>();
            m_health ??= GetComponent<PlayerHealth>();
            m_couchCarrier ??= GetComponent<PlayerCouchCarrier>();
            m_animationDriver ??= GetComponent<CouchGuyAnimationDriver>();
            m_gameFeel = GetComponent<CouchGuys.Feedback.PlayerGameFeel>();
            m_aimCamera ??= GetComponentInChildren<Camera>(true);
            m_effects ??= GetComponent<PlayerWeaponEffects>();
            m_audio ??= GetComponent<WeaponAudioEmitter>();
            m_hoverVfx ??= GetComponent<RobotHoverVFX>();
            m_faceExpression ??= GetComponent<RobotFaceExpressionController>();
            if (m_effects == null) m_effects = gameObject.AddComponent<PlayerWeaponEffects>();
            if (m_audio == null) m_audio = gameObject.AddComponent<WeaponAudioEmitter>();
            m_baseballBatAssets ??= Resources.Load<BaseballBatAssets>(BaseballBatAssets.ResourcesPath);
            InitializeJetpack();
            EnsureWeaponDefinitions();
            ResolveModelReferences();
            SetModelVisibility(-1);
            m_equippedIndex.OnChange += OnEquippedChanged;
        }

        private void OnDestroy() => m_equippedIndex.OnChange -= OnEquippedChanged;

        public override void OnStartServer()
        {
            base.OnStartServer();
            for (int i = 0; i < WeaponCount; i++)
            {
                WeaponDefinition weapon = GetWeapon(i);
                if (weapon == null) continue;
                m_magazine[i] = GetMagazineCapacity(i);
                m_reserve[i] = weapon.StartingReserve;
            }
            m_jetpackActive.Value = false;
            m_jetpackFlightRemaining.Value = 0f;
            m_jetpackFuel.Value = 0f;
            m_jetpackCooldown.Value = 0f;
            m_inventory.Clear();
            m_healingQuantities.Clear();
            for (int slot = 0; slot < InventorySlotCount; slot++)
            {
                m_inventory.Add(-1);
                m_healingQuantities.Add(0);
            }
            m_equippedIndex.Value = -1;
            m_selectedHotbarSlot.Value = 0;
            m_switchCompleteAt = Time.time + m_switchDuration;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ApplyEquippedWeapon(m_equippedIndex.Value);
            if (IsOwner) RequestWeaponStateServerRpc();
            CouchGuys.Feedback.LocalEffectPool.Current?.WarmOnce(m_weapons);
        }

        private void Update()
        {
            UpdateRailgunServer();
            UpdateJetpack();
            UpdatePunchServer();
            UpdateBatSwingServer();
            if (IsServerInitialized && m_reloadingIndex >= 0 && Time.time >= m_reloadCompleteAt)
                FinishReloadServer();

            if (IsServerInitialized && m_serverRifleBurstActive)
            {
                WeaponDefinition rifle = GetWeapon((int)PlayerWeaponType.AssaultRifle);
                float silenceTimeout = rifle != null ? FireInterval(rifle) * 1.75f : 0.2f;
                if (m_health == null || !m_health.IsAlive || m_health.IsKnockedDown ||
                    Time.time >= m_lastServerRifleShotTime + silenceTimeout)
                {
                    EndRifleBurstServer();
                }
            }

            UpdateLocalRifleBurst();
            UpdateItemReleaseInput();

            if (!IsOwner || m_input == null || !m_input.isActiveAndEnabled || m_health == null ||
                !m_health.IsAlive || m_health.IsKnockedDown)
                return;

            if (m_pendingHotbarSlot == SelectedHotbarSlot || Time.unscaledTime >= m_pendingHotbarUntil)
                m_pendingHotbarSlot = -1;
            int currentSlot = m_pendingHotbarSlot >= 0 ? m_pendingHotbarSlot : SelectedHotbarSlot;
            int selection = m_input.HotbarSelectionPressedThisFrame;
            int scroll = m_input.HotbarScrollDirection;
            if (selection < 0 && scroll != 0)
            {
                selection = (currentSlot + scroll + InventorySlotCount) % InventorySlotCount;
            }
            if (selection >= 0 && selection != currentSlot)
            {
                m_pendingHotbarSlot = selection;
                m_pendingHotbarUntil = Time.unscaledTime + 1f;
                EndLocalRifleBurst();
                m_localReloading = false;
                RequestHotbarSelectionServerRpc(selection);
                m_nextLocalRequestTime = Time.time + m_switchDuration;
            }

            if (m_input.ReloadPressedThisFrame && !m_localReloading &&
                m_equippedIndex.Value != (int)PlayerWeaponType.GrappleGun)
            {
                WeaponDefinition equipped = GetWeapon(m_equippedIndex.Value);
                if (equipped != null && CurrentMagazine < equipped.MagazineCapacity && CurrentReserve > 0)
                    EndLocalRifleBurst();
                RequestReloadServerRpc();
            }

            if (m_input.TestResourcesPressedThisFrame)
                RequestTestResourcesServerRpc();

        }

        private bool m_modelsHiddenForCarry;

        private void UpdateCarryModelVisibility()
        {
            bool carrying = (m_couchCarrier != null && m_couchCarrier.HandsBusy) || WheelieIsHelping;
            if (carrying == m_modelsHiddenForCarry) return;
            m_modelsHiddenForCarry = carrying;
            SetModelVisibility(m_equippedIndex.Value);
        }

        private void LateUpdate()
        {
            // Present after gameplay so fuel expiry and forced stops end emission this frame.
            UpdateJetpackSmoke();
            // Runs for owners and observers, using the replicated carry attachment.
            UpdateCarryModelVisibility();
            UpdateGrappleInput();
            UpdateGrappleVisual();
            UpdateRailgunInput();
            UpdateGrillnade();
            UpdateRailgunBeamVisual();
            m_animationDriver?.PresentWeaponCharge(RailgunEquipped && (m_railgunState.Value.Charging || m_railgunState.Value.Firing));
            TryRequestFireFromCurrentCamera();

            int index = m_equippedIndex.Value;
            if (!ValidIndex(index) || m_weaponModels[index] == null) return;
            m_visualRecoil = Mathf.MoveTowards(m_visualRecoil, 0f, 55f * Time.deltaTime);
            m_visualRecoilDistance = Mathf.MoveTowards(m_visualRecoilDistance, 0f, 0.8f * Time.deltaTime);
            m_weaponModels[index].localRotation = m_weaponBaseRotations[index] *
                Quaternion.Euler(-m_visualRecoil, 0f, 0f);
            m_weaponModels[index].localPosition = m_weaponBasePositions[index] +
                Vector3.back * m_visualRecoilDistance;
        }

        private void TryRequestFireFromCurrentCamera()
        {
            if (!IsOwner || m_input == null || !m_input.isActiveAndEnabled || m_health == null ||
                !m_health.IsAlive || m_health.IsKnockedDown)
            {
                return;
            }

            if (JetpackSelected) return;
            if (EquippedHealingItem != null)
            {
                if (m_input.ShootPressedThisFrame) GetComponent<HealingItem>()?.RequestUseServerRpc();
                return;
            }
            if (!HasEquippedWeapon && m_input.ShootPressedThisFrame && Time.time >= m_nextLocalRequestTime &&
                !(m_couchCarrier != null && m_couchCarrier.HandsBusy))
            {
                RequestPunchServerRpc();
                m_nextLocalRequestTime = Time.time + 0.08f;
                return;
            }
            WeaponDefinition weapon = GetWeapon(m_equippedIndex.Value);
            if (weapon?.Type == PlayerWeaponType.GnomeRailgun || weapon?.Type == PlayerWeaponType.Grillnade) return;
            if (weapon?.Type == PlayerWeaponType.GrappleGun) return;
            bool wantsFire = weapon != null &&
                (weapon.Automatic ? m_input.ShootHeld : m_input.ShootPressedThisFrame);
            if (!wantsFire || m_localReloading || Time.time < m_nextLocalRequestTime ||
                (m_couchCarrier != null && m_couchCarrier.HandsBusy))
            {
                return;
            }

            if (weapon.Type == PlayerWeaponType.BaseballBat)
            {
                RequestBatSwingServerRpc();
                m_nextLocalRequestTime = Time.time + BaseballBatAssets.Cooldown;
                return;
            }

            Ray ray = m_aimCamera != null
                ? CouchGuys.Feedback.PlayerGameFeel.AimRay(m_aimCamera, m_gameFeel)
                : new Ray(transform.position + Vector3.up * 1.2f, transform.forward);
            int weaponIndex = m_equippedIndex.Value;
            int predictedMagazine = ValidIndex(weaponIndex)
                ? m_magazine[weaponIndex] - m_pendingLocalShots[weaponIndex]
                : 0;
            bool endsRifleBurst = false;
            if (predictedMagazine > 0)
            {
                Vector3 muzzle = GetMuzzlePosition(weaponIndex, m_health.AimPoint);
                m_audio?.PlayShot(weapon.Type == PlayerWeaponType.BalloonGun ? m_balloonSettings.ShotAudioProfile : weapon.Type, muzzle, m_muzzles[weaponIndex]);
                m_gameFeel?.WeaponShot(weapon);
                m_pendingLocalShots[weaponIndex]++;
                if (weapon.Type == PlayerWeaponType.AssaultRifle)
                {
                    m_localRifleBurstActive = true;
                    endsRifleBurst = predictedMagazine <= 1;
                }
            }
            RequestFireServerRpc(ray.origin, ray.direction);
            if (endsRifleBurst)
                EndLocalRifleBurst();
            m_nextLocalRequestTime = Time.time + weapon.FireInterval;
        }

        [Server]
        public bool AcquireWeaponServer(PlayerWeaponType type, int magazine = -1, int reserve = -1,
            float railgunHeat = 0f, bool railgunOverheated = false)
        {
            if (type == PlayerWeaponType.Jetpack) return AcquireJetpackServer();
            int index = (int)type;
            if (!CanHandleWeaponServer || !ValidIndex(index)) return false;
            if (index == GrillIndex)
            {
                for (int i = 0; i < m_inventory.Count; i++)
                {
                    if (m_inventory[i] != GrillIndex) continue;
                    if (m_healingQuantities[i] >= HealingStackLimit) return false;
                    m_healingQuantities[i]++;
                    return true;
                }
            }
            int slot = FindPickupSlot();
            if (slot < 0) return false;
            bool equip = !HasEquippedWeapon || ValidIndex(GetInventoryWeaponIndex(slot));
            if (ValidIndex(GetInventoryWeaponIndex(slot)) && !DropOwnedWeaponServer()) return false;
            WeaponDefinition weapon = GetWeapon(index);
            m_inventory[slot] = index;
            m_healingQuantities[slot] = index == GrillIndex ? 1 : 0;
            m_railgunEnergyRemainder[slot] = 0f;
            m_storedRailgunHeat[slot] = type == PlayerWeaponType.GnomeRailgun ? Mathf.Clamp(railgunHeat, 0f, weapon.MaximumHeat) : 0f;
            m_storedRailgunOverheated[slot] = type == PlayerWeaponType.GnomeRailgun && railgunOverheated;
            int capacity = GetMagazineCapacity(index);
            m_storedMagazines[slot] = magazine < 0 ? capacity : Mathf.Clamp(magazine, 0, capacity);
            if (type == PlayerWeaponType.GrappleGun) m_grappleDrainRemainders[slot] = 0f;
            m_storedReserves[slot] = reserve < 0 ? weapon.StartingReserve : Mathf.Max(0, reserve);
            if (equip) EquipInventorySlotServer(slot);
            return true;
        }

        private int FindPickupSlot()
        {
            for (int slot = 0; slot < m_inventory.Count; slot++)
                if (m_inventory[slot] == -1) return slot;
            // Replacing a multi-item stack would discard the remaining items.
            return HasEquippedWeapon && GetGrillnadeCount(SelectedHotbarSlot) <= 1 ? SelectedHotbarSlot : -1;
        }

        // Ammo arrays above are the active weapon's cache. Store it before changing
        // slots so two copies of the same weapon retain independent ammunition.
        private void StoreEquippedAmmoServer()
        {
            int index = m_equippedIndex.Value;
            if (!ValidIndex(index)) return;
            m_storedMagazines[SelectedHotbarSlot] = m_magazine[index];
            m_storedReserves[SelectedHotbarSlot] = m_reserve[index];
        }

        private void EquipInventorySlotServer(int slot)
        {
            CancelRailgunChargeServer();
            ClearItemReleaseServer();
            m_grillStart = -1;
            GetComponent<HealingItem>()?.CancelUseServer();
            m_batSwinging = false;
            StopGrappleServer();
            StoreEquippedAmmoServer();
            EndRifleBurstServer();
            m_reloadingIndex = -1;
            int index = GetInventoryWeaponIndex(slot);
            m_equippedIndex.Value = index;
            m_selectedHotbarSlot.Value = slot;
            m_switchCompleteAt = Time.time + m_switchDuration;
            if (!ValidIndex(index)) return;
            m_magazine[index] = m_storedMagazines[slot];
            m_reserve[index] = m_storedReserves[slot];
            if (Owner.IsValid) SendWeaponStateTargetRpc(Owner, index, m_magazine[index], m_reserve[index], false);
        }

        [ServerRpc]
        private void RequestDropWeaponServerRpc() => DropSelectedItemServer();

        private void DropSelectedItemServer()
        {
            if (!CanHandleWeaponServer || m_equippedIndex.Value < 0) return;
            var sled = SledController.FindLoadingSled(transform.position + Vector3.up);
            if (sled != null)
            {
                if (!sled.HasCargoSpace)
                {
                    if (Owner.IsValid) ShowSledStorageNoticeTargetRpc(Owner, "Sled full.");
                    return;
                }
                if (!DropOwnedWeaponServer(sled) && Owner.IsValid)
                    ShowSledStorageNoticeTargetRpc(Owner, "Cannot store this item right now.");
                return;
            }
            DropOwnedWeaponServer();
        }

        [Server]
        public void CancelActionsForDownedServer()
        {
            CancelRailgunChargeServer();
            ClearItemReleaseServer();
            m_grillStart = -1;
            StopJetpackServer();
            GetComponent<HealingItem>()?.CancelUseServer();
            m_batSwinging = false;
            StopGrappleServer();
            EndRifleBurstServer();
            m_reloadingIndex = -1;
            int index = m_equippedIndex.Value;
            if (ValidIndex(index) && Owner.IsValid)
                SendWeaponStateTargetRpc(Owner, index, m_magazine[index], m_reserve[index], false);
        }

        [Server]
        public bool DropInventoryForRespawnServer(Vector3 deathPosition)
        {
            StoreEquippedAmmoServer();
            CancelActionsForDownedServer();
            for (int slot = 0; slot < m_inventory.Count; slot++)
            {
                int index = m_inventory[slot];
                if (index == GrillIndex)
                {
                    while (GetGrillnadeCount(slot) > 0)
                    {
                        Vector3 spread = Quaternion.Euler(0, 60 * GetGrillnadeCount(slot), 0) * Vector3.forward;
                        if (!WeaponPickup.SpawnServer(PlayerWeaponType.Grillnade, deathPosition + Vector3.up * .75f +
                            spread * .32f, Quaternion.identity, spread, scene: gameObject.scene)) return false;
                        RemoveGrillnade(slot);
                    }
                    continue;
                }
                if (HealingItemCatalogue.Load()?.Find(index) is HealingItemSettings healing)
                {
                    while (GetInventoryHealingQuantity(slot) > 0)
                    {
                        if (WeaponPickup.SpawnHealingServer(healing, deathPosition + Vector3.up * (0.6f + slot * .15f),
                            Quaternion.identity, Vector3.zero) == null) return false;
                        RemoveHealingItemServer(slot);
                    }
                    continue;
                }
                if (index == (int)PlayerWeaponType.Jetpack)
                {
                    if (!ReleaseJetpackServer(deathPosition + Vector3.up * (0.6f + slot * .15f),
                            Quaternion.identity, Vector3.zero)) return false;
                    continue;
                }
                if (!ValidIndex(index)) continue;
                WeaponPickup pickup = WeaponPickup.SpawnServer((PlayerWeaponType)index,
                    deathPosition + Vector3.up * (0.6f + slot * 0.15f), Quaternion.identity,
                    Vector3.zero, m_storedMagazines[slot], m_storedReserves[slot],
                    railgunHeat: m_storedRailgunHeat[slot], railgunOverheated: m_storedRailgunOverheated[slot]);
                if (pickup == null) return false;
                m_inventory[slot] = -1;
                m_storedMagazines[slot] = 0;
                m_storedReserves[slot] = 0;
                if (slot == SelectedHotbarSlot) m_equippedIndex.Value = -1;
            }
            m_equippedIndex.Value = -1;
            System.Array.Clear(m_magazine, 0, m_magazine.Length);
            System.Array.Clear(m_reserve, 0, m_reserve.Length);
            return true;
        }

        [TargetRpc]
        private void ShowSledStorageNoticeTargetRpc(NetworkConnection connection, string message) =>
            CouchGuys.UI.DialogueShopUI.Instance.ShowNotice(message);

        private bool DropOwnedWeaponServer(SledController sled = null) => ReleaseOwnedItemServer(sled, false);

        private bool ReleaseOwnedItemServer(SledController sled, bool thrown)
        {
            ClearItemReleaseServer();
            m_grillStart = -1;
            int index = m_equippedIndex.Value;
            Vector3 origin = transform.position + Vector3.up;
            Vector3 direction = transform.forward;
            float distance = Physics.Raycast(origin, direction, 0.8f, m_hitMask, QueryTriggerInteraction.Ignore) ? 0f : 0.65f;
            Vector3 velocity = thrown ? direction * Mathf.Max(0f, m_throwSpeed) + Vector3.up * Mathf.Max(0f, m_throwLift) : direction * 1.5f;
            if (EquippedHealingItem is HealingItemSettings healing)
            {
                var healingPickup = WeaponPickup.SpawnHealingServer(healing, thrown ? origin + direction * distance : origin,
                    transform.rotation, thrown ? velocity : Vector3.zero);
                if (healingPickup == null) return false;
                if (sled != null && !sled.TryStoreWeaponServer(healingPickup))
                {
                    Despawn(healingPickup.NetworkObject);
                    return false;
                }
                IgnoreReleasedItemCollisions(healingPickup);
                if (thrown) RecyclingBin.FindThrowTarget(this, healingPickup.transform.position)?.GuideThrowServer(healingPickup);
                GetComponent<HealingItem>()?.CancelUseServer();
                RemoveHealingItemServer(SelectedHotbarSlot);
                PlayReleaseAudioServer(thrown, sled != null);
                return true;
            }
            if (index == (int)PlayerWeaponType.Jetpack)
                return ReleaseJetpackServer(origin + direction * distance, transform.rotation, velocity, sled, thrown);
            if (!ValidIndex(index)) return true;
            WeaponPickup pickup = WeaponPickup.SpawnServer((PlayerWeaponType)index,
                origin + direction * distance, Quaternion.LookRotation(direction), velocity,
                m_magazine[index], m_reserve[index], railgunHeat: m_storedRailgunHeat[SelectedHotbarSlot],
                railgunOverheated: m_storedRailgunOverheated[SelectedHotbarSlot]);
            if (pickup == null) return false;
            if (sled != null && !sled.TryStoreWeaponServer(pickup))
            {
                Despawn(pickup.NetworkObject);
                return false;
            }
            StopGrappleServer();
            CancelRailgunChargeServer();
            IgnoreReleasedItemCollisions(pickup);
            if (thrown) RecyclingBin.FindThrowTarget(this, pickup.transform.position)?.GuideThrowServer(pickup);
            EndRifleBurstServer();
            m_reloadingIndex = -1;
            if (index == GrillIndex) RemoveGrillnade(SelectedHotbarSlot);
            else
            {
                m_inventory[SelectedHotbarSlot] = -1;
                m_equippedIndex.Value = -1;
            }
            PlayReleaseAudioServer(thrown, sled != null);
            return true;
        }

        private void IgnoreReleasedItemCollisions(WeaponPickup pickup)
        {
            foreach (Collider own in GetComponentsInChildren<Collider>())
                foreach (Collider dropped in pickup.GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(own, dropped);
        }

        [ServerRpc]
        private void RequestHotbarSelectionServerRpc(int slot)
        {
            if (slot < 0 || slot >= InventorySlotCount || slot == m_selectedHotbarSlot.Value || !m_health.IsAlive) return;
            EquipInventorySlotServer(slot);
        }

        [ServerRpc]
        private void RequestReloadServerRpc()
        {
            BeginReloadServer();
        }

        [Server]
        private void BeginReloadServer()
        {
            if (TryGetComponent(out PlayerHoverboardInteractor hoverboard) && hoverboard.IsMounted) return;
            int index = m_equippedIndex.Value;
            WeaponDefinition weapon = GetWeapon(index);
            if (m_wheelieSettings != null && m_wheelieSettings.UnlimitedReserveAmmo && weapon != null && m_reserve[index] <= 0)
                m_reserve[index] = weapon.MagazineCapacity;
            if (weapon == null || weapon.Type == PlayerWeaponType.Grillnade || weapon.Type == PlayerWeaponType.GnomeRailgun || weapon.Type == PlayerWeaponType.GrappleGun || weapon.Type == PlayerWeaponType.BaseballBat || m_reloadingIndex >= 0 || Time.time < m_switchCompleteAt ||
                m_magazine[index] >= weapon.MagazineCapacity || m_reserve[index] <= 0 ||
                !m_health.IsAlive || (m_couchCarrier != null && m_couchCarrier.HandsBusy)) return;

            EndRifleBurstServer();
            m_reloadingIndex = index;
            m_reloadCompleteAt = Time.time + ReloadDuration(weapon);
            if (Owner.IsValid)
            {
                SendWeaponStateTargetRpc(
                    Owner,
                    index,
                    m_magazine[index],
                    m_reserve[index],
                    true);
            }
        }

        [ServerRpc]
        private void RequestWeaponStateServerRpc()
        {
            int index = Mathf.Clamp(m_equippedIndex.Value, 0, WeaponCount - 1);
            SendWeaponStateTargetRpc(Owner, index, m_magazine[index], m_reserve[index], m_reloadingIndex == index);
        }

        [ServerRpc]
        private void RequestTestResourcesServerRpc()
        {
            var player = GetComponent<CouchGuys.Networking.NetworkPlayerOwnership>();
            if (player == null || !player.CanUseDebugFeatures) return;
            EndRifleBurstServer();
            m_reloadingIndex = -1;
            for (int index = 0; index < WeaponCount; index++)
            {
                WeaponDefinition weapon = GetWeapon(index);
                if (weapon == null) continue;
                m_magazine[index] = GetMagazineCapacity(index);
                m_reserve[index] = weapon.StartingReserve;
            }

            for (int slot = 0; slot < m_inventory.Count; slot++)
            {
                WeaponDefinition weapon = GetWeapon(m_inventory[slot]);
                if (weapon == null) continue;
                m_storedMagazines[slot] = GetMagazineCapacity(m_inventory[slot]);
                m_grappleDrainRemainders[slot] = 0f;
                m_storedReserves[slot] = weapon.StartingReserve;
            }

            int equippedIndex = m_equippedIndex.Value;
            if (Owner.IsValid && ValidIndex(equippedIndex))
                SendWeaponStateTargetRpc(Owner, equippedIndex,
                    m_magazine[equippedIndex], m_reserve[equippedIndex], false);

            DeliveryManager deliveryManager = FindFirstObjectByType<DeliveryManager>();
            deliveryManager?.AddTestCurrencyServer(100);
        }

        [ServerRpc]
        private void RequestFireServerRpc(Vector3 aimOrigin, Vector3 aimDirection)
        {
            GetComponent<PlayerEmoteController>()?.InterruptServer();
            if (TryFireServer(aimOrigin, aimDirection) || !Owner.IsValid)
                return;

            int index = Mathf.Clamp(m_equippedIndex.Value, 0, WeaponCount - 1);
            SendWeaponStateTargetRpc(
                Owner,
                index,
                m_magazine[index],
                m_reserve[index],
                m_reloadingIndex == index);
        }

        internal void ConfigureAiWeaponServer(PlayerWeaponType weaponType)
        {
            if (!IsServerInitialized || Owner.IsValid || (m_wheelieSettings != null && HasEquippedWeapon) ||
                !ValidIndex((int)weaponType) || !m_health.IsAlive)
            {
                return;
            }

            int index = (int)weaponType;
            EndRifleBurstServer();
            m_reloadingIndex = -1;
            m_inventory[0] = index;
            m_healingQuantities[0] = index == GrillIndex ? 1 : 0;
            m_selectedHotbarSlot.Value = 0;
            m_equippedIndex.Value = index;
            m_switchCompleteAt = Time.time;
        }

        internal void DropDepletedAiWeaponServer()
        {
            int index = m_equippedIndex.Value;
            if (!IsServerInitialized || Owner.IsValid || !ValidIndex(index) ||
                EquippedWeapon == PlayerWeaponType.BaseballBat || m_magazine[index] > 0 ||
                (EquippedWeapon != PlayerWeaponType.GrappleGun && m_reserve[index] > 0)) return;
            DropOwnedWeaponServer();
        }

        internal bool TryFireAtThiefServer(ThiefHealth target)
        {
            if (!IsServerInitialized || Owner.IsValid ||
                target == null || !target.IsAlive)
            {
                return false;
            }

            int index = m_equippedIndex.Value;
            WeaponDefinition weapon = GetWeapon(index);
            if (weapon == null)
            {
                return false;
            }

            Vector3 origin = GetMuzzlePosition(index, m_health.AimPoint);
            Vector3 aimPoint = target.transform.position + Vector3.up * 0.9f;
            Vector3 direction = aimPoint - origin;
            if (direction.sqrMagnitude > weapon.Range * weapon.Range ||
                direction.sqrMagnitude < 0.01f ||
                !TryGetNearestNonSelfHit(
                    origin,
                    direction.normalized,
                    weapon.Range,
                    out RaycastHit firstHit) ||
                firstHit.collider.GetComponentInParent<ThiefHealth>() != target)
            {
                return false;
            }

            if (weapon.Type == PlayerWeaponType.GrappleGun)
            {
                // Unowned bots have no client to hold the tether or request a throw.
                StartGrappleServer(origin, direction.normalized);
                if (!m_grappleAttached.Value) return false;
                if (m_grappleTarget.Value == target.NetworkObject)
                {
                    DepleteGrappleCharge();
                    ThrowGrappleServer(m_grappleShotId.Value, direction.normalized);
                }
                if (!m_grappleAttached.Value) return true;
                StopGrappleServer();
                return false;
            }
            m_animationDriver?.SetPointing(true);
            return TryFireServer(origin, direction.normalized);
        }

        private bool TryFireServer(Vector3 aimOrigin, Vector3 aimDirection)
        {
            if (TryGetComponent(out PlayerHoverboardInteractor hoverboard) && hoverboard.IsMounted) return false;
            if (!IsServerInitialized)
            {
                return false;
            }

            int index = m_equippedIndex.Value;
            WeaponDefinition weapon = GetWeapon(index);
            if (weapon == null || weapon.Type == PlayerWeaponType.Grillnade || weapon.Type == PlayerWeaponType.GnomeRailgun || weapon.Type == PlayerWeaponType.GrappleGun || weapon.Type == PlayerWeaponType.BaseballBat || index != GetInventoryWeaponIndex(SelectedHotbarSlot) || m_reloadingIndex >= 0 || Time.time < m_switchCompleteAt ||
                Time.time < m_nextServerFireTime[index] || !m_health.IsAlive || m_health.IsKnockedDown ||
                (m_couchCarrier != null && m_couchCarrier.HandsBusy) ||
                (aimOrigin - m_health.AimPoint).sqrMagnitude >
                m_maximumAimOriginDistance * m_maximumAimOriginDistance ||
                !IsFinite(aimOrigin) || !IsFinite(aimDirection) || aimDirection.sqrMagnitude < 0.5f)
            {
                return false;
            }

            if (m_magazine[index] <= 0)
            {
                BeginReloadServer();
                return false;
            }

            if (weapon.Type == PlayerWeaponType.RocketLauncher &&
                (weapon.BulletPrefab == null || weapon.BulletPrefab.GetComponent<RocketProjectile>() == null))
                return false;

            m_nextServerFireTime[index] = Time.time + FireInterval(weapon);
            m_magazine[index]--;
            Vector3 muzzle = GetMuzzlePosition(index, m_health.AimPoint);
            CouchGuys.Gameplay.Pedestrians.PedestrianManager.ReportGunshotServer(muzzle);
            Vector3 cameraDirection = aimDirection.normalized;
            // Find the farthest point on the reticle ray that is still within range of
            // the muzzle. Using weapon.Range from both origins made the muzzle ray
            // cross the reticle ray early and continue to its opposite side.
            float aimTraceDistance = CalculateAimTraceDistance(
                aimOrigin, cameraDirection, muzzle, weapon.Range);
            Vector3 aimPoint = aimOrigin + cameraDirection * aimTraceDistance;
            if (TryGetNearestNonSelfHit(
                    aimOrigin,
                    cameraDirection,
                    aimTraceDistance,
                    out RaycastHit aimHit))
            {
                aimPoint = aimHit.point;
            }

            Vector3 muzzleDirection = aimPoint - muzzle;
            if (muzzleDirection.sqrMagnitude < 0.001f)
            {
                muzzleDirection = cameraDirection;
            }

            Vector3[] ends;
            Vector3[] normals;
            byte[] surfaces;
            if (weapon.Type == PlayerWeaponType.RocketLauncher)
            {
                RocketProjectile rocket = Instantiate(weapon.BulletPrefab, muzzle,
                    Quaternion.LookRotation(muzzleDirection.normalized)).GetComponent<RocketProjectile>();
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rocket.gameObject, gameObject.scene);
                rocket.InitializeServer(this, m_health, weapon, m_hitMask);
                ServerManager.Spawn(rocket.NetworkObject);
                // Empty feedback arrays: rocket travel/impact is its own authoritative network object.
                ends = System.Array.Empty<Vector3>();
                normals = System.Array.Empty<Vector3>();
                surfaces = System.Array.Empty<byte>();
            }
            else if (weapon.Type == PlayerWeaponType.BalloonGun)
                ends = ResolveBalloonHitServer(muzzle, muzzleDirection.normalized, weapon, out normals, out surfaces);
            else ends = ResolveHitsServer(muzzle, muzzleDirection.normalized, weapon, out normals, out surfaces);
            if (weapon.Type == PlayerWeaponType.AssaultRifle)
            {
                m_serverRifleBurstActive = true;
                m_lastServerRifleShotTime = Time.time;
            }
            ShowShotObserversRpc(index, muzzle, ends, normals, surfaces);
            if (weapon.Type == PlayerWeaponType.AssaultRifle && m_magazine[index] <= 0)
                EndRifleBurstServer();
            if (Owner.IsValid)
            {
                SendWeaponStateTargetRpc(
                    Owner,
                    index,
                    m_magazine[index],
                    m_reserve[index],
                    false);
            }

            return true;
        }

        [Server]
        private Vector3[] ResolveHitsServer(Vector3 origin, Vector3 forward, WeaponDefinition weapon,
            out Vector3[] normals, out byte[] surfaces, TruckController ignoredTruck = null)
            => ResolveWeaponHitsServer(origin, forward, weapon, out normals, out surfaces, ignoredTruck, null);

        private Vector3[] ResolveWeaponHitsServer(Vector3 origin, Vector3 forward, WeaponDefinition weapon,
            out Vector3[] normals, out byte[] surfaces, TruckController ignoredTruck, RaycastHit? forcedHit, float damageScale = 1f)
        {
            m_bloodHits.Clear();
            m_playerDamage.Clear();
            m_dispatcherHits.Clear();
            m_thiefDamage.Clear();
            m_balloonBuddyDamage.Clear();
            m_pedestrianDamage.Clear();
            m_truckDamage.Clear();
            m_hoverboardDamage.Clear();
            m_trafficVehicleDamage.Clear();
            m_damageSamples.Clear();
            bool jetpackFlyerHit = false;
            bool jetpackFlyerDowned = false;
            int pelletCount = forcedHit.HasValue ? 1 : weapon.Pellets;
            Vector3[] ends = new Vector3[pelletCount];
            normals = new Vector3[pelletCount];
            surfaces = new byte[pelletCount];
            for (int pellet = 0; pellet < pelletCount; pellet++)
            {
                // The camera-centre ray is the gameplay promise made by the reticle.
                // Single-projectile weapons therefore travel exactly through it. A
                // shotgun keeps its spread, but always includes one centre pellet so
                // the point under the reticle is represented by the shot pattern.
                Vector3 direction = pellet == 0
                    ? forward
                    : ApplySpread(forward, weapon.SpreadDegrees);
                ends[pellet] = origin + direction * weapon.Range;
                RaycastHit nearest;
                if (forcedHit.HasValue) nearest = forcedHit.Value;
                else if (!TryGetNearestNonSelfHit(origin, direction, weapon.Range, out nearest, ignoredTruck)) continue;
                ends[pellet] = nearest.point;
                normals[pellet] = nearest.normal;
                surfaces[pellet] = (byte)ClassifySurface(nearest.collider);
                // Wheelie pellets stop on intervening friendlies/world geometry but only damage hostiles.
                // This is per-instance; normal players and existing teammates keep their existing rules.
                if (m_wheelieSettings != null && nearest.collider.GetComponentInParent<ThiefHealth>() == null) continue;
                float damage = weapon.DamageAtDistance(nearest.distance) * damageScale * (m_wheelieSettings != null ? m_wheelieSettings.DamageMultiplier : 1f);
                if (nearest.collider.TryGetComponent(out YardBBQ bbq))
                {
                    bbq.Strike();
                    continue;
                }
                var gnome = nearest.collider.GetComponentInParent<CouchGuys.Gameplay.Gnomes.GardenGnome>();
                if (gnome != null)
                {
                    gnome.ApplyDamageServer(damage, forward, m_health);
                    continue;
                }
                var angryGnome = nearest.collider.GetComponentInParent<CouchGuys.Gameplay.Gnomes.AngryGnome>();
                if (angryGnome != null)
                {
                    RecordImpact(angryGnome, nearest.point);
                    angryGnome.ApplyDamageServer(damage, forward);
                    continue;
                }
                var jetpackFlyer = nearest.collider.GetComponentInParent<JetpackFlyerController>();
                if (jetpackFlyer != null)
                {
                    if (damage > 0f && jetpackFlyer.IsFlying)
                    {
                        RecordImpact(jetpackFlyer, nearest.point);
                        jetpackFlyer.ApplyDamageServer(damage, forward * weapon.Knockback * damageScale);
                        jetpackFlyerHit = true;
                        jetpackFlyerDowned |= !jetpackFlyer.IsFlying;
                    }
                    continue;
                }
                var dispatcher = nearest.collider.GetComponentInParent<DeliveryNPC>();
                if (dispatcher != null)
                {
                    if (damage > 0f)
                    {
                        m_dispatcherHits.TryGetValue(dispatcher, out float total);
                        m_dispatcherHits[dispatcher] = total + damage;
                    }
                    continue;
                }
                var pedestrian = nearest.collider.GetComponentInParent<CouchGuys.Gameplay.Pedestrians.PedestrianController>();
                if (pedestrian != null)
                {
                    if (!m_bloodHits.ContainsKey(pedestrian)) m_bloodHits.Add(pedestrian, nearest);
                    RecordImpact(pedestrian, nearest.point);
                    m_pedestrianDamage.TryGetValue(pedestrian, out float total);
                    m_pedestrianDamage[pedestrian] = total + damage;
                    continue;
                }
                PlayerHealth player = nearest.collider.GetComponentInParent<PlayerHealth>();
                if (player != null && player != m_health)
                {
                    RecordImpact(player, nearest.point);
                    m_playerDamage.TryGetValue(player, out float total);
                    m_playerDamage[player] = total + damage;
                    continue;
                }
                var balloonBuddy = nearest.collider.GetComponentInParent<CouchGuys.Gameplay.Balloon.BalloonBuddy>();
                if (balloonBuddy != null)
                {
                    RecordImpact(balloonBuddy, nearest.point);
                    m_balloonBuddyDamage.TryGetValue(balloonBuddy, out float total);
                    m_balloonBuddyDamage[balloonBuddy] = total + damage;
                    continue;
                }
                ThiefHealth thief = nearest.collider.GetComponentInParent<ThiefHealth>();
                if (thief != null)
                {
                    if (!m_bloodHits.ContainsKey(thief)) m_bloodHits.Add(thief, nearest);
                    RecordImpact(thief, nearest.point);
                    m_thiefDamage.TryGetValue(thief, out float total);
                    m_thiefDamage[thief] = total + damage;
                    continue;
                }
                var hoverboard = nearest.collider.GetComponentInParent<MagneticHoverboardController>();
                if (hoverboard != null)
                {
                    RecordImpact(hoverboard, nearest.point);
                    m_hoverboardDamage.TryGetValue(hoverboard, out float total);
                    m_hoverboardDamage[hoverboard] = total + damage;
                    continue;
                }
                TruckController truck = nearest.collider.GetComponentInParent<TruckController>();
                if (truck != null)
                {
                    RecordImpact(truck, nearest.point);
                    m_truckDamage.TryGetValue(truck, out float total);
                    m_truckDamage[truck] = total + damage;
                    continue;
                }
                TrafficVehicleController trafficVehicle =
                    nearest.collider.GetComponentInParent<TrafficVehicleController>();
                if (trafficVehicle != null)
                {
                    if (trafficVehicle.HitPatrolWindow(new Ray(origin, direction), damage, m_health)) continue;
                    RecordImpact(trafficVehicle, nearest.point);
                    m_trafficVehicleDamage.TryGetValue(trafficVehicle, out float total);
                    m_trafficVehicleDamage[trafficVehicle] = total + damage;
                }
            }

            float maximumShotDamage = weapon.DamagePerPellet * pelletCount;
            foreach (var hit in m_dispatcherHits)
            {
                float force = weapon.Knockback * damageScale * Mathf.Lerp(.25f, 1f,
                    Mathf.Clamp01(hit.Value / Mathf.Max(.001f, maximumShotDamage)));
                hit.Key.ReactToAttackServer(forward, force);
            }
            foreach (KeyValuePair<PlayerHealth, float> entry in m_playerDamage)
            {
                float force = weapon.Knockback * damageScale * Mathf.Lerp(0.25f, 1f,
                    Mathf.Clamp01(entry.Value / maximumShotDamage));
                entry.Key.ApplyDamageServer(entry.Value, forward, force);
            }
            foreach (var entry in m_balloonBuddyDamage)
                entry.Key.ApplyDamageServer(entry.Value);
            if (jetpackFlyerHit && Owner.IsValid) ConfirmHostileHitTargetRpc(Owner, jetpackFlyerDowned);
            foreach (KeyValuePair<ThiefHealth, float> entry in m_thiefDamage)
            {
                float force = weapon.Knockback * damageScale * Mathf.Lerp(0.25f, 1f,
                    Mathf.Clamp01(entry.Value / maximumShotDamage));
                RaycastHit bloodHit = m_bloodHits[entry.Key];
                entry.Key.ApplyBulletDamageServer(entry.Value, forward, force, bloodHit.point, m_health);
            }
            if (m_thiefDamage.Count > 0 && Owner.IsValid)
            {
                bool elimination = false;
                foreach (KeyValuePair<ThiefHealth, float> entry in m_thiefDamage)
                    elimination |= entry.Key != null && !entry.Key.IsAlive;
                ConfirmHostileHitTargetRpc(Owner, elimination);
            }
            foreach (KeyValuePair<TruckController, float> entry in m_truckDamage)
                entry.Key.ApplyBulletDamageServer(entry.Value);
            foreach (var entry in m_hoverboardDamage)
                entry.Key.ApplyBulletDamageServer(entry.Value, m_health);
            foreach (var entry in m_pedestrianDamage)
            {
                RaycastHit bloodHit = m_bloodHits[entry.Key];
                entry.Key.ApplyBulletDamageServer(entry.Value, bloodHit.point, (bloodHit.point - origin).normalized, m_health);
            }
            foreach (KeyValuePair<TrafficVehicleController, float> entry in m_trafficVehicleDamage)
                entry.Key.ApplyBulletDamageServer(entry.Value, m_health);
            foreach (var sample in m_damageSamples.Values) sample.Report(this, weapon.Type);
            m_damageSamples.Clear();
            return ends;
        }

        private void RecordImpact(Component target, Vector3 point)
        {
            if (Owner.IsValid && !m_damageSamples.ContainsKey(target))
                m_damageSamples.Add(target, new DamageSample(target, point));
        }

        private static WeaponImpactSurface ClassifySurface(Collider collider)
        {
            if (collider == null) return WeaponImpactSurface.None;
            if (collider.GetComponentInParent<JetpackFlyerController>() != null) return WeaponImpactSurface.Metal;
            if (collider.GetComponentInParent<CouchGuys.Gameplay.Balloon.BalloonBuddy>() != null ||
                collider.GetComponentInParent<PlayerHealth>() != null ||
                collider.GetComponentInParent<ThiefHealth>() != null ||
                collider.GetComponentInParent<CouchGuys.Gameplay.Pedestrians.PedestrianController>() != null)
                return WeaponImpactSurface.Enemy;
            if (collider.GetComponentInParent<TruckController>() != null)
                return WeaponImpactSurface.Metal;
            if (collider.GetComponentInParent<MagneticHoverboardController>() != null)
                return WeaponImpactSurface.Metal;
            if (collider.GetComponentInParent<TrafficVehicleController>() != null)
                return WeaponImpactSurface.Metal;
            var authoredSurface = collider.GetComponentInParent<WeaponSurface>();
            if (authoredSurface != null) return authoredSurface.Surface;
            if (collider is TerrainCollider || collider.GetComponentInParent<Terrain>() != null)
                return WeaponImpactSurface.Terrain;
            string objectName = collider.name.ToLowerInvariant();
            if (objectName.Contains("road") || objectName.Contains("asphalt") || objectName.Contains("concrete"))
                return WeaponImpactSurface.Wall;
            if (objectName.Contains("ground") ||
                objectName.Contains("grass") || objectName.Contains("terrain"))
                return WeaponImpactSurface.Terrain;
            if (objectName.Contains("metal") || objectName.Contains("vehicle") ||
                objectName.Contains("car") || objectName.Contains("truck"))
                return WeaponImpactSurface.Metal;
            return WeaponImpactSurface.Wall;
        }

        private bool TryGetNearestNonSelfHit(Vector3 origin, Vector3 direction, float range,
            out RaycastHit nearest, TruckController ignoredTruck = null)
        {
            int hitCount = Physics.RaycastNonAlloc(origin, direction, m_hits, range,
                m_hitMask, QueryTriggerInteraction.Collide);
            float nearestDistance = float.PositiveInfinity;
            nearest = default;
            bool found = false;
            for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
            {
                RaycastHit hit = m_hits[hitIndex];
                if (ignoredTruck != null && ignoredTruck.IgnoreHoverCollider(hit.collider)) continue;
                if (!CouchGuys.Gameplay.Pedestrians.PedestrianController.IsBulletHit(hit.collider) ||
                    hit.collider.GetComponentInParent<PlayerWeaponController>() == this ||
                    hit.distance >= nearestDistance) continue;
                nearestDistance = hit.distance;
                nearest = hit;
                found = true;
            }
            return found;
        }

        private static float CalculateAimTraceDistance(
            Vector3 aimOrigin, Vector3 aimDirection, Vector3 muzzle, float weaponRange)
        {
            // Ray/sphere intersection: the sphere is the muzzle's reachable range and
            // the ray is the exact centre-screen reticle ray. The far intersection is
            // therefore an exact convergence point without shortening or overshooting
            // the weapon's range.
            Vector3 muzzleToAimOrigin = aimOrigin - muzzle;
            float projected = Vector3.Dot(muzzleToAimOrigin, aimDirection);
            float discriminant = projected * projected -
                (muzzleToAimOrigin.sqrMagnitude - weaponRange * weaponRange);
            if (discriminant < 0f)
            {
                return weaponRange;
            }

            return Mathf.Max(0f, -projected + Mathf.Sqrt(discriminant));
        }

        [Server]
        private void FinishReloadServer()
        {
            int index = m_reloadingIndex;
            m_reloadingIndex = -1;
            WeaponDefinition weapon = GetWeapon(index);
            if (weapon == null) return;
            int transfer = Mathf.Min(weapon.MagazineCapacity - m_magazine[index], m_reserve[index]);
            m_magazine[index] += transfer;
            m_reserve[index] -= transfer;
            if (Owner.IsValid)
            {
                SendWeaponStateTargetRpc(
                    Owner,
                    index,
                    m_magazine[index],
                    m_reserve[index],
                    false);
            }
        }

        private void SendWeaponStateTargetRpc(NetworkConnection connection, int index, int magazine,
            int reserve, bool reloading)
        {
            float duration = reloading ? ReloadDuration(GetWeapon(index)) : 0f;
            ReceiveWeaponStateTargetRpc(connection, index, magazine, reserve, reloading,
                reloading ? Mathf.Max(0f, m_reloadCompleteAt - Time.time) : 0f, duration);
        }

        [TargetRpc]
        private void ReceiveWeaponStateTargetRpc(NetworkConnection connection, int index, int magazine,
            int reserve, bool reloading, float reloadRemaining, float reloadDuration)
        {
            if (!ValidIndex(index)) return;
            m_magazine[index] = magazine;
            m_reserve[index] = reserve;
            m_pendingLocalShots[index] = 0;
            if (reloading || index == m_localReloadIndex || index == m_equippedIndex.Value)
            {
                m_localReloading = reloading;
                m_localReloadIndex = reloading ? index : -1;
                m_localReloadDuration = reloadDuration;
                float latency = IsServerInitialized ? 0f : TimeManager.HalfRoundTripTime * 0.001f;
                m_localReloadCompleteAt = Time.time + Mathf.Max(0f, reloadRemaining - latency);
            }
            if (reloading)
                EndLocalRifleBurst();
        }

        [TargetRpc]
        private void ConfirmHostileHitTargetRpc(NetworkConnection connection, bool elimination)
        {
            if (IsOwner) LocalHitConfirmed?.Invoke(elimination);
        }

        // The board already traced from its barrel, excluding itself and the mounted driver.
        [Server]
        internal void FireMinigunServer(MagneticHoverboardController board, Vector3 muzzle,
            Vector3 direction, RaycastHit? hit)
        {
            if (board == null || board.Driver != NetworkObject) return;
            WeaponDefinition gun = board.WeaponSettings.Minigun;
            if (hit.HasValue)
            {
                var ends = ResolveWeaponHitsServer(muzzle, direction, gun, out var normals, out var surfaces, null, hit);
                ShowMinigunObserversRpc(board, muzzle, ends[0], normals[0], surfaces[0]);
            }
            else ShowMinigunObserversRpc(board, muzzle, muzzle + direction * gun.Range, Vector3.zero,
                (byte)WeaponImpactSurface.None);
        }

        [ObserversRpc]
        private void ShowMinigunObserversRpc(MagneticHoverboardController board, Vector3 muzzle,
            Vector3 end, Vector3 normal, byte surface)
        {
            if (board == null) return;
            var settings = board.WeaponSettings;
            m_audio?.PlayShot(PlayerWeaponType.AssaultRifle, muzzle, shotClips: settings.ShotClips,
                shotVolume: settings.ShotVolume);
            m_effects?.PlayShot(settings.Minigun, muzzle, new[] { end }, new[] { normal },
                new[] { surface }, IsOwner);
            if (IsOwner) GetComponent<PlayerHoverboardInteractor>()?.NotifyBoardShot();
        }

        // Called only by the server-owned turret loop; mounted guns do not consume inventory ammo.
        [Server]
        internal bool FirePatrolRifleServer(PoliceCar patrol, Vector3 origin, Vector3 direction,
            RaycastHit hit, float damage)
        {
            if (!IsServerInitialized || !m_health.IsAlive || m_health.IsKnockedDown ||
                !TryGetComponent(out PlayerTruckInteractor rider) || rider.CurrentPatrol != patrol) return false;
            var rifle = AssaultRifleDefinition;
            if (rifle == null) return false;
            if (hit.collider != null)
                ResolveWeaponHitsServer(origin, direction, rifle, out _, out _, null, hit,
                    damage / Mathf.Max(.001f, rifle.DamageAtDistance(hit.distance)));
            return true;
        }

        [Server]
        internal void FireTruckRifleServer(TruckController truck, Vector3 muzzle, Vector3 direction)
        {
            if (truck == null || !TryGetComponent(out PlayerTruckInteractor rider) ||
                rider.CurrentTruck != truck || rider.IsDriver || !m_health.IsAlive || m_health.IsKnockedDown) return;
            WeaponDefinition weapon = AssaultRifleDefinition;
            if (weapon == null) return;
            Vector3[] ends = ResolveHitsServer(muzzle, direction, weapon, out var normals, out var surfaces, truck);
            ShowTruckRifleObserversRpc(muzzle, ends, normals, surfaces);
        }

        [ObserversRpc(RunLocally = true)]
        private void ShowTruckRifleObserversRpc(Vector3 muzzle, Vector3[] ends, Vector3[] normals, byte[] surfaces)
        {
            WeaponDefinition weapon = AssaultRifleDefinition;
            m_audio?.PlayShot(PlayerWeaponType.AssaultRifle, muzzle, null);
            if (IsClientInitialized) m_effects?.PlayShot(weapon, muzzle, ends, normals, surfaces, IsOwner);
            if (IsOwner) LocalShotFired?.Invoke(PlayerWeaponType.AssaultRifle);
        }

        [ObserversRpc(RunLocally = true)]
        private void ShowShotObserversRpc(int weaponIndex, Vector3 muzzle, Vector3[] ends,
            Vector3[] normals, byte[] surfaces)
        {
            WeaponDefinition weapon = GetWeapon(weaponIndex);
            // Gameplay is resolved from the server's authoritative muzzle. Render from
            // this observer's live socket so hover/recoil animation cannot make the
            // tracer appear to originate beside the barrel.
            Vector3 visualMuzzle = ValidIndex(weaponIndex) && m_muzzles[weaponIndex] != null
                ? m_muzzles[weaponIndex].position
                : muzzle;
            if (weapon?.Type != PlayerWeaponType.GnomeRailgun && !IsOwner && weapon != null)
                m_audio?.PlayShot(weapon.Type == PlayerWeaponType.BalloonGun ? m_balloonSettings.ShotAudioProfile : weapon.Type, visualMuzzle, m_muzzles[weaponIndex]);
            // The owner already received recoil alongside predicted shot audio.
            if (IsClientInitialized) m_effects?.PlayShot(weapon, visualMuzzle, ends, normals, surfaces, false);
            m_animationDriver?.PlayWeaponShot(weaponIndex == (int)PlayerWeaponType.GnomeRailgun ? PlayerWeaponType.Shotgun : weaponIndex == (int)PlayerWeaponType.BalloonGun ? PlayerWeaponType.Pistol : (PlayerWeaponType)weaponIndex);
            m_faceExpression ??= GetComponent<RobotFaceExpressionController>();
            m_faceExpression?.NotifyShot((PlayerWeaponType)weaponIndex);
            if (IsOwner) LocalShotFired?.Invoke((PlayerWeaponType)weaponIndex);
            ShotPresented?.Invoke((PlayerWeaponType)weaponIndex);
            if (weapon != null)
            {
                m_visualRecoil = Mathf.Min(weapon.Recoil * 1.8f, m_visualRecoil + weapon.Recoil);
                m_visualRecoilDistance = Mathf.Min(weapon.RecoilDistance * 1.8f,
                    m_visualRecoilDistance + weapon.RecoilDistance);
            }
        }

        private void OnEquippedChanged(int previous, int next, bool asServer) => ApplyEquippedWeapon(next);

        private void UpdateLocalRifleBurst()
        {
            if (!IsOwner || !m_localRifleBurstActive)
                return;

            bool interrupted = m_input == null || !m_input.isActiveAndEnabled || !m_input.ShootHeld ||
                m_health == null || !m_health.IsAlive || m_health.IsKnockedDown ||
                m_equippedIndex.Value != (int)PlayerWeaponType.AssaultRifle || m_localReloading ||
                (m_couchCarrier != null && m_couchCarrier.HandsBusy);
            if (interrupted)
                EndLocalRifleBurst();
        }

        private void EndLocalRifleBurst()
        {
            if (!m_localRifleBurstActive)
                return;

            m_localRifleBurstActive = false;
            int rifleIndex = (int)PlayerWeaponType.AssaultRifle;
            Vector3 muzzle = GetMuzzlePosition(rifleIndex, transform.position);
            m_audio?.PlayRifleStop(muzzle);
            if (IsClientInitialized)
                EndRifleBurstServerRpc();
        }

        [ServerRpc]
        private void EndRifleBurstServerRpc() => EndRifleBurstServer();

        [Server]
        private void EndRifleBurstServer()
        {
            if (!m_serverRifleBurstActive)
                return;

            m_serverRifleBurstActive = false;
            int rifleIndex = (int)PlayerWeaponType.AssaultRifle;
            Vector3 muzzle = GetMuzzlePosition(rifleIndex, transform.position);
            PlayRifleStopObserversRpc(muzzle);
        }

        [ObserversRpc(RunLocally = true)]
        private void PlayRifleStopObserversRpc(Vector3 muzzle)
        {
            if (!IsOwner)
                m_audio?.PlayRifleStop(muzzle);
        }

        private void ApplyEquippedWeapon(int index)
        {
            if (index == (int)PlayerWeaponType.GrappleGun && IsOwner)
                m_nextLocalRequestTime = Time.time + m_switchDuration;
            m_localReloading = false;
            System.Array.Clear(m_pendingLocalShots, 0, m_pendingLocalShots.Length);
            SetModelVisibility(index);
            m_animationDriver?.SetEquippedWeapon(ValidIndex(index) ?
                (index == GrillIndex ? 1 : index == (int)PlayerWeaponType.BaseballBat ? 0 : index == (int)PlayerWeaponType.GrappleGun || index == (int)PlayerWeaponType.BalloonGun ? 1 : index == (int)PlayerWeaponType.RocketLauncher || index == (int)PlayerWeaponType.GnomeRailgun ? 3 : index + 1) : 0);
            m_animationDriver?.SetBaseballBatEquipped(index == (int)PlayerWeaponType.BaseballBat);
            m_animationDriver?.SetWeaponSupportGrip(index == (int)PlayerWeaponType.GnomeRailgun && m_weaponModels[index] != null
                ? FindDescendant(m_weaponModels[index], "LeftHandSocket") : null);
            LocalReticleChanged?.Invoke(GetWeaponReticle(index));
        }

        private void SetModelVisibility(int equippedIndex)
        {
            if ((m_couchCarrier != null && m_couchCarrier.HandsBusy) || WheelieIsHelping) equippedIndex = -1;
            if (m_healingModels != null)
                for (int i = 0; i < m_healingModels.Length; i++)
                    if (m_healingModels[i] != null)
                        m_healingModels[i].gameObject.SetActive(equippedIndex == HealingItemCatalogue.FirstInventoryId + i);
            if (m_weaponModels == null) return;
            for (int i = 0; i < m_weaponModels.Length; i++)
                if (m_weaponModels[i] != null)
                {
                    m_weaponModels[i].localRotation = m_weaponBaseRotations[i];
                    m_weaponModels[i].localPosition = m_weaponBasePositions[i];
                    m_weaponModels[i].gameObject.SetActive(i == equippedIndex);
                }
            m_visualRecoil = 0f;
            m_visualRecoilDistance = 0f;
        }

        private void ResolveModelReferences()
        {
            if (m_weaponModels == null || m_weaponModels.Length != WeaponCount)
                System.Array.Resize(ref m_weaponModels, WeaponCount);
            if (m_muzzles == null || m_muzzles.Length != WeaponCount)
                System.Array.Resize(ref m_muzzles, WeaponCount);

            string[] names = { "Weapon_Pistol", "Weapon_AssaultRifle", "Weapon_Shotgun", "Weapon_GrappleGun", "Weapon_RocketLauncher", "Weapon_BaseballBat", null, null, null, "Weapon_BalloonGun", "Weapon_GnomeRailgun", "Weapon_Grillnade" };
            EnsureGrappleModel();
            // Resolve the existing grip before instantiating the saved balloon-gun asset.
            m_weaponModels[(int)PlayerWeaponType.GrappleGun] ??= FindDescendant(transform, "Weapon_GrappleGun");
            EnsureBalloonModel();
            EnsureRailgunModel();
            EnsureGrillnade();
            for (int i = 0; i < WeaponCount; i++)
            {
                if (!ValidIndex(i)) continue;
                m_weaponModels[i] ??= FindDescendant(transform, names[i]);
                if (m_weaponModels[i] != null)
                {
                    m_weaponBaseRotations[i] = m_weaponModels[i].localRotation;
                    m_weaponBasePositions[i] = m_weaponModels[i].localPosition;
                }
                if (m_muzzles[i] == null && m_weaponModels[i] != null)
                    m_muzzles[i] = FindMuzzleDescendant(m_weaponModels[i]);
            }
        }

        private Vector3 GetMuzzlePosition(int index, Vector3 fallback)
        {
            if (!ValidIndex(index)) return fallback;
            // Animation, hover and recoil must never lower a rocket spawn into the ground.
            // The stable fallback also covers older scene instances without a saved socket.
            if (index == (int)PlayerWeaponType.RocketLauncher)
                return m_rocketLaunchSocket != null ? m_rocketLaunchSocket.position :
                    transform.TransformPoint(new Vector3(0f, .9f, .65f));
            m_hoverVfx ??= GetComponent<RobotHoverVFX>();
            Vector3 visualOffset = m_hoverVfx != null ? m_hoverVfx.VisualWorldOffset : Vector3.zero;
            if (m_muzzles[index] != null) return m_muzzles[index].position - visualOffset;
            // Never make a player projectile appear at the centre-screen camera
            // just because an imported model is missing its muzzle socket.
            return m_weaponModels[index] != null ? m_weaponModels[index].position - visualOffset : fallback;
        }

        private WeaponDefinition GetWeapon(int index) => m_wheelieSettings != null ? m_wheelieSettings.GetWeapon(index) :
            index == GrillIndex ? m_grillWeapon :
            index == (int)PlayerWeaponType.GnomeRailgun ? m_railgunSettings?.Weapon :
            index == (int)PlayerWeaponType.BalloonGun ? m_balloonSettings?.Weapon :
            ValidIndex(index) && m_weapons != null && index < m_weapons.Length ? m_weapons[index] : null;

        private ReticleSettings GetWeaponReticle(int index) => GetWeapon(index)?.ReticleSettings ??
            (index == (int)PlayerWeaponType.GrappleGun || index == (int)PlayerWeaponType.BalloonGun || index == (int)PlayerWeaponType.GnomeRailgun ? GetWeapon((int)PlayerWeaponType.Pistol)?.ReticleSettings : null);

        private void EnsureWeaponDefinitions()
        {
            if (m_wheelieSettings != null) return;
            WeaponDefinition[] defaults = WeaponDefinition.CreateDefaults();
            if (m_weapons == null || m_weapons.Length != WeaponCount)
                System.Array.Resize(ref m_weapons, WeaponCount);
            for (int i = 0; i < defaults.Length; i++) m_weapons[i] ??= defaults[i];
        }

        private static bool ValidIndex(int index) => index >= 0 && (index < 6 || index == (int)PlayerWeaponType.BalloonGun || index == (int)PlayerWeaponType.GnomeRailgun || index == GrillIndex);

        private static Transform FindDescendant(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            return null;
        }

        private static Transform FindMuzzleDescendant(Transform weaponModel)
        {
            foreach (Transform child in weaponModel.GetComponentsInChildren<Transform>(true))
            {
                // Blender gives duplicate object names numeric suffixes on FBX import
                // (Muzzle, Muzzle.001, Muzzle.002). Each search is scoped to one
                // weapon model, so the suffixed socket is still unambiguous.
                if (child.name == "Muzzle" ||
                    child.name.StartsWith("Muzzle.", System.StringComparison.Ordinal))
                {
                    return child;
                }
            }

            return null;
        }

        private static Vector3 ApplySpread(Vector3 forward, float spreadDegrees)
        {
            if (spreadDegrees <= 0f) return forward;
            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
            Vector2 spread = Random.insideUnitCircle * Mathf.Tan(spreadDegrees * Mathf.Deg2Rad);
            return rotation * new Vector3(spread.x, spread.y, 1f).normalized;
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            m_weapons = WeaponDefinition.CreateDefaults();
            ResolveModelReferences();
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            m_switchDuration = Mathf.Max(0f, m_switchDuration);
            m_maximumAimOriginDistance = Mathf.Max(0.5f, m_maximumAimOriginDistance);
            EnsureWeaponDefinitions();
        }
#endif
    }
}
