using CouchGuys.Gameplay.Sled;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed partial class PlayerWeaponController
    {
        [Header("Jetpack")]
        [SerializeField] private JetpackSettings m_jetpackSettings;
        [Tooltip("Saved cube mounted on the player's back; visible in every inventory selection.")]
        [SerializeField] private Transform m_jetpackModel;
        private readonly SyncVar<bool> m_jetpackActive = new();
        private readonly SyncVar<float> m_jetpackFuel = new();
        private readonly SyncVar<float> m_jetpackCooldown = new();
        private readonly SyncVar<float> m_jetpackFlightRemaining = new();
        private ThirdPersonPlayerController m_jetpackMotor;
        private AudioSource m_jetpackAudio;
        private JetpackSmoke m_jetpackSmoke;
        public JetpackSettings JetpackDefinition => m_jetpackSettings;
        public bool HasJetpack => FindJetpackSlot() >= 0;
        public bool JetpackSelected => GetInventoryWeaponIndex(SelectedHotbarSlot) == (int)PlayerWeaponType.Jetpack;
        public float JetpackFuelSeconds => m_jetpackFuel.Value;
        public float JetpackCooldownSeconds => m_jetpackCooldown.Value;
        public bool JetpackActive => m_jetpackActive.Value;
        public float JetpackFuelFraction => m_jetpackSettings != null ? Mathf.Clamp01(m_jetpackFuel.Value / m_jetpackSettings.TotalUsageSeconds) : 0f;
        public float JetpackFlightFraction => m_jetpackSettings != null ? Mathf.Clamp01(m_jetpackFlightRemaining.Value / m_jetpackSettings.FlightSeconds) : 0f;
        public float JetpackCooldownProgress => m_jetpackSettings != null && m_jetpackSettings.CooldownSeconds > 0f ?
            Mathf.Clamp01(1f - m_jetpackCooldown.Value / m_jetpackSettings.CooldownSeconds) : 1f;
        public float JetpackHorizontalSpeed => m_jetpackSettings != null ? m_jetpackSettings.HorizontalSpeed *
            (m_couchCarrier != null && m_couchCarrier.IsCarrying ? m_jetpackSettings.CarryHorizontalMultiplier : 1f) : 0f;
        public float JetpackRiseSpeed => m_jetpackSettings != null ? m_jetpackSettings.RiseSpeed *
            (m_couchCarrier != null && m_couchCarrier.IsCarrying ? m_jetpackSettings.CarryRiseMultiplier : 1f) : 0f;
        public bool CanFlyWithJetpack => isActiveAndEnabled && HasJetpack && m_jetpackSettings != null &&
            m_health != null && m_health.IsAlive && !m_health.IsKnockedDown &&
            !(TryGetComponent(out PlayerTruckInteractor truck) && truck.CurrentTruck != null) &&
            !(TryGetComponent(out PlayerHoverboardInteractor board) && board.IsMounted) &&
            m_jetpackMotor != null && !m_jetpackMotor.MovementLocked && !m_jetpackMotor.ExternalControlPaused;

        private void InitializeJetpack()
        {
            m_jetpackSettings ??= Resources.Load<JetpackSettings>(JetpackSettings.ResourcesPath);
            m_jetpackMotor = GetComponent<ThirdPersonPlayerController>();
        }

        private int FindJetpackSlot()
        {
            for (int slot = 0; slot < m_inventory.Count; slot++)
                if (m_inventory[slot] == (int)PlayerWeaponType.Jetpack) return slot;
            return -1;
        }

        [Server]
        public bool AcquireJetpackServer(float fuel = -1f, float readyAt = 0f)
        {
            if (!CanHandleWeaponServer || m_jetpackSettings == null || HasJetpack) return false;
            int slot = FindEmptyItemSlot();
            if (slot < 0) return false;
            m_jetpackFuel.Value = fuel < 0f ? m_jetpackSettings.TotalUsageSeconds :
                Mathf.Clamp(fuel, 0f, m_jetpackSettings.TotalUsageSeconds);
            m_jetpackCooldown.Value = Mathf.Max(0f, readyAt - Time.time);
            m_jetpackFlightRemaining.Value = Mathf.Min(m_jetpackSettings.FlightSeconds, m_jetpackFuel.Value);
            m_jetpackActive.Value = false;
            m_inventory[slot] = (int)PlayerWeaponType.Jetpack;
            m_healingQuantities[slot] = 0;
            if (m_equippedIndex.Value < 0) EquipInventorySlotServer(slot);
            return true;
        }

        // Called by the owner motor before its ordinary grounded jump, so a ground
        // jump cannot also activate the pack on its takeoff frame. A second press
        // during flight stops thrust without triggering the overheat cooldown.
        public void TryToggleJetpackInAir()
        {
            if (!IsOwner || !IsClientInitialized || !CanFlyWithJetpack || m_jetpackMotor.IsGrounded) return;
            if (!m_jetpackActive.Value && (m_jetpackFuel.Value <= 0f || m_jetpackCooldown.Value > 0f)) return;
            ToggleJetpackServerRpc();
        }

        [ServerRpc]
        private void ToggleJetpackServerRpc()
        {
            if (m_jetpackActive.Value)
            {
                // Keep the remaining flight allowance; toggling must not reset heat.
                m_jetpackActive.Value = false;
                return;
            }
            if (!CanFlyWithJetpack || m_jetpackFuel.Value <= 0f ||
                m_jetpackCooldown.Value > 0f || IsJetpackGroundedServer()) return;
            StopGrappleServer();
            GetComponent<PlayerEmoteController>()?.InterruptServer();
            m_jetpackActive.Value = true;
        }

        private bool IsJetpackGroundedServer()
        {
            // Remote motors do not update isGrounded. Character presets also have
            // different capsule offsets, so measure from the actual capsule feet.
            var capsule = GetComponent<CharacterController>();
            Vector3 feet = capsule != null ? transform.TransformPoint(capsule.center) -
                Vector3.up * (capsule.height * .5f * Mathf.Abs(transform.lossyScale.y)) : transform.position;
            Transform carried = m_couchCarrier != null && m_couchCarrier.CarriedCouch != null ?
                m_couchCarrier.CarriedCouch.transform : null;
            foreach (RaycastHit hit in Physics.RaycastAll(feet + Vector3.up * .2f,
                         Vector3.down, .25f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.transform.root != transform.root && (carried == null || !hit.transform.IsChildOf(carried)) &&
                    hit.normal.y > .5f) return true;
            return false;
        }

        private void UpdateJetpack()
        {
            if (m_jetpackModel != null && m_jetpackModel.gameObject.activeSelf != HasJetpack)
                m_jetpackModel.gameObject.SetActive(HasJetpack);
            UpdateJetpackAudio();
            if (!IsServerInitialized) return;
            m_jetpackCooldown.Value = Mathf.Max(0f, m_jetpackCooldown.Value - Time.deltaTime);
            if (!m_jetpackActive.Value)
            {
                if (HasJetpack && m_jetpackSettings != null)
                {
                    float recovered = m_jetpackSettings.CooldownSeconds > 0f ?
                        Time.deltaTime * m_jetpackSettings.FlightSeconds / m_jetpackSettings.CooldownSeconds :
                        m_jetpackSettings.FlightSeconds;
                    m_jetpackFlightRemaining.Value = Mathf.Min(m_jetpackSettings.FlightSeconds,
                        m_jetpackFuel.Value, m_jetpackFlightRemaining.Value + recovered);
                }
                return;
            }
            if (!CanFlyWithJetpack)
            {
                StopJetpackServer();
                return;
            }
            float spent = Mathf.Min(Time.deltaTime, m_jetpackFlightRemaining.Value, m_jetpackFuel.Value);
            m_jetpackFuel.Value = Mathf.Max(0f, m_jetpackFuel.Value - spent);
            m_jetpackFlightRemaining.Value = Mathf.Max(0f, m_jetpackFlightRemaining.Value - spent);
            if (m_jetpackFuel.Value <= 0f || m_jetpackFlightRemaining.Value <= 0f) StopJetpackServer();
        }

        private void UpdateJetpackAudio()
        {
            // Presentation follows replicated flight, including remote players and late observers.
            // A dedicated server never creates a voice.
            if (!IsClientInitialized || !HasJetpack || !m_jetpackActive.Value)
            {
                StopJetpackAudio();
                return;
            }
            if (m_jetpackAudio == null)
            {
                if (m_jetpackSettings == null || m_jetpackSettings.FlightAudioPrefab == null) return;
                Transform mount = m_jetpackModel != null ? m_jetpackModel : transform;
                m_jetpackAudio = Instantiate(m_jetpackSettings.FlightAudioPrefab, mount, false);
            }
            if (m_jetpackAudio.isActiveAndEnabled && !m_jetpackAudio.isPlaying)
                m_jetpackAudio.Play();
        }

        private void StopJetpackAudio()
        {
            if (m_jetpackAudio != null) m_jetpackAudio.Stop();
        }

        private void UpdateJetpackSmoke()
        {
            bool thrusting = IsClientInitialized && HasJetpack && m_jetpackActive.Value;
            if (thrusting && m_jetpackSmoke == null && m_jetpackModel != null &&
                m_jetpackSettings != null && m_jetpackSettings.SmokePrefab != null)
            {
                // Keep smoke outside the model so dropping the pack doesn't hide its live trail.
                m_jetpackSmoke = Instantiate(m_jetpackSettings.SmokePrefab, transform, false);
                m_jetpackSmoke.Follow(m_jetpackModel);
            }
            if (m_jetpackSmoke != null) m_jetpackSmoke.Present(thrusting);
        }

        public override void OnStopClient()
        {
            StopJetpackAudio();
            if (m_jetpackSmoke != null) m_jetpackSmoke.Present(false);
            base.OnStopClient();
        }

        private void StopJetpackServer()
        {
            if (!m_jetpackActive.Value) return;
            m_jetpackActive.Value = false;
            m_jetpackFlightRemaining.Value = 0f;
            m_jetpackCooldown.Value = m_jetpackSettings != null ? m_jetpackSettings.CooldownSeconds : 0f;
        }

        private bool ReleaseJetpackServer(Vector3 position, Quaternion rotation, Vector3 velocity,
            SledController sled = null, bool thrown = false)
        {
            float cooldown = m_jetpackActive.Value ? m_jetpackSettings.CooldownSeconds : m_jetpackCooldown.Value;
            WeaponPickup pickup = WeaponPickup.SpawnServer(PlayerWeaponType.Jetpack, position, rotation,
                velocity, jetpackFuel: m_jetpackFuel.Value, jetpackReadyAt: Time.time + cooldown);
            if (pickup == null) return false;
            if (sled != null && !sled.TryStoreWeaponServer(pickup))
            {
                Despawn(pickup.NetworkObject);
                return false;
            }
            IgnoreReleasedItemCollisions(pickup);
            if (thrown) RecyclingBin.FindThrowTarget(this, position)?.GuideThrowServer(pickup);
            StopJetpackServer();
            int slot = FindJetpackSlot();
            if (slot >= 0) m_inventory[slot] = -1;
            if (JetpackSelected || m_equippedIndex.Value == (int)PlayerWeaponType.Jetpack) m_equippedIndex.Value = -1;
            m_jetpackFuel.Value = 0f;
            PlayReleaseAudioServer(thrown, sled != null);
            return true;
        }
    }
}
