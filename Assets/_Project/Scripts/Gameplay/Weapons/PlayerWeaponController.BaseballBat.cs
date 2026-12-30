using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed partial class PlayerWeaponController
    {
        [Header("Baseball Bat")]
        [SerializeField] private BaseballBatAssets m_baseballBatAssets;
        private readonly HashSet<Component> m_batVictims = new();
        private float m_batStartedAt = float.NegativeInfinity;
        private float m_batSampleTime;
        private Vector3 m_batForward;
        private int m_batSlot;
        private bool m_batSwinging;
        private BaseballBatPresentation BatPresentation =>
            m_weaponModels[(int)PlayerWeaponType.BaseballBat]?.GetComponent<BaseballBatPresentation>();

        [ServerRpc]
        private void RequestBatSwingServerRpc()
        {
            GetComponent<PlayerEmoteController>()?.InterruptServer();
            TryBeginBatSwingServer();
        }

        private bool TryBeginBatSwingServer()
        {
            int index = (int)PlayerWeaponType.BaseballBat;
            if (!CanHandleWeaponServer || m_equippedIndex.Value != index ||
                GetInventoryWeaponIndex(SelectedHotbarSlot) != index || m_baseballBatAssets == null ||
                m_batSwinging || Time.time < m_nextServerFireTime[index] ||
                m_reloadingIndex >= 0 || Time.time < m_switchCompleteAt) return false;
            m_nextServerFireTime[index] = Time.time + BaseballBatAssets.Cooldown;
            m_batStartedAt = Time.time;
            m_batSampleTime = BaseballBatAssets.ActiveStart;
            m_batForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            m_batSlot = SelectedHotbarSlot;
            m_batVictims.Clear();
            m_batSwinging = true;
            PlayBatSwingObserversRpc(TimeManager.Tick);
            return true;
        }

        private void UpdateBatSwingServer()
        {
            if (!IsServerInitialized || !m_batSwinging) return;
            if (!CanHandleWeaponServer || m_equippedIndex.Value != (int)PlayerWeaponType.BaseballBat ||
                SelectedHotbarSlot != m_batSlot)
            {
                m_batSwinging = false;
                return;
            }
            float elapsed = Time.time - m_batStartedAt;
            // The longer wind-up allows aiming; keep server contact aligned with the visible character.
            m_batForward = Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
            if (elapsed >= BaseballBatAssets.ActiveStart && m_batSampleTime <= BaseballBatAssets.ActiveEnd)
            {
                float until = Mathf.Min(elapsed, BaseballBatAssets.ActiveEnd);
                // Subdivide even a slow server frame, so the active arc cannot tunnel past a target.
                int steps = Mathf.Max(1, Mathf.CeilToInt((until - m_batSampleTime) / .008f));
                for (int i = 0; i <= steps; i++)
                    SampleBatSweep(Mathf.Lerp(m_batSampleTime, until, i / (float)steps));
                m_batSampleTime = until >= BaseballBatAssets.ActiveEnd ? float.PositiveInfinity : until;
            }
            if (elapsed >= BaseballBatAssets.SwingDuration) m_batSwinging = false;
        }

        private void SampleBatSweep(float time)
        {
            BaseballBatCombat.Sweep(transform.position + Vector3.up * 1.05f, transform, m_batForward,
                time, m_baseballBatAssets, m_hitMask, m_batVictims, ApplySweptBatHitServer);
        }

        private void ApplySweptBatHitServer(Component target, Vector3 away, Vector3 point)
        {
            if (m_health.IsAiTeammate && target is not ThiefHealth) return;
            ApplyBatHitServer(target, away, point);
            BatImpactObserversRpc(point, -away);
        }

        private bool BatHasLineOfSight(Vector3 origin, Vector3 point, Component target)
        {
            return BaseballBatCombat.HasLineOfSight(origin, point, target, transform, m_hitMask);
        }

        private void ApplyBatHitServer(Component target, Vector3 away, Vector3 point)
        {
            BaseballBatAssets settings = m_baseballBatAssets;
            var sample = new DamageSample(target, point);
            if (BaseballBatCombat.ApplyPlayerOrVehicleHitServer(target, away, settings, m_health))
            {
                sample.Report(this, PlayerWeaponType.BaseballBat);
                return;
            }
            switch (target)
            {
                case CouchGuys.Gameplay.Weapons.YardBBQ bbq: bbq.Strike(); break;
                case CouchGuys.Gameplay.Gnomes.GardenGnome gnome:
                    gnome.ApplyDamageServer(settings.Damage, away, m_health);
                    break;
                case CouchGuys.Gameplay.Gnomes.AngryGnome angryGnome:
                    angryGnome.ApplyDamageServer(settings.Damage,away);
                    break;
                case DeliveryNPC dispatcher:
                    dispatcher.ReactToAttackServer(away, settings.NpcKnockback);
                    break;
                case ThiefHealth thief:
                    thief.ApplyBatImpactServer(settings.Damage, away, settings.NpcKnockback, settings.NpcLift, m_health);
                    if (Owner.IsValid) ConfirmHostileHitTargetRpc(Owner, !thief.IsAlive);
                    break;
                case CouchGuys.Gameplay.Balloon.BalloonBuddy balloonBuddy:
                    balloonBuddy.ApplyDamageServer(settings.Damage);
                    break;
                case PedestrianController pedestrian:
                    pedestrian.ApplyBatImpactServer(settings.Damage, away * settings.NpcKnockback + Vector3.up * settings.NpcLift, m_health);
                    break;
            }
            sample.Report(this, PlayerWeaponType.BaseballBat);
        }

        [ObserversRpc(RunLocally = true)]
        private void PlayBatSwingObserversRpc(uint startedTick)
        {
            float age = IsServerInitialized ? 0f : (float)TimeManager.TimePassed(startedTick);
            if (age >= BaseballBatAssets.SwingDuration) return;
            m_animationDriver?.PlayBaseballBatSwing(age);
            BatPresentation?.PlaySwing(age);
            if (IsOwner) LocalShotFired?.Invoke(PlayerWeaponType.BaseballBat);
        }

        [ObserversRpc(RunLocally = true)]
        private void BatImpactObserversRpc(Vector3 point, Vector3 normal)
        {
            m_effects?.PlayMeleeImpact(point, normal);
            BatPresentation?.PlayImpact();
        }
    }
}
