using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Traffic;
using System;
using System.Collections.Generic;
using CouchGuys.Networking;
using CouchGuys.Input;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.ProceduralGeneration;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>Server-owned health and replicated knockdown state for a network player.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : NetworkBehaviour
    {
        internal PolicePhase WantedPhase { get; private set; }
        internal int WantedLevel { get; private set; }
        internal event Action<PolicePhase, int> WantedChanged;

        internal void NotifyWantedServer(PolicePhase phase, int level)
        {
            if (IsSpawned && Owner.IsValid && Owner.IsActive)
                WantedTargetRpc(Owner, phase, level);
        }

        [TargetRpc]
        private void WantedTargetRpc(NetworkConnection connection, PolicePhase phase, int level)
        {
            WantedPhase = phase;
            WantedLevel = level;
            WantedChanged?.Invoke(phase, level);
        }

        private static readonly List<PlayerHealth> s_instances = new();

        [Header("Health")]
        [SerializeField, Min(1f)] private float m_maxHealth = 100f;
        [SerializeField] private WheelieSettings m_wheelieSettings;
        [Tooltip("One damage event at or above this fraction of maximum health causes a knockdown.")]
        [SerializeField, Range(0.01f, 1f)] private float m_knockdownDamageFraction = 0.25f;

        [Header("Death And Respawn")]
        [SerializeField, Min(0.1f)] private float m_respawnDelay = 30f;
        [SerializeField, Min(1f)] private float m_giveUpCountdownMultiplier = 4f;
        [SerializeField, Min(0.1f)] private float m_reviveDuration = 3f;
        [SerializeField, Min(0.1f)] private float m_reviveRange = 1.8f;

        [Header("Knockdown")]
        [SerializeField, Min(0.1f)] private float m_knockdownDuration = 2.25f;
        [SerializeField, Min(0.1f)] private float m_ringRecoveryDuration = 0.45f;
        [Header("Knockdown Motion")]
        [SerializeField, Min(0f)] private float m_upwardImpulse = 2.5f;
        [SerializeField, Range(10f, 90f)] private float m_fallAngle = 78f;
        [SerializeField, Min(1f)] private float m_fallDegreesPerSecond = 360f;
        [SerializeField, Min(1f)] private float m_getUpDegreesPerSecond = 180f;
        [SerializeField] private Transform m_visualRoot;
        [SerializeField, Range(0f, 1.5f)] private float m_squashStrength = 1f;
        private readonly Feedback.VisualSquash m_shape = new();
        private float m_nextWallSquash;

        internal void StretchOnTakeoff() => m_shape.Play(m_visualRoot, Vector3.up, .06f * m_squashStrength, .24f);

        internal void SquashOnLanding(float speed)
        {
            if (!IsKnockedDown && speed > 2.5f)
                m_shape.Play(m_visualRoot, Vector3.up, -Mathf.Lerp(.03f, .09f,
                    Mathf.InverseLerp(2.5f, 15f, speed)) * m_squashStrength, .28f);
        }

        internal void SquashAtWall(Vector3 normal, float speed)
        {
            if (speed < 4f || Time.time < m_nextWallSquash) return;
            m_nextWallSquash = Time.time + .28f;
            m_shape.Play(m_visualRoot, normal, -Mathf.Lerp(.035f, .085f,
                Mathf.InverseLerp(4f, 14f, speed)) * m_squashStrength, .22f);
        }
        [SerializeField] private ThirdPersonPlayerController m_playerController;

        [Header("Explosion Tumble")]
        [SerializeField, Min(0f)] private float m_tumbleDegreesPerSecond = 820f;
        [SerializeField, Min(0f)] private float m_tumblePivotHeight = 1.1f;
        [SerializeField, Min(.01f)] private float m_tumbleSettleSeconds = .14f;
        private Vector3 m_visualBasePosition;
        private Vector3 m_tumbleAxis;
        private float m_tumbleSpeed, m_tumbleTwist, m_tumbleTime, m_tumbleWeight;
        private float m_lastTumbleHeight, m_stillTime;
        private bool m_tumbling, m_leftGround;

        [Header("Downed Smoke")]
        [SerializeField] private ParticleSystem m_downedSmoke;
        [Tooltip("Body-space emitter position, before the world-space height is added.")]
        [SerializeField] private Vector3 m_smokeBodyOffset = new(0f, 0.9f, 0f);
        [SerializeField, Min(0f)] private float m_smokeHeight = 0.65f;

        private readonly SyncVar<float> m_currentHealth = new();
        private readonly SyncVar<bool> m_knockedDown = new();
        private readonly SyncVar<Vector3> m_knockdownDirection = new(Vector3.forward);
        private readonly SyncVar<bool> m_returningToRing = new();
        private DebugCouchBotController m_ringRecoveryBot;
        private bool m_localRingRecovery;
        private bool m_recoveryReported;
        private float m_ringRecoveryElapsed;
        private readonly SyncVar<int> m_aiTeammateIndex = new(-1);

        private readonly SyncVar<float> m_downedRemaining = new();
        private readonly SyncVar<float> m_reviveProgress = new();
        private readonly SyncVar<NetworkObject> m_reviver = new();
        private PlayerHealth m_activeReviveTarget;
        private PlayerHealth m_localReviveTarget;
        private PlayerInputReader m_input;
        private PlayerCouchCarrier m_carrier;
        private PlayerTruckInteractor m_truck;
        private Vector3 m_deathPosition;
        private float m_reviveStartedAt, m_reviveLeaseUntil, m_nextReviveHeartbeat, m_nextStatePublish;
        private Quaternion m_visualBaseRotation;
        private float m_visualFallProgress;
        private float m_recoverAtServerTime;
        private float m_respawnAtServerTime = float.PositiveInfinity;
        private float m_pausedRespawnRemaining = -1f;
        private bool m_localGiveUpHeld;
        private float m_nextGiveUpHeartbeat, m_giveUpLeaseUntil, m_lastGiveUpUpdate;
        private float m_nextRespawnAttempt;
        private double m_nextFountainLaunchAt;
        private PlayerHoverboardInteractor m_hoverboard;
        private RobotFaceExpressionController m_faceExpression;

        public event Action<float, float> HealthChanged;
        public event Action<bool> KnockdownChanged;
        public event Action Died;
        internal event Action DamageReceivedServer;
        public event Action Respawned;

        public static IReadOnlyList<PlayerHealth> Instances => s_instances;

        public bool CanHeal => IsAlive && !IsKnockedDown && CurrentHealth < MaximumHealth;

        [Server]
        public bool TryHealPercentageServer(float percentage)
        {
            if (!CanHeal || float.IsNaN(percentage) || float.IsInfinity(percentage) || percentage <= 0f) return false;
            m_currentHealth.Value = Mathf.Min(MaximumHealth, m_currentHealth.Value + MaximumHealth * Mathf.Clamp(percentage, 0f, 100f) / 100f);
            return true;
        }

        public float CurrentHealth => m_currentHealth.Value;
        public float MaximumHealth => m_wheelieSettings != null ? m_wheelieSettings.MaximumHealth : m_maxHealth;
        public bool IsAlive => m_currentHealth.Value > 0f;
        public bool IsDowned => !IsAlive && m_knockedDown.Value;
        /// <summary>Presentation reads the existing replicated revive lease; no extra traffic.</summary>
        public bool IsBeingRevived => IsDowned && m_reviver.Value != null;
        public bool IsDownedTeammate => m_wheelieSettings == null && IsDowned;
        public float ReviveFraction => IsBeingRevived ? Mathf.Clamp01(m_reviveProgress.Value / m_reviveDuration) : 0f;
        public bool HasPendingRespawn => IsDowned && !IsAiTeammate;
        public float DownedRemaining => m_downedRemaining.Value;
        public float RespawnDelay => m_respawnDelay;
        public bool IsGivingUp => HasPendingRespawn && !IsBeingRevived && DownedRemaining > 0f &&
            IsOwner && m_input != null && m_input.GiveUpHeld;
        public bool CanRevive => m_wheelieSettings == null && IsSpawned && IsAlive && !IsKnockedDown &&
            !(TryGetComponent(out PlayerHoverboardInteractor hoverboard) && hoverboard.IsMounted) &&
            ((IsAiTeammate && IsServerInitialized && !Owner.IsValid) ||
             (!IsAiTeammate && Owner.IsValid && Owner.IsActive)) &&
            (m_carrier == null || !m_carrier.HandsBusy) && (m_truck == null || m_truck.CurrentPatrol == null && m_truck.CurrentTruck == null);
        public bool HasReviveInteraction => FindReviveTarget() != null;
        public bool IsKnockedDown => m_knockedDown.Value;
        // Use replicated mount state for every damage/launch entry point, not local control pause.
        private bool IsProtectedByVehicle => (m_truck != null && (m_truck.CurrentPatrol != null || m_truck.CurrentTruck != null || m_truck.CurrentFlameCouch != null)) ||
            (m_hoverboard != null && m_hoverboard.IsMounted);
        public bool IsEnemyTargetable => isActiveAndEnabled && IsAlive && !IsKnockedDown &&
            !IsReturningToRing && !DepotSafeZone.Contains(transform.position) && NetworkObject != null && NetworkObject.IsSpawned;
        public bool IsReturningToRing => m_returningToRing.Value;
        public bool IsAiTeammate => m_aiTeammateIndex.Value >= 0;
        public int AiTeammateIndex => m_aiTeammateIndex.Value;
        public Vector3 AimPoint
        {
            get
            {
                PlayerTruckInteractor interactor = GetComponent<PlayerTruckInteractor>();
                return interactor != null && interactor.CurrentTruck != null
                    ? interactor.CurrentTruck.CameraTarget.position
                    : transform.position + Vector3.up * 0.9f;
            }
        }

        private void Awake()
        {
            if (!s_instances.Contains(this)) s_instances.Add(this);
            m_playerController ??= GetComponent<ThirdPersonPlayerController>();
            m_input = GetComponent<PlayerInputReader>();
            m_carrier = GetComponent<PlayerCouchCarrier>();
            m_truck = GetComponent<PlayerTruckInteractor>();
            m_hoverboard = GetComponent<PlayerHoverboardInteractor>();
            m_faceExpression = GetComponent<RobotFaceExpressionController>();
            m_ringRecoveryBot = GetComponent<DebugCouchBotController>();
            m_visualRoot ??= transform.Find("Visual");
            if (m_visualRoot != null)
            {
                m_visualBaseRotation = m_visualRoot.localRotation;
                m_visualBasePosition = m_visualRoot.localPosition;
            }

            m_currentHealth.OnChange += OnHealthChanged;
            m_knockedDown.OnChange += OnKnockedDownChanged;
            m_returningToRing.OnChange += OnReturningToRingChanged;
        }

        private void OnDestroy()
        {
            s_instances.Remove(this);
            m_currentHealth.OnChange -= OnHealthChanged;
            m_knockedDown.OnChange -= OnKnockedDownChanged;
            m_returningToRing.OnChange -= OnReturningToRingChanged;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstances() => s_instances.Clear();

        public override void OnStartServer()
        {
            base.OnStartServer();
            m_currentHealth.Value = MaximumHealth;
            m_knockedDown.Value = false;
            m_returningToRing.Value = false;
            m_respawnAtServerTime = float.PositiveInfinity;
            m_pausedRespawnRemaining = -1f;
            m_nextRespawnAttempt = 0f;
            m_giveUpLeaseUntil = 0f;
            m_lastGiveUpUpdate = Time.time;
            m_downedRemaining.Value = 0f;
            m_reviveProgress.Value = 0f;
            m_reviver.Value = null;
            m_activeReviveTarget = null;
            DebugCouchBotController bot = GetComponent<DebugCouchBotController>();
            m_aiTeammateIndex.Value = bot != null && bot.IsAiTeammate ? bot.BotIndex : -1;
            if (m_wheelieSettings != null && TryGetComponent(out WheelieController wheelie))
                m_aiTeammateIndex.Value = wheelie.InitialMemberIndex;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ApplyKnockdownState(m_knockedDown.Value);
            OnReturningToRingChanged(false, m_returningToRing.Value, false);
            HealthChanged?.Invoke(m_currentHealth.Value, MaximumHealth);
            UpdateDownedSmoke();
        }

        public override void OnStopClient()
        {
            StopDownedSmoke();
            WantedPhase = PolicePhase.Clear;
            WantedLevel = 0;
            base.OnStopClient();
        }

        private void OnDisable()
        {
            m_shape.Stop();
            if (m_tumbling || m_tumbleWeight > 0f) ResetTumble();
            StopDownedSmoke();
        }

        private void StopDownedSmoke()
        {
            if (m_downedSmoke != null)
                m_downedSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void UpdateDownedSmoke()
        {
            if (m_downedSmoke == null) return;
            bool emitting = IsClientInitialized && IsSpawned && IsDowned;
            if (!emitting)
            {
                if (m_downedSmoke.isPlaying || m_downedSmoke.particleCount > 0) StopDownedSmoke();
                return;
            }

            Transform body = m_visualRoot != null ? m_visualRoot : transform;
            m_downedSmoke.transform.SetPositionAndRotation(
                body.TransformPoint(m_smokeBodyOffset) + Vector3.up * m_smokeHeight,
                Quaternion.Euler(-90f, 0f, 0f));
            if (!m_downedSmoke.isPlaying)
            {
                m_downedSmoke.Play(true);
                m_downedSmoke.Emit(1);
            }
        }

        private void Update()
        {
            UpdateGiveUpInput();
            UpdateReviveInput();
            if (IsServerInitialized)
            {
                UpdateGiveUpCountdown(Time.time);
                UpdateReviveServer();
            }
            if (IsServerInitialized && HasPendingRespawn && Time.time >= m_respawnAtServerTime &&
                Time.time >= m_nextRespawnAttempt)
            {
                RespawnAtDepotServer();
            }
            else if (IsServerInitialized && IsAlive && m_knockedDown.Value &&
                     Time.time >= m_recoverAtServerTime)
            {
                BeginRingRecoveryServer();
            }

            UpdateKnockdownVisual();
        }

        private void UpdateGiveUpInput()
        {
            if (!IsOwner || !IsClientInitialized) return;
            bool held = IsGivingUp;
            if (held == m_localGiveUpHeld && (!held || Time.unscaledTime < m_nextGiveUpHeartbeat)) return;
            m_localGiveUpHeld = held;
            SetGiveUpHeldServerRpc(held);
            m_nextGiveUpHeartbeat = Time.unscaledTime + 0.1f;
        }

        // Default RPC ownership prevents a player from accelerating another player's timer.
        [ServerRpc]
        private void SetGiveUpHeldServerRpc(bool held) => SetGiveUpHeldServer(held, Time.time);

        internal void SetGiveUpHeldServer(bool held, float now)
        {
            // Settle the previous interval before changing speed so releases do not lose elapsed time.
            UpdateGiveUpCountdown(now);
            m_giveUpLeaseUntil = held && HasPendingRespawn && !IsBeingRevived &&
                m_respawnAtServerTime > now ? now + 0.35f : 0f;
        }

        internal void UpdateGiveUpCountdown(float now)
        {
            float heldElapsed = Mathf.Max(0f, Mathf.Min(now, m_giveUpLeaseUntil) - m_lastGiveUpUpdate);
            m_lastGiveUpUpdate = now;
            if (!HasPendingRespawn || IsBeingRevived || m_pausedRespawnRemaining >= 0f)
            {
                m_giveUpLeaseUntil = 0f;
                return;
            }
            // The normal deadline already consumes 1 second per second. Consume only the extra 3×.
            if (!float.IsPositiveInfinity(m_respawnAtServerTime))
                m_respawnAtServerTime -= heldElapsed * (Mathf.Max(1f, m_giveUpCountdownMultiplier) - 1f);
        }

        [Server]
        private void BeginRingRecoveryServer()
        {
            if (m_returningToRing.Value) return;
            m_recoverAtServerTime = float.PositiveInfinity;
            m_returningToRing.Value = true;
        }

        private void OnReturningToRingChanged(bool previous, bool next, bool asServer)
        {
            if (!next)
            {
                if (m_localRingRecovery) m_playerController?.SetExternalControlPaused(false);
                m_localRingRecovery = false;
                return;
            }
            bool movementAuthority = IsOwner || (IsServerInitialized && !Owner.IsValid);
            if (!next || !movementAuthority || m_localRingRecovery) return;
            m_localRingRecovery = true;
            m_recoveryReported = false;
            m_ringRecoveryElapsed = 0f;
            m_playerController?.SetExternalControlPaused(true);
        }

        private void LateUpdate()
        {
            UpdateDownedSmoke();
            if (!m_localRingRecovery) return;
            if (!m_returningToRing.Value)
            {
                m_localRingRecovery = false;
                m_playerController?.SetExternalControlPaused(false);
                return;
            }
            m_ringRecoveryElapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(m_ringRecoveryElapsed / m_ringRecoveryDuration);
            // Recover at the movement authority's current position. NetworkTransform carries it to observers.
            Vector3 position = transform.position;
            m_playerController?.Teleport(position, transform.rotation);
            if (IsServerInitialized && !Owner.IsValid)
                m_ringRecoveryBot?.SetRingRecoveryPositionServer(position);
            if (progress < 1f || m_recoveryReported) return;
            m_recoveryReported = true;
            if (IsServerInitialized) FinishRingRecoveryServer();
            else FinishRingRecoveryServerRpc();
        }

        // Completion comes from the movement owner so network latency cannot unlock
        // controls before that owner's stand-up animation finishes.
        [ServerRpc]
        private void FinishRingRecoveryServerRpc() => FinishRingRecoveryServer();

        [Server]
        private void FinishRingRecoveryServer()
        {
            if (!m_returningToRing.Value || !IsAlive) return;
            m_returningToRing.Value = false;
            m_knockedDown.Value = false;
        }

        public PlayerHealth FindReviveTarget()
        {
            if (!CanRevive) return null;
            PlayerHealth nearest = null;
            float distance = m_reviveRange * m_reviveRange;
            foreach (PlayerHealth target in s_instances)
            {
                if (target == null || target == this || !target.IsSpawned || !target.IsDowned ||
                    (!target.IsAiTeammate && target.DownedRemaining <= 0f) ||
                    (target.m_reviver.Value != null && target.m_reviver.Value != NetworkObject)) continue;
                float candidate = (target.transform.position - transform.position).sqrMagnitude;
                if (candidate > distance) continue;
                distance = candidate;
                nearest = target;
            }
            return nearest;
        }

        public string GetRevivePrompt(out float progress, out float duration)
        {
            PlayerHealth target = FindReviveTarget();
            duration = target != null ? target.m_reviveDuration : 0f;
            progress = target != null && target.m_reviver.Value == NetworkObject ? target.m_reviveProgress.Value : 0f;
            return target != null ? "Hold E to Revive" : null;
        }

        private void UpdateReviveInput()
        {
            if (!IsOwner || !IsClientInitialized) return;
            PlayerHealth target = m_input != null && m_input.isActiveAndEnabled && m_input.VehicleInteractHeld
                ? FindReviveTarget() : null;
            if (m_localReviveTarget != target)
            {
                if (m_localReviveTarget != null) ReleaseReviveServerRpc();
                m_localReviveTarget = target;
                m_nextReviveHeartbeat = 0f;
            }
            if (target == null || Time.unscaledTime < m_nextReviveHeartbeat) return;
            HoldReviveServerRpc(target.NetworkObject);
            m_nextReviveHeartbeat = Time.unscaledTime + 0.1f;
        }

        [ServerRpc]
        private void HoldReviveServerRpc(NetworkObject targetObject)
        {
            HoldReviveServer(targetObject);
        }

        [Server]
        internal void HoldReviveServer(NetworkObject targetObject)
        {
            if (!CanRevive || targetObject == null || !targetObject.IsSpawned ||
                !targetObject.TryGetComponent(out PlayerHealth target) || target == this || !target.IsDowned ||
                Time.time >= target.m_respawnAtServerTime ||
                (target.transform.position - transform.position).sqrMagnitude > m_reviveRange * m_reviveRange) return;
            if (target.m_reviver.Value != null && Time.time >= target.m_reviveLeaseUntil)
                target.ClearReviveServer();
            if (target.m_reviver.Value != null && target.m_reviver.Value != NetworkObject) return;
            if (m_activeReviveTarget != target) CancelOutgoingReviveServer();
            if (target.m_reviver.Value == null)
            {
                target.PauseRespawnCountdown(Time.time);
                target.m_reviver.Value = NetworkObject;
                target.m_reviveStartedAt = Time.time;
                target.m_reviveProgress.Value = 0f;
            }
            m_activeReviveTarget = target;
            target.m_reviveLeaseUntil = Time.time + 0.5f;
        }

        [ServerRpc]
        private void ReleaseReviveServerRpc() => CancelOutgoingReviveServer();

        internal void CancelOutgoingReviveServer()
        {
            if (m_activeReviveTarget != null && m_activeReviveTarget.m_reviver.Value == NetworkObject)
                m_activeReviveTarget.ClearReviveServer();
            m_activeReviveTarget = null;
        }

        private void ClearReviveServer()
        {
            ResumeRespawnCountdown(Time.time);
            if (m_reviver.Value != null && m_reviver.Value.TryGetComponent(out PlayerHealth reviver) &&
                reviver.m_activeReviveTarget == this) reviver.m_activeReviveTarget = null;
            m_reviver.Value = null;
            m_reviveProgress.Value = 0f;
        }

        private void PauseRespawnCountdown(float now)
        {
            UpdateGiveUpCountdown(now);
            m_giveUpLeaseUntil = 0f;
            if (m_pausedRespawnRemaining >= 0f || float.IsPositiveInfinity(m_respawnAtServerTime)) return;
            m_pausedRespawnRemaining = Mathf.Max(0f, m_respawnAtServerTime - now);
            m_downedRemaining.Value = m_pausedRespawnRemaining;
            m_respawnAtServerTime = float.PositiveInfinity;
        }

        private void ResumeRespawnCountdown(float now)
        {
            if (m_pausedRespawnRemaining < 0f) return;
            m_respawnAtServerTime = now + m_pausedRespawnRemaining;
            m_pausedRespawnRemaining = -1f;
        }

        private void UpdateReviveServer()
        {
            if (!IsDowned) return;
            PlayerHealth reviver = null;
            bool claimed = m_reviver.Value != null;
            if (claimed) m_reviver.Value.TryGetComponent(out reviver);
            bool valid = claimed && reviver != null && reviver.CanRevive &&
                Time.time < m_reviveLeaseUntil &&
                (reviver.transform.position - transform.position).sqrMagnitude <= reviver.m_reviveRange * reviver.m_reviveRange;
            if (!valid) ClearReviveServer();
            // An active revive holds the respawn deadline, even during the final seconds.
            if (valid && Time.time >= m_reviveStartedAt + m_reviveDuration)
            {
                ClearReviveServer();
                m_respawnAtServerTime = float.PositiveInfinity;
                m_downedRemaining.Value = 0f;
                m_currentHealth.Value = MaximumHealth * 0.5f;
                BeginRingRecoveryServer();
                return;
            }
            if (Time.time < m_nextStatePublish) return;
            m_nextStatePublish = Time.time + 0.1f;
            m_downedRemaining.Value = IsAiTeammate ? 0f : m_pausedRespawnRemaining >= 0f
                ? m_pausedRespawnRemaining : Mathf.Max(0f, m_respawnAtServerTime - Time.time);
            m_reviveProgress.Value = valid ? Mathf.Min(m_reviveDuration, Time.time - m_reviveStartedAt) : 0f;
        }

        public override void OnStopServer()
        {
            CancelOutgoingReviveServer();
            ClearReviveServer();
            base.OnStopServer();
        }

        [Server]
        public void ApplyDamageServer(float damage, Vector3 impactDirection, float knockbackForce)
        {
            if (DepotSafeZone.Contains(transform.position)) return;
            ApplyDamageInternal(damage, impactDirection, knockbackForce, false);
        }

        /// <summary>Applies damage while preserving the complete supplied horizontal impact force.</summary>
        [Server]
        public void ApplyDamageWithFullKnockbackServer(
            float damage,
            Vector3 impactDirection,
            float knockbackForce)
        {
            ApplyDamageInternal(damage, impactDirection, knockbackForce, true);
        }

        /// <summary>Full blast launch, including lighter splash hits, through the existing damage/recovery path.</summary>
        [Server]
        public void ApplyExplosionDamageServer(float damage, Vector3 direction, float force, float lift)
        {
            if (DepotSafeZone.Contains(transform.position)) return;
            ApplyDamageInternal(damage, direction, force, true, lift, false, true, true, tumble: true);
        }

        [Server]
        public void ApplyBatImpactServer(float damage, Vector3 direction, float force, float lift)
        {
            if (DepotSafeZone.Contains(transform.position)) return;
            ApplyDamageInternal(damage, direction, force, true, lift, true, true, true, true);
        }

        /// <summary>Applies a server-authoritative vehicle push, with optional damage.</summary>
        [Server]
        public void ApplyVehicleImpactServer(
            float damage,
            Vector3 impactDirection,
            float knockbackForce,
            float upwardForce,
            bool directionalKnockback = false)
        {
            ApplyDamageInternal(
                damage, impactDirection, knockbackForce, true, upwardForce, true, directionalKnockback);
        }

        /// <summary>Non-damaging retaliation using the existing launch, knockdown and recovery path.</summary>
        [Server]
        internal void ApplyDispatcherRetaliationServer(Vector3 direction, float force)
        {
            if (IsProtectedByVehicle) return;
            ApplyDamageInternal(0f, direction, force, true, explicitUpwardForce: force * .45f,
                allowPushWithoutDamage: true, directionalKnockback: true, explosionLaunch: true,
                forceKnockdown: true);
            GetComponent<PlayerWeaponController>()?.CancelActionsForDownedServer();
        }

        private void ApplyDamageInternal(
            float damage,
            Vector3 impactDirection,
            float knockbackForce,
            bool useFullKnockback,
            float explicitUpwardForce = 0f,
            bool allowPushWithoutDamage = false,
            bool directionalKnockback = false,
            bool explosionLaunch = false,
            bool batLaunch = false,
            bool forceKnockdown = false,
            bool tumble = false)
        {
            if ((!allowPushWithoutDamage && damage <= 0f) ||
                (damage <= 0f && knockbackForce <= 0f && explicitUpwardForce <= 0f) ||
                !IsAlive || IsProtectedByVehicle)
            {
                return;
            }

            float appliedDamage = Mathf.Min(Mathf.Max(0f, damage), m_currentHealth.Value);
            m_currentHealth.Value = Mathf.Max(0f, m_currentHealth.Value - appliedDamage);
            if (appliedDamage > 0f) DamageReceivedServer?.Invoke();
            bool died = !IsAlive;
            Vector3 horizontalDirection = Vector3.ProjectOnPlane(impactDirection, Vector3.up);
            if (horizontalDirection.sqrMagnitude < 0.001f)
            {
                horizontalDirection = transform.forward;
            }

            horizontalDirection.Normalize();
            bool severeHit = forceKnockdown || appliedDamage >= MaximumHealth * m_knockdownDamageFraction || died;
            float appliedForce = severeHit || useFullKnockback
                ? knockbackForce
                : knockbackForce * 0.3f;
            Vector3 impulse = horizontalDirection * appliedForce;
            impulse += Vector3.up * Mathf.Max(0f, explicitUpwardForce);
            if (severeHit)
            {
                m_returningToRing.Value = false;
                impulse += Vector3.up * Mathf.Max(0f, m_upwardImpulse - explicitUpwardForce);
                m_knockdownDirection.Value = horizontalDirection;
                m_recoverAtServerTime = died
                    ? float.PositiveInfinity
                    : Time.time + m_knockdownDuration;
                m_knockedDown.Value = true;
                if (died)
                {
                    m_giveUpLeaseUntil = 0f;
                    m_lastGiveUpUpdate = Time.time;
                    m_truck?.DetachDownedServer();
                    GetComponent<PlayerHoverboardInteractor>()?.ReleaseServer(true);
                    m_deathPosition = transform.position;
                    m_nextRespawnAttempt = 0f;
                    m_pausedRespawnRemaining = -1f;
                    m_downedRemaining.Value = m_respawnDelay;
                    GetComponent<PlayerWeaponController>()?.CancelActionsForDownedServer();
                    CancelOutgoingReviveServer();
                    m_respawnAtServerTime = IsAiTeammate
                        ? float.PositiveInfinity
                        : Time.time + m_respawnDelay;
                    GameplaySessionController.Instance?.EvaluateGameOverServer();
                    NotifyDiedObserversRpc();
                }
            }

            if (severeHit || directionalKnockback)
                GetComponent<PlayerCouchCarrier>()?.ReleaseForDamageServer();

            if (tumble && impulse.y > 0f)
            {
                // Pick one off-axis flip and twist for everyone watching this blast.
                Vector3 axis = Vector3.Cross(Vector3.up, horizontalDirection);
                axis = Quaternion.AngleAxis(UnityEngine.Random.Range(-55f, 55f), Vector3.up) * axis;
                float spin = UnityEngine.Random.Range(.85f, 1.2f);
                float twist = UnityEngine.Random.Range(.35f, .8f);
                StartTumbleObserversRpc(axis, spin, UnityEngine.Random.value < .5f ? -twist : twist);
            }

            if (Owner.IsValid)
            {
                ApplyImpactTargetRpc(Owner, impulse, directionalKnockback, explosionLaunch, batLaunch);
            }
            else
            {
                if (explosionLaunch) GetComponent<DebugCouchBotController>()?.ApplyEnemyGrappleThrowServer(impulse, 2f);
                else GetComponent<DebugCouchBotController>()?.ApplyExternalImpulseServer(impulse, directionalKnockback);
                GetComponent<WheelieController>()?.ApplyImpulseServer(impulse);
            }

            if ((explosionLaunch || batLaunch) && impulse.sqrMagnitude > .01f)
                StretchLaunchObserversRpc(impulse.normalized);
            if (appliedDamage > 0f)
            {
                PlayHitObserversRpc();
                if (Owner.IsValid) DamageFeedbackTargetRpc(Owner, appliedDamage / MaximumHealth, -horizontalDirection);
            }
        }

        private float m_enemyGrappleAvailableAt;
        internal bool CanBeEnemyGrappled => Time.time >= m_enemyGrappleAvailableAt;

        [Server]
        internal bool TryClaimEnemyGrappleServer(float protectionDuration)
        {
            if (!IsAlive || IsKnockedDown || IsProtectedByVehicle || !CanBeEnemyGrappled) return false;
            m_enemyGrappleAvailableAt = Time.time + Mathf.Max(1f, protectionDuration);
            return true;
        }

        [Server]
        internal void ApplyEnemyGrappleThrowServer(Vector3 velocity, float duration, float drag)
        {
            if (!IsAlive || IsKnockedDown || IsProtectedByVehicle) return;
            GetComponent<PlayerCouchCarrier>()?.ReleaseForDamageServer();
            if (Owner.IsValid) ApplyEnemyGrappleThrowTargetRpc(Owner, velocity, duration, drag);
            else GetComponent<DebugCouchBotController>()?.ApplyEnemyGrappleThrowServer(velocity, drag);
        }

        [TargetRpc]
        private void ApplyEnemyGrappleThrowTargetRpc(NetworkConnection connection, Vector3 velocity, float duration, float drag)
        {
            if (IsOwner && IsAlive && !IsKnockedDown && !IsProtectedByVehicle)
                m_playerController?.ApplyEnemyGrappleThrow(velocity, duration, drag);
        }

        // Server chooses every pull. The owning movement motor applies it once,
        // just like impacts, and its existing NetworkTransform replicates movement.
        [Server]
        internal void ApplyGrappleFlickServer(Vector3 impulse, float maximumSpeed, float duration, float drag, float gravity)
        {
            if (!IsAlive || IsProtectedByVehicle) return;
            GetComponent<PlayerCouchCarrier>()?.ReleaseForDamageServer();
            if (Owner.IsValid) ApplyGrappleFlickTargetRpc(Owner, impulse, maximumSpeed, duration, drag, gravity);
            else GetComponent<DebugCouchBotController>()?.ApplyGrappleFlickServer(impulse, maximumSpeed, drag, gravity);
        }

        [TargetRpc]
        private void ApplyGrappleFlickTargetRpc(NetworkConnection connection, Vector3 impulse,
            float maximumSpeed, float duration, float drag, float gravity)
        {
            if (IsOwner && IsAlive && !IsProtectedByVehicle) m_playerController?.ApplyGrappleFlick(impulse, maximumSpeed, duration, drag, gravity);
        }

        [Server]
        internal void ApplyGrapplePullServer(Vector3 direction, float acceleration, float speed, float deltaTime)
        {
            if (!IsAlive || IsProtectedByVehicle) return;
            if (Owner.IsValid) ApplyGrapplePullTargetRpc(Owner, direction, acceleration, speed, deltaTime);
            else GetComponent<DebugCouchBotController>()?.ApplyGrapplePullServer(direction, acceleration, speed, deltaTime);
        }

        [TargetRpc]
        private void ApplyGrapplePullTargetRpc(NetworkConnection connection, Vector3 direction,
            float acceleration, float speed, float deltaTime)
        {
            if (IsOwner && IsAlive && !IsProtectedByVehicle) m_playerController?.ApplyGrapplePull(direction, acceleration, speed, deltaTime);
        }

        [Server]
        internal bool TryLaunchFromFountainServer(float height, float cooldown)
        {
            if (!IsSpawned || !Owner.IsValid || !Owner.IsActive || !CanUseFountain ||
                Time.timeAsDouble < m_nextFountainLaunchAt)
                return false;

            m_nextFountainLaunchAt = Time.timeAsDouble + cooldown;
            LaunchFromFountainTargetRpc(Owner, height, cooldown);
            return true;
        }

        private double m_nextCatapultLaunchAt;
        internal bool CanCatapultLaunchServer => IsSpawned && Owner.IsValid && Owner.IsActive &&
            CanUseFountain && Time.timeAsDouble>=m_nextCatapultLaunchAt;
        [Server]
        internal bool TryCatapultLaunchServer(Vector3 velocity, float duration, float cooldown, double launchAt = 0)
        {
            if (!CanCatapultLaunchServer)
                return false;
            m_nextCatapultLaunchAt=Time.timeAsDouble+cooldown;
            if (launchAt<=0) launchAt=CouchGuys.ProceduralGeneration.GoldenCouchCatapult.Clock+.2d;
            LaunchFromCatapultTargetRpc(Owner,velocity,duration,cooldown,launchAt);
            return true;
        }
        [TargetRpc]
        private void LaunchFromCatapultTargetRpc(NetworkConnection connection,Vector3 velocity,float duration,float cooldown,double launchAt)
        {
            if(IsOwner && CanUseFountain)m_playerController.TryLaunchFromCatapult(velocity,duration,cooldown,launchAt);
        }
        private bool CanUseFountain => isActiveAndEnabled && IsAlive && !IsKnockedDown &&
            !IsReturningToRing && m_playerController != null && !m_playerController.ExternalControlPaused &&
            (m_truck == null || m_truck.CurrentPatrol == null && m_truck.CurrentTruck == null && m_truck.CurrentFlameCouch == null) && (m_hoverboard == null || !m_hoverboard.IsMounted);

        [TargetRpc]
        private void LaunchFromFountainTargetRpc(NetworkConnection connection, float height, float cooldown)
        {
            if (IsOwner && CanUseFountain)
                m_playerController.TryLaunchFromFountain(height, cooldown);
        }

        [TargetRpc]
        private void DamageFeedbackTargetRpc(NetworkConnection connection, float fraction, Vector3 sourceDirection)
        {
            if (IsOwner) GetComponent<CouchGuys.Feedback.PlayerGameFeel>()?.Damage(fraction, sourceDirection);
        }

        [ObserversRpc(RunLocally = true)]
        private void PlayHitObserversRpc()
        {
            GetComponent<CouchGuyAnimationDriver>()?.PlayHitReaction();
            m_faceExpression ??= GetComponent<RobotFaceExpressionController>();
            m_faceExpression?.NotifyDamage();
        }

        [ObserversRpc]
        private void StretchLaunchObserversRpc(Vector3 launch) =>
            m_shape.Play(m_visualRoot, launch, .1f * m_squashStrength, .34f);

        [TargetRpc]
        private void ApplyImpactTargetRpc(NetworkConnection connection, Vector3 impulse, bool vehicleImpact, bool explosionLaunch, bool batLaunch)
        {
            if (IsOwner && !IsProtectedByVehicle)
            {
                if (batLaunch) m_playerController?.ApplyBatLaunch(impulse);
                else if (explosionLaunch) m_playerController?.ApplyEnemyGrappleThrow(impulse, 1.25f, 2f);
                else m_playerController?.ApplyExternalImpulse(impulse, vehicleImpact);
            }
        }

        [ObserversRpc(RunLocally = true)]
        private void NotifyDiedObserversRpc()
        {
            Died?.Invoke();
        }

        [Server]
        private void RespawnAtDepotServer()
        {
            NeighbourhoodGenerator generator = FindFirstObjectByType<NeighbourhoodGenerator>();
            Transform spawnPoint = generator != null
                ? NeighbourhoodPlayerSpawner.SelectSpawnPoint(
                    generator.GeneratedStartingArea,
                    OwnerId)
                : null;
            if (spawnPoint == null)
            {
                // Generation should always be ready before a Player exists. Retry on
                // the next frame rather than reviving at an unsafe arbitrary position.
                m_nextRespawnAttempt = Time.time + 0.1f;
                return;
            }

            // Successful drops consume their slots; failed spawns retain items for retry.
            PlayerWeaponController weapons = GetComponent<PlayerWeaponController>();
            if (weapons != null && !weapons.DropInventoryForRespawnServer(m_deathPosition))
            {
                m_nextRespawnAttempt = Time.time + 1f;
                return;
            }
            ClearReviveServer();
            m_downedRemaining.Value = 0f;
            GetComponent<PlayerCouchCarrier>()?.ReleaseForDamageServer();
            PlayerCouchCarrier carrier = GetComponent<PlayerCouchCarrier>();
            if (carrier != null)
            {
                carrier.TeleportWithCouchServer(spawnPoint.position, spawnPoint.rotation);
            }
            else
            {
                m_playerController?.Teleport(spawnPoint.position, spawnPoint.rotation);
            }

            m_currentHealth.Value = MaximumHealth;
            m_returningToRing.Value = false;
            m_knockedDown.Value = false;
            m_giveUpLeaseUntil = 0f;
            m_recoverAtServerTime = 0f;
            m_respawnAtServerTime = float.PositiveInfinity;
            NotifyRespawnedObserversRpc();
        }

        [ObserversRpc(RunLocally = true)]
        private void NotifyRespawnedObserversRpc()
        {
            ResetTumble();
            Respawned?.Invoke();
        }

        private void OnHealthChanged(float previous, float next, bool asServer)
        {
            HealthChanged?.Invoke(next, MaximumHealth);
            UpdateDownedSmoke();
        }

        private void OnKnockedDownChanged(bool previous, bool next, bool asServer)
        {
            if (next && !previous) CouchGuys.Integrations.CaptureAndPromoteEvents.Report("Player knocked down", "Player");
            ApplyKnockdownState(next);
            if (previous && !next && IsAlive)
                m_shape.Play(m_visualRoot, transform.up, .08f * m_squashStrength, .38f);
        }

        private void ApplyKnockdownState(bool knockedDown)
        {
            m_playerController?.SetMovementLocked(knockedDown);
            KnockdownChanged?.Invoke(knockedDown);
            UpdateDownedSmoke();
        }

        private void UpdateKnockdownVisual()
        {
            if (m_visualRoot == null)
            {
                return;
            }

            bool falling = m_knockedDown.Value && !m_returningToRing.Value;
            float speed = falling ? m_fallDegreesPerSecond :
                m_returningToRing.Value ? m_fallAngle / m_ringRecoveryDuration : m_getUpDegreesPerSecond;
            float target = falling ? 1f : 0f;
            m_visualFallProgress = Mathf.MoveTowards(
                m_visualFallProgress,
                target,
                speed / Mathf.Max(1f, m_fallAngle) * Time.deltaTime);

            Vector3 localDirection = transform.InverseTransformDirection(m_knockdownDirection.Value);
            Vector3 axis = Vector3.Cross(Vector3.up, localDirection);
            if (axis.sqrMagnitude < 0.001f)
            {
                axis = Vector3.right;
            }

            Quaternion pose = Quaternion.AngleAxis(
                m_fallAngle * m_visualFallProgress,
                axis.normalized) * m_visualBaseRotation;
            m_visualRoot.localRotation = pose;
            if (m_tumbling || m_tumbleWeight > 0f) UpdateTumble(pose, Time.deltaTime);
        }

        [ObserversRpc]
        private void StartTumbleObserversRpc(Vector3 axis, float spin, float twist)
        {
            if (m_visualRoot == null || m_tumbleDegreesPerSecond <= 0f || UI.GameSettings.ReducedMotion) return;
            m_tumbleAxis = transform.InverseTransformDirection(axis);
            m_tumbleSpeed = spin * m_tumbleDegreesPerSecond;
            m_tumbleTwist = twist;
            m_stillTime = m_tumbleTime = 0f;
            m_lastTumbleHeight = transform.position.y;
            m_leftGround = false;
            m_tumbling = true;
        }

        private void UpdateTumble(Quaternion pose, float dt)
        {
            if (m_tumbling)
            {
                if (m_leftGround) m_tumbleTime += dt;
                // Remote players have no active motor. Follow their replicated height.
                float height = transform.position.y;
                if (Mathf.Abs(height - m_lastTumbleHeight) > .002f)
                {
                    m_leftGround = true;
                    m_lastTumbleHeight = height;
                    m_stillTime = 0f;
                }
                else m_stillTime += dt;

                bool landed = m_playerController != null && m_playerController.isActiveAndEnabled
                    ? m_playerController.IsGrounded : m_stillTime > .08f;
                if (m_returningToRing.Value || (m_leftGround ? landed : m_stillTime > .4f))
                    m_tumbling = false;
            }

            m_tumbleWeight = Mathf.MoveTowards(m_tumbleWeight, m_tumbling && m_leftGround ? 1f : 0f,
                dt / (m_tumbling ? .06f : m_tumbleSettleSeconds));
            if (m_tumbleWeight <= 0f)
            {
                if (!m_tumbling) ResetTumble();
                return;
            }

            float angle = m_tumbleSpeed * m_tumbleTime;
            Quaternion flip = Quaternion.AngleAxis(angle, m_tumbleAxis) *
                Quaternion.AngleAxis(angle * m_tumbleTwist, Vector3.up);
            // Rotate about the body centre while leaving the network root and capsule upright.
            Vector3 pivot = Vector3.up * m_tumblePivotHeight;
            m_visualRoot.localRotation = Quaternion.Slerp(pose, flip * m_visualBaseRotation, m_tumbleWeight);
            m_visualRoot.localPosition = m_visualBasePosition + (pivot - flip * pivot) * m_tumbleWeight;
        }

        private void ResetTumble()
        {
            m_tumbling = false;
            m_tumbleWeight = 0f;
            if (m_visualRoot != null) m_visualRoot.localPosition = m_visualBasePosition;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            m_maxHealth = Mathf.Max(1f, m_maxHealth);
            m_knockdownDuration = Mathf.Max(0.1f, m_knockdownDuration);
            m_ringRecoveryDuration = Mathf.Max(0.1f, m_ringRecoveryDuration);
            m_respawnDelay = Mathf.Max(0.1f, m_respawnDelay);
            m_reviveDuration = Mathf.Max(0.1f, m_reviveDuration);
            m_reviveRange = Mathf.Max(0.1f, m_reviveRange);
        }
#endif
    }
}
