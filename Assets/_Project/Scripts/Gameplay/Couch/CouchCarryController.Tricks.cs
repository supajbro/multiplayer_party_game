using System;
using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Couch
{
    public sealed partial class CouchCarryController
    {
        private readonly SyncVar<bool> m_spinning = new();
        private float m_oppositionTime, m_spinSign;
        private Collider[] m_trickContacts;
        private readonly Dictionary<Component, float> m_nextTrickHit = new();
        private readonly List<Component> m_expiredHits = new();
        internal bool IsSpinning => m_spinning.Value;
        internal event Action<Vector3, double> SurfersLaunched;

        [ObserversRpc(RunLocally = true)]
        private void LaunchSurfersObserversRpc(Vector3 velocity, double launchAt) =>
            SurfersLaunched?.Invoke(velocity, launchAt);

        private void StopSpin()
        {
            m_oppositionTime = 0f;
            if (!IsSpinning) return;
            m_spinning.Value = false;
            if (m_rigidbody != null && !m_rigidbody.isKinematic)
                m_rigidbody.angularVelocity = Vector3.ProjectOnPlane(m_rigidbody.angularVelocity, Vector3.up);
        }

        private static bool CanRam(int count, int sprinters, float agreement, float forwardSpeed, float threshold) =>
            count > 0 && count == sprinters && agreement >= .92f && forwardSpeed >= threshold;

        private static bool OpposingPulls(int count, int moving, float strength, float agreement) =>
            count >= 2 && moving == count && strength >= .7f * count && agreement < .23f;

        private void UpdateCarryTricks(int count, int moving, int sprinters, Vector3 intent,
            float strength, float configuredSpeed)
        {
            if (IsSled || count == 0 || m_settings == null || JetpackLifted || CountPlayerCarriers() != count)
            {
                StopSpin();
                m_nextTrickHit.Clear();
                return;
            }

            float agreement = intent.magnitude / Mathf.Max(.001f, strength);
            if (OpposingPulls(count, moving, strength, agreement))
            {
                if (m_oppositionTime == 0f)
                {
                    // Latch once. Recomputing the sign as the grips orbit reverses every half turn.
                    float torque = 0f;
                    for (int i = 0; i < MaximumCarryPoints; i++)
                        if (m_serverOccupants[i] != null && GetPoint(i) != null)
                            torque += Vector3.Cross(GetPoint(i).transform.position - transform.position,
                                m_serverOccupants[i].GetServerMovementIntent()).y;
                    m_spinSign = Mathf.Sign(torque);
                }
                m_oppositionTime += Time.fixedDeltaTime;
                if (m_oppositionTime >= m_settings.SpinDelay)
                {
                    m_spinning.Value = true;
                    float ramp = Mathf.Clamp01((m_oppositionTime - m_settings.SpinDelay) / m_settings.SpinRampSeconds);
                    float speed = Mathf.Lerp(.2f, 1f, ramp) * m_settings.SpinSpeed;
                    var angular = m_rigidbody.angularVelocity;
                    float actualSpeed = angular.y * m_spinSign;
                    angular.y = m_spinSign * speed;
                    m_rigidbody.angularVelocity = angular;
                    if (ramp >= .3f && actualSpeed > .5f)
                        SweepTrickHits(Vector3.zero, count, speed / m_settings.SpinSpeed);
                }
                return;
            }

            StopSpin();
            Vector3 direction = Vector3.ProjectOnPlane(intent, Vector3.up).normalized;
            float forward = Vector3.Dot(m_rigidbody.linearVelocity, direction);
            if (CanRam(count, sprinters, agreement, forward, configuredSpeed * m_settings.RamSpeedFraction))
                SweepTrickHits(direction, count, 1f);
        }

        private static float CharacterImpactDamage(bool spinning, float health) => spinning ? 0f : health;

        private static int FindTrickContacts(Vector3 centre, Vector3 half, Quaternion rotation, Collider[] contacts) =>
            Physics.OverlapBoxNonAlloc(centre, half, contacts, rotation, ~0, QueryTriggerInteraction.Collide);

        private void SweepTrickHits(Vector3 forward, int carriers, float power)
        {
            // A small leading margin catches the target before the solver stops the couch.
            foreach (var entry in m_nextTrickHit)
                if (entry.Key == null || entry.Value <= Time.time) m_expiredHits.Add(entry.Key);
            foreach (var expired in m_expiredHits) m_nextTrickHit.Remove(expired);
            m_expiredHits.Clear();

            m_trickContacts ??= new Collider[48];
            Vector3 centre = transform.TransformPoint(m_cargoBounds.center);
            Vector3 half = Vector3.Scale(m_cargoBounds.extents, transform.lossyScale);
            int hits = FindTrickContacts(centre + forward * .12f, half + new Vector3(.09f, .035f, .09f),
                transform.rotation, m_trickContacts);
            var carrier = GetFirstHumanCarrierServer(null);
            var attacker = carrier != null ? carrier.GetComponent<PlayerHealth>() : null;
            float force = m_settings.ImpactForce * (1f + .35f * (carriers - 1)) * power;
            for (int i = 0; i < hits; i++)
            {
                Collider hit = m_trickContacts[i];
                if (hit == null || hit.transform.IsChildOf(transform) || IsCarrierColliderServer(hit)) continue;
                // Pedestrians use trigger capsules. Other triggers include wide interaction zones.
                if (hit.isTrigger && !hit.TryGetComponent<PedestrianController>(out _)) continue;
                Vector3 offset = Vector3.ProjectOnPlane(hit.bounds.center - centre, Vector3.up);
                if (!IsSpinning && Vector3.Dot(offset, forward) <= 0f) continue;
                Vector3 direction = IsSpinning
                    ? (offset.normalized + Vector3.Cross(Vector3.up, offset.normalized) * m_spinSign).normalized
                    : forward;
                Component target = hit.GetComponentInParent<PlayerHealth>();
                if (target != null)
                {
                    // A rider's capsule starts on the cushion, above the striking face.
                    var capsule = target.GetComponent<CharacterController>();
                    if (capsule != null && capsule.bounds.min.y >= centre.y - .1f) continue;
                }
                else
                {
                    target = hit.GetComponentInParent<ThiefHealth>();
                    if (target == null) target = hit.GetComponentInParent<PedestrianController>();
                    if (target == null) target = hit.GetComponentInParent<GardenGnome>();
                    if (target == null) target = hit.GetComponentInParent<AngryGnome>();
                    if (target == null && !IsSpinning) target = hit.GetComponentInParent<TrafficVehicleController>();
                    if (target == null && !IsSpinning) target = hit.GetComponentInParent<CouchRamObstacle>();
                    if (target == null && !IsSpinning) target = hit.GetComponent<ProceduralGeneration.PicketFencePanel>();
                }
                if (target == null || m_nextTrickHit.ContainsKey(target)) continue;
                m_nextTrickHit[target] = Time.time + m_settings.HitCooldown;
                Vector3 impulse = (direction + Vector3.up * .45f) * force;
                switch (target)
                {
                    case PlayerHealth player:
                        player.ApplyVehicleImpactServer(CharacterImpactDamage(IsSpinning, player.CurrentHealth),
                            direction, force, force * .45f, true);
                        break;
                    case ThiefHealth thief:
                        thief.ApplyBatImpactServer(0f, direction, force, force * .45f, attacker);
                        break;
                    case PedestrianController pedestrian:
                        pedestrian.ApplyBatImpactServer(CharacterImpactDamage(IsSpinning, pedestrian.CurrentHealth),
                            impulse, attacker);
                        break;
                    case GardenGnome gnome:
                        gnome.ApplyImpactServer(force, direction, attacker);
                        break;
                    case AngryGnome angry:
                        angry.ApplyDamageServer(force, direction);
                        break;
                    case TrafficVehicleController car:
                        car.ApplyCouchRamServer(m_settings.RogueCarRamDamage, impulse,
                            Vector3.Cross(direction, Vector3.up) * 5f, attacker);
                        break;
                    case CouchRamObstacle obstacle:
                        obstacle.BreakServer(direction);
                        break;
                    case ProceduralGeneration.PicketFencePanel fence:
                        fence.Break(direction);
                        break;
                }
            }
        }
    }
}
