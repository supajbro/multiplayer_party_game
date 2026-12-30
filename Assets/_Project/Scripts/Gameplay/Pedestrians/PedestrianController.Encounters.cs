using System.Collections.Generic;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Pedestrians
{
    public sealed partial class PedestrianController
    {
        private static readonly HashSet<PedestrianController> s_localPedestrians = new();
        private bool m_blocked, m_touching;
        private float m_nextGreeting, m_nextBump;
        private int m_lastGreeting = -1, m_lastBump = -1;
        private DispatcherBubbleView m_streetBubble;
        private Camera m_streetCamera;
        private float m_reactionStart, m_reactionSeconds;
        private bool m_bumped;
        private Vector3 m_recoilDirection;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPedestrians() => s_localPedestrians.Clear();

        // Resolve against the authored capsule on the movement owner, including guests
        // where the server-only vehicle trigger is disabled. Never push a rigidbody.
        internal static Vector3 ResolvePlayerMotion(CharacterController player, Vector3 motion)
        {
            Vector3 center = player.transform.TransformPoint(player.center);
            foreach (var npc in s_localPedestrians)
            {
                if (!npc || npc.m_state.Value != MovementState.Walking || npc.m_batAirborne.Value) continue;
                var capsule = npc.m_collider;
                Vector3 offset = center - npc.transform.TransformPoint(capsule.center);
                if (Mathf.Abs(offset.y) >= (player.height + capsule.height) * .5f) continue;
                motion = SlidePast(offset, player.radius + capsule.radius, motion);
            }
            return motion;
        }

        // Sweep the horizontal footprint. Preserve gravity, tangential motion and
        // movement out of overlap after a network correction.
        internal static Vector3 SlidePast(Vector3 offset, float radius, Vector3 motion)
        {
            offset.y = 0f;
            Vector3 step = new Vector3(motion.x, 0f, motion.z);
            float approach = -Vector3.Dot(offset, step);
            if (approach <= 0f) return motion;
            float gap = offset.sqrMagnitude - radius * radius;
            float discriminant = approach * approach - step.sqrMagnitude * gap;
            if (discriminant <= 0f) return motion;
            float hit = Mathf.Max(0f, gap / (approach + Mathf.Sqrt(discriminant)));
            if (hit >= 1f) return motion;
            Vector3 normal = (offset + step * hit).normalized;
            return motion - normal * (Vector3.Dot(step, normal) * (1f - hit));
        }

        private bool YieldToPlayers()
        {
            Vector3 here = transform.position;
            Vector3 route = Vector3.ProjectOnPlane(m_graph.Nodes[m_target].Position - here, Vector3.up);
            Vector3 forward = route.sqrMagnitude > .0001f ? route.normalized : transform.forward;
            float nearest = m_settings.StopDistance + (m_blocked ? .2f : 0f);
            Vector3 facing = default;
            bool blocked = false, touching = false;
            foreach (var player in PlayerHealth.Instances)
            {
                if (!player || !player.IsSpawned || !player.IsAlive) continue;
                Vector3 delta = player.transform.position - here;
                if (delta.sqrMagnitude > (nearest + 2f) * (nearest + 2f) ||
                    !player.TryGetComponent(out CharacterController body) ||
                    (player.TryGetComponent(out PlayerTruckInteractor truck) && truck.CurrentTruck != null) ||
                    (player.TryGetComponent(out PlayerHoverboardInteractor board) && board.IsMounted)) continue;

                delta = body.transform.TransformPoint(body.center) - transform.TransformPoint(m_collider.center);
                if (Mathf.Abs(delta.y) > (body.height + m_collider.height) * .5f - .15f) continue;
                delta.y = 0f;
                float distance = delta.magnitude;
                float radius = body.radius + m_collider.radius;
                bool contact = distance <= radius + (m_touching ? .12f : .04f);
                if (!contact && (distance > nearest || Vector3.Dot(delta, forward) <= 0f ||
                    Vector3.Cross(forward, delta).sqrMagnitude > Mathf.Pow(radius + .22f, 2f))) continue;
                if (blocked && distance >= nearest) continue;
                if (!contact && Physics.Linecast(here + Vector3.up, here + Vector3.up + delta,
                    out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(player.transform)) continue;
                blocked = true;
                touching = contact;
                nearest = distance;
                facing = delta.normalized;
            }

            bool bump = touching && !m_touching && Time.time >= m_nextBump;
            if (bump || (blocked && !m_blocked && Time.time >= m_nextGreeting))
            {
                if (bump) m_nextBump = Time.time + 2f;
                m_nextGreeting = Time.time + m_settings.GreetingCooldown;
                string line = bump ? PickLine(m_settings.BumpLines, ref m_lastBump)
                                   : PickLine(m_settings.Greetings, ref m_lastGreeting);
                ReactObserversRpc(line, bump, -facing);
            }
            m_blocked = blocked;
            m_touching = touching;
            if (blocked && facing.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(facing), 420f * Time.fixedDeltaTime);
            return blocked;
        }

        private static string PickLine(string[] lines, ref int last)
        {
            if (lines == null || lines.Length == 0) return string.Empty;
            last = last < 0 ? Random.Range(0, lines.Length) : (last + Random.Range(1, lines.Length)) % lines.Length;
            return lines[last];
        }

        [ObserversRpc]
        private void ReactObserversRpc(string line, bool bumped, Vector3 away)
        {
            m_settings ??= Resources.Load<PedestrianSettings>("Pedestrians/PedestrianSettings");
            if (!m_settings) return;
            m_reactionStart = Time.time;
            m_reactionSeconds = m_settings.SpeechSeconds;
            m_bumped = bumped;
            m_recoilDirection = away;
            if (m_streetBubble) m_streetBubble.Hide();
            if (!m_settings.SpeechBubble || string.IsNullOrEmpty(line)) return;
            if (!m_streetBubble) m_streetBubble = Instantiate(m_settings.SpeechBubble, transform);
            m_streetBubble.Show(line);
        }

        private void ClearStreetReaction()
        {
            m_reactionSeconds = 0f;
            if (m_streetBubble) m_streetBubble.Hide();
        }

        private void UpdateStreetReaction()
        {
            if (m_reactionSeconds <= 0f) return;
            float age = Time.time - m_reactionStart;
            if (age >= m_reactionSeconds || m_state.Value != MovementState.Walking || m_batAirborne.Value)
            {
                ClearStreetReaction();
                return;
            }

            if (m_streetBubble && m_streetBubble.gameObject.activeSelf)
            {
                if (!m_streetCamera || !m_streetCamera.isActiveAndEnabled) m_streetCamera = Camera.main;
                m_streetBubble.transform.position = transform.position + Vector3.up * m_settings.BubbleHeight;
                if (m_streetCamera && (m_streetCamera.transform.position - transform.position).sqrMagnitude <
                    m_settings.SpeechRange * m_settings.SpeechRange)
                    m_streetBubble.Present(m_streetCamera, age, m_reactionSeconds, .2f);
                else m_streetBubble.SetProgress(0f);
            }

            // Layer the gesture over the current humanoid pose after animation.
            if (!m_animator || !m_animator.enabled || !m_animator.isHuman) return;
            if (m_bumped)
            {
                if (age >= .55f) return;
                Transform spine = m_animator.GetBoneTransform(HumanBodyBones.Spine);
                float kick = Mathf.Sin(Mathf.PI * Mathf.Sqrt(age / .55f));
                if (spine) spine.rotation = Quaternion.AngleAxis(24f * kick,
                    Vector3.Cross(Vector3.up, m_recoilDirection)) * spine.rotation;
                return;
            }
            if (age >= 1.85f) return;
            Transform arm = m_animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform elbow = m_animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform hand = m_animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (!arm || !elbow || !hand) return;
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(age / .3f, (1.85f - age) / .35f));
            Vector3 swing = transform.right * (.44f * Mathf.Sin(age * 13f));
            Vector3 forearm = Vector3.up + swing + transform.forward * .18f;
            AimBone(arm, elbow, transform.right + transform.forward * .55f - Vector3.up * .12f, weight);
            AimBone(elbow, hand, forearm, weight);
            hand.rotation = Quaternion.Slerp(hand.rotation, Quaternion.LookRotation(transform.forward,
                Vector3.up + swing * 1.5f), weight);
        }

        private static void AimBone(Transform bone, Transform child, Vector3 direction, float weight)
        {
            Quaternion turn = Quaternion.FromToRotation(child.position - bone.position, direction);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
        }
    }
}
