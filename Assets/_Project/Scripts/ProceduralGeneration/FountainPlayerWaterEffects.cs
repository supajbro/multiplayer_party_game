using System.Collections.Generic;
using CouchGuys.Player;
using FishNet;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    /// <summary>Client-local water reactions, including remote players observed through their transforms.</summary>
    [DisallowMultipleComponent]
    public sealed class FountainPlayerWaterEffects : MonoBehaviour
    {
        [Header("Saved Effects")]
        [SerializeField] private ParticleSystem m_splashes;
        [SerializeField] private ParticleSystem m_ripples;
        [SerializeField, Min(1f)] private float m_effectDistance = 48f;
        [Header("Basin (fountain-local units)")]
        [SerializeField] private float m_waterHeight = .232f;
        [SerializeField, Min(.1f)] private float m_waterRadius = 2.22f;
        [SerializeField, Min(0f)] private float m_centreRadius = .28f;
        [Tooltip("Player pivot height range that counts as touching the water.")]
        [SerializeField] private Vector2 m_contactHeight = new Vector2(-.25f, .36f);
        [Header("Reactions")]
        [SerializeField, Min(.05f)] private float m_movingInterval = .16f;
        [SerializeField, Min(.1f)] private float m_idleInterval = 1.1f;
        [SerializeField, Min(0f)] private float m_minimumSpeed = .25f;
        [SerializeField, Range(1, 24)] private int m_splashDroplets = 10;
        [SerializeField, Min(.1f)] private float m_rippleLifetime = 1.15f;
        [SerializeField, Min(.1f)] private float m_rippleSize = .75f;
        [SerializeField, Min(.01f)] private float m_splashHeight = .24f;

        private sealed class Contact
        {
            public PlayerHealth Player;
            public Vector3 Position;
            public bool Wet;
            public float NextEmission;
            public int Frame;
        }
        private struct Reaction
        {
            public Vector3 Position;
            public float Born, Strength;
            public bool Splash;
        }
        private readonly List<Contact> m_contacts = new List<Contact>();
        private readonly Reaction[] m_reactions = new Reaction[96];
        private ParticleSystem.Particle[] m_drops, m_rings;
        private int m_nextReaction;

        private void Awake()
        {
            if (m_splashes) m_drops = new ParticleSystem.Particle[m_splashes.main.maxParticles];
            if (m_ripples) m_rings = new ParticleSystem.Particle[m_ripples.main.maxParticles];
            ResetEffects();
        }

        private void LateUpdate()
        {
            if (InstanceFinder.IsServerOnlyStarted || !m_splashes || !m_ripples) return;
            Camera camera = Camera.main;
            if (camera && (camera.transform.position - transform.position).sqrMagnitude >
                m_effectDistance * m_effectDistance)
            {
                ResetEffects();
                return;
            }

            float now = Time.time;
            var players = PlayerHealth.Instances;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerHealth player = players[i];
                if (!player || !player.isActiveAndEnabled || player.gameObject.scene != gameObject.scene) continue;
                Vector3 position = transform.InverseTransformPoint(player.transform.position);
                // Keep only nearby players; no owner check: remote movement produces the same local effects.
                if (position.sqrMagnitude > 36f) continue;
                Contact contact = null;
                for (int j = 0; j < m_contacts.Count; j++)
                    if (m_contacts[j].Player == player) { contact = m_contacts[j]; break; }
                if (contact == null)
                {
                    contact = new Contact { Player = player, Position = position };
                    m_contacts.Add(contact);
                }
                Sample(contact, position, now, Time.deltaTime);
                contact.Frame = Time.frameCount;
            }
            for (int i = m_contacts.Count - 1; i >= 0; i--)
                if (m_contacts[i].Frame != Time.frameCount) m_contacts.RemoveAt(i);
            Present(now);
        }

        private bool InWater(Vector3 point)
        {
            float radius = new Vector2(point.x, point.z).magnitude;
            return radius >= m_centreRadius && radius <= m_waterRadius &&
                point.y >= m_contactHeight.x && point.y <= m_contactHeight.y;
        }

        private void Sample(Contact contact, Vector3 position, float now, float deltaTime)
        {
            Vector3 delta = transform.TransformVector(position - contact.Position);
            bool wet = InWater(position);
            // Corrections and teleports should not produce enormous landing splashes.
            bool continuous = delta.sqrMagnitude < 16f && deltaTime > .0001f && deltaTime < .25f;
            float speed = continuous ? new Vector2(delta.x, delta.z).magnitude / deltaTime : 0f;
            if (wet && continuous && (!contact.Wet || now >= contact.NextEmission))
            {
                bool moving = speed > m_minimumSpeed;
                bool entering = !contact.Wet;
                float impact = entering ? Mathf.Max(speed, Mathf.Abs(delta.y) / deltaTime) : speed;
                float strength = entering ? Mathf.Lerp(.8f, 1.8f, Mathf.Clamp01(impact / 12f)) :
                    moving ? Mathf.Lerp(.45f, 1f, Mathf.Clamp01(speed / 8f)) : .32f;
                m_reactions[m_nextReaction] = new Reaction
                {
                    Position = new Vector3(position.x, m_waterHeight + .025f, position.z),
                    Born = now, Strength = strength, Splash = entering || moving
                };
                m_nextReaction = (m_nextReaction + 1) % m_reactions.Length;
                contact.NextEmission = now + (moving || entering ? m_movingInterval : m_idleInterval);
            }
            contact.Position = position;
            contact.Wet = wet;
        }

        private void Present(float now)
        {
            int drops = 0, rings = 0;
            for (int i = 0; i < m_reactions.Length; i++)
            {
                Reaction reaction = m_reactions[i];
                if (reaction.Strength <= 0f) continue;
                float elapsed = now - reaction.Born;
                float age = elapsed / Mathf.Max(.1f, m_rippleLifetime);
                if (age >= 0f && age < 1f)
                {
                    float size = .12f + age * m_rippleSize * reaction.Strength;
                    // Fade before rings cross the basin rim or central opening.
                    float radial = new Vector2(reaction.Position.x, reaction.Position.z).magnitude;
                    float clearance = Mathf.Min(m_waterRadius - radial, radial - m_centreRadius);
                    float edgeFade = Mathf.Clamp01((clearance - size * .5f) / .12f);
                    Write(m_rings, ref rings, reaction.Position, size,
                        Mathf.Sin(age * Mathf.PI) * .85f * edgeFade, (uint)(i + 1));
                }
                float dropAge = elapsed / .48f;
                if (!reaction.Splash || dropAge < 0f || dropAge >= 1f) continue;
                for (int j = 0; j < m_splashDroplets; j++)
                {
                    float angle = j * 2.399963f + i * .73f;
                    float spread = (.16f + (j % 3) * .065f) * dropAge * reaction.Strength;
                    Vector3 point = reaction.Position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spread;
                    point.y += 4f * dropAge * (1f - dropAge) * m_splashHeight * reaction.Strength *
                        (.6f + (j % 4) * .13f);
                    if (InWater(new Vector3(point.x, m_waterHeight, point.z)))
                        Write(m_drops, ref drops, point, Mathf.Lerp(.065f, .018f, dropAge),
                            (1f - dropAge) * .95f, (uint)(i * 31 + j + 1));
                }
            }
            SetParticles(m_splashes, m_drops, drops);
            SetParticles(m_ripples, m_rings, rings);
        }

        private static void Write(ParticleSystem.Particle[] buffer, ref int count, Vector3 point,
            float size, float alpha, uint seed)
        {
            if (count >= buffer.Length || alpha <= .001f) return;
            buffer[count++] = new ParticleSystem.Particle
            {
                position = point, startSize = size, startLifetime = 1f, remainingLifetime = 1f,
                startColor = new Color(.67f, .94f, 1f, alpha), randomSeed = seed
            };
        }

        private static void SetParticles(ParticleSystem system, ParticleSystem.Particle[] particles, int count)
        {
            if (!system.isPaused) { system.Play(false); system.Pause(false); }
            system.SetParticles(particles, count);
        }

        private void ResetEffects()
        {
            m_contacts.Clear();
            System.Array.Clear(m_reactions, 0, m_reactions.Length);
            if (m_splashes) m_splashes.Clear(false);
            if (m_ripples) m_ripples.Clear(false);
        }

        private void OnDisable() => ResetEffects();
    }
}
