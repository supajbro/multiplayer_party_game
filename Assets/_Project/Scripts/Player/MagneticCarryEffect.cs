using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>Animates the saved local carry effect from the carrier's resolved attachment.</summary>
    [DefaultExecutionOrder(210)]
    public sealed class MagneticCarryEffect : MonoBehaviour
    {
        [SerializeField] private LineRenderer[] m_streams;
        [SerializeField] private LineRenderer m_pulse;
        [SerializeField] private ParticleSystem m_particles;
        [SerializeField] private ParticleSystem m_attachBurst;
        [SerializeField] private MeshRenderer m_playerContact, m_objectContact;
        [SerializeField] private MeshRenderer m_playerRing, m_objectRing;

        [Header("Aura Appearance")]
        [SerializeField, ColorUsage(true, true)] private Color m_colour = new(.045f, .74f, 1f, .85f);
        [SerializeField, Range(0f, 8f)] private float m_intensity = 1.4f;
        [SerializeField, Min(.01f)] private float m_ribbonWidth = .22f;
        [SerializeField, Min(0f)] private float m_curveHeight = .12f;
        [SerializeField, Range(.25f, 4f)] private float m_pulseFrequency = 1f;
        [SerializeField, Range(0, 64), Tooltip("Travelling sparks emitted per second.")] private int m_particleCount = 13;
        [SerializeField] private Vector3 m_attachmentOffset = new(0f, .04f, 0f);
        [SerializeField, Min(.01f)] private float m_contactRadius = .18f;
        [SerializeField, Min(.01f)] private float m_attachTime = .22f;
        [SerializeField, Min(.01f)] private float m_dissipateTime = .24f;

        [Header("Ground Rings")]
        [SerializeField] private LayerMask m_groundLayers = Physics.DefaultRaycastLayers;
        [SerializeField, Min(.05f)] private float m_playerRingRadius = .59f;
        [SerializeField, Min(.05f)] private float m_objectRingRadius = .85f;
        [SerializeField, Range(0f, 1f)] private float m_ringStrength = .72f;

        [Header("Turret Link")]
        [SerializeField, ColorUsage(true, true)] private Color m_turretColour = new(.04f, .8f, 1f, .85f);
        [SerializeField, Range(0f, 8f)] private float m_turretIntensity = 2f;
        [SerializeField, Range(0, 64)] private int m_turretParticleCount = 18;
        [SerializeField, Min(0f)] private float m_pulseSpeed = 3f;
        [SerializeField, Min(.01f)] private float m_streamWidth = .025f;
        [SerializeField, Min(.01f)] private float m_pulseRadius = .14f;

        private static readonly int Intensity = Shader.PropertyToID("_Intensity");
        private static readonly int Tint = Shader.PropertyToID("_AuraTint");
        private static readonly int Animation = Shader.PropertyToID("_AuraAnimation");
        private static readonly int Mode = Shader.PropertyToID("_AuraMode");

        // Keyed by the actual local replica so different network scenes never share a ring.
        private static readonly Dictionary<Transform, MagneticCarryEffect> ObjectRings = new();
        private readonly Vector3[] m_hands = new Vector3[2];
        private readonly ParticleSystem.Particle[] m_buffer = new ParticleSystem.Particle[64];
        private readonly RaycastHit[] m_groundHits = new RaycastHit[16];
        private MaterialPropertyBlock m_properties;
        private ParticleSystemRenderer m_particleRenderer, m_burstRenderer;
        private Vector3[] m_linePositions, m_turretPositions, m_pulsePositions;
        private Transform m_left, m_right, m_body, m_target, m_playerRoot, m_objectRoot;
        private Vector3 m_start, m_end, m_waveUp, m_waveSide, m_normal;
        private Vector3 m_objectFootprint, m_playerRingAnchor, m_objectRingAnchor, m_objectRingHeading;
        private Vector2 m_playerRingRadii, m_objectRingRadii;
        private float m_fade, m_age, m_emit, m_phase, m_waveTime, m_waveHeight, m_nextGroundSample;
        private float m_playerScale = 1f, m_objectScale = 1f, m_ribbonScale;
        private Gameplay.Couch.CouchCarryController m_elasticCouch;
        private float m_extension, m_springSpeed, m_lastLength;
        private int m_lastGrips;
        private uint m_particleSeed;
        private bool m_attached, m_released, m_turret, m_ownsObjectRing;
        private GroundSample m_playerGround, m_objectGround;

        private enum RenderMode { Turret, Ribbon, Contact, Ring, Spark }

        private struct GroundSample
        {
            public Vector3 Point, Normal;
            public bool Valid;
        }

        private float m_powerMultiplier = 1f;
        internal void SetTeammateAnchor(Vector3 centre) => m_attachmentOffset = centre;

        internal void SetTeammatePower(float power, bool struggling)
        {
            float pulse = struggling && !UI.GameSettings.ReducedMotion ? .8f + .2f * Mathf.Sin(m_age * 18f) : 1f;
            m_powerMultiplier = (1f + power) * pulse;
        }

        public void ConfigureTrolley(Color colour,float intensity,float attach,float release)
        {m_colour=colour;m_intensity=intensity;m_attachTime=attach;m_dissipateTime=release;}

        private void Awake()
        {
            m_properties = new MaterialPropertyBlock();
            m_linePositions = new Vector3[m_streams[0].positionCount];
            m_turretPositions = new Vector3[m_streams[1].positionCount];
            m_pulsePositions = new Vector3[m_pulse.positionCount];
            m_particleRenderer = m_particles.GetComponent<ParticleSystemRenderer>();
            m_burstRenderer = m_attachBurst.GetComponent<ParticleSystemRenderer>();
        }

        internal void SetOrigins(Transform left, Transform right, Transform body)
        {
            m_left = left;
            m_right = right;
            m_body = body;
        }

        public void Attach(Transform left, Transform right, Transform body, Transform target,
            Transform playerRoot = null, Transform objectRoot = null, Bounds? objectFootprint = null,
            bool turret = false)
        {
            SetOrigins(left, right, body);
            m_target = target;
            m_playerRoot = playerRoot != null ? playerRoot : body != null ? body.root : null;
            m_objectRoot = objectRoot != null ? objectRoot : target;
            if (!turret && m_objectRoot != null)
                m_objectRoot.TryGetComponent(out m_elasticCouch);
            m_turret = turret;
            m_attached = true;
            m_fade = turret ? 1f : 0f;
            m_streams[1].enabled = turret;
            m_pulse.enabled = turret;
            if (m_playerRoot != null)
                m_playerScale = Mathf.Max(.25f, Mathf.Abs(m_playerRoot.lossyScale.y));
            m_playerRingRadii = Vector2.one * (m_playerRingRadius * m_playerScale);
            if (!turret) MeasureFootprint(objectFootprint.GetValueOrDefault());
            UpdateEndpoints();
            m_particles.Play();
            if (turret)
            {
                m_attachBurst.transform.position = m_end;
                var main = m_attachBurst.main;
                main.startColor = ParticleTint(1f);
                m_attachBurst.Play();
            }
        }

        private void MeasureFootprint(Bounds footprint)
        {
            Vector3 scale = m_objectRoot.lossyScale;
            m_objectScale = Mathf.Max(.25f, Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            m_objectFootprint = footprint.center;
            var extents = new Vector2(Mathf.Abs(scale.x) * footprint.extents.x, Mathf.Abs(scale.z) * footprint.extents.z);
            // Leave room for the moving bands to emerge from under long bodies like the sled.
            float minimumRadius = Mathf.Max(m_objectRingRadius * m_objectScale, Mathf.Max(extents.x, extents.y) * .85f);
            m_objectRingRadii = Vector2.Max(Vector2.one * minimumRadius, extents * 1.44f);
        }

        internal void BreakFreeBurst()
        {
            if (m_released || UI.GameSettings.ReducedMotion) return;
            m_attachBurst.transform.position = m_end;
            var main = m_attachBurst.main;
            main.startColor = m_colour;
            SetAppearance(m_burstRenderer, RenderMode.Spark, 1f, 0f, 0f);
            m_attachBurst.Play();
        }

        public void Release()
        {
            if (m_released) return;
            m_released = true;
            YieldObjectRing();
            if (m_turret) m_attachBurst.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void OnDisable() => YieldObjectRing();

        private void YieldObjectRing()
        {
            if (m_ownsObjectRing && ObjectRings.TryGetValue(m_objectRoot, out var owner) && owner == this)
                ObjectRings.Remove(m_objectRoot);
        }

        private void LateUpdate()
        {
            if (!m_attached) return;
            if (!m_released && (m_target == null || !m_target.gameObject.activeInHierarchy || m_playerRoot == null))
                Release();
            if (!m_released) UpdateEndpoints();
            float dt = Time.deltaTime;
            m_age += dt;
            m_fade = Mathf.MoveTowards(m_fade, m_released ? 0f : 1f,
                dt / Mathf.Max(.01f, m_released ? m_dissipateTime : m_attachTime));
            if (m_released && m_fade <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            if (m_turret) DrawTurret();
            else DrawCarry();
            UpdateParticles(dt);
        }

        private void UpdateEndpoints()
        {
            m_end = m_target.TransformPoint(m_attachmentOffset);
            Vector3 fallback = m_body != null ? m_body.position :
                m_playerRoot != null ? m_playerRoot.TransformPoint(0f, .75f, .35f) : m_end;
            m_hands[0] = m_left != null ? m_left.position : fallback;
            m_hands[1] = m_right != null ? m_right.position : fallback;
            m_start = m_left == null ? m_hands[1] : m_right == null ? m_hands[0] :
                (m_hands[0] + m_hands[1]) * .5f;
            m_normal = (fallback - m_end).normalized;
            if (m_normal.sqrMagnitude < .01f) m_normal = Vector3.up;
            Vector3 link = m_end - m_start;
            float length = link.magnitude;
            Vector3 axis = length > .001f ? link / length : Vector3.forward;
            m_waveSide = Vector3.Cross(axis, Vector3.up).normalized;
            if (m_waveSide.sqrMagnitude < .01f) m_waveSide = Vector3.right;
            m_waveUp = Vector3.Cross(m_waveSide, axis);
            m_waveHeight = Mathf.Min(m_curveHeight * m_playerScale, length * .19f);
            m_ribbonScale = m_playerScale * Mathf.Lerp(.45f, 1f, length / m_playerScale);
            if (m_elasticCouch == null || m_elasticCouch.IsSled || UI.GameSettings.ReducedMotion) return;

            // Both ends stay pinned. Stretch thins the ribbon and a sudden release
            // sends a damped wave through the remaining links.
            float dt = Mathf.Min(Time.deltaTime, .033f);
            int grips = m_elasticCouch.ActiveCarrierCount;
            if (grips < m_lastGrips) m_springSpeed -= 9f;
            m_lastGrips = grips;
            if (m_lastLength > 0f)
                m_springSpeed += Mathf.Clamp((length - m_lastLength) * 5f, -2f, 2f);
            m_lastLength = length;
            float tension = Mathf.InverseLerp(.45f, Mathf.Max(1f, m_elasticCouch.MaxCarryDistance), length);
            m_springSpeed += ((tension - m_extension) * 125f - m_springSpeed * 8f) * dt;
            m_extension = Mathf.Clamp(m_extension + m_springSpeed * dt, -.65f, 1.35f);
            m_ribbonScale *= 1f - .4f * m_extension;
            m_waveHeight *= 1f - .65f * m_extension + Mathf.Min(1.8f, Mathf.Abs(m_springSpeed) * .23f);
        }

        private void DrawCarry()
        {
            m_phase = Mathf.Repeat(m_age * m_pulseFrequency, 1f);
            m_waveTime = m_age * 5.8f;
            float fade = Mathf.SmoothStep(0f, 1f, m_fade);
            var ribbon = m_streams[0];
            ribbon.widthMultiplier = m_ribbonWidth * m_ribbonScale;
            for (int i = 0; i < m_linePositions.Length; i++)
                m_linePositions[i] = RibbonPoint(i / (m_linePositions.Length - 1f));
            ribbon.SetPositions(m_linePositions);
            SetAppearance(ribbon, RenderMode.Ribbon, fade, m_phase, m_waveTime);

            DrawContact(m_playerContact, m_start, m_contactRadius * m_playerScale,
                fade, ContactPulse(.09f));
            DrawContact(m_objectContact, m_end, m_contactRadius * m_objectScale * 1.12f,
                fade, ContactPulse(.94f));

            if (!m_released && !m_ownsObjectRing && !ObjectRings.ContainsKey(m_objectRoot))
            {
                ObjectRings.Add(m_objectRoot, this);
                m_ownsObjectRing = true;
                m_nextGroundSample = 0f;
            }
            bool showObjectRing = m_ownsObjectRing && (!m_released || !ObjectRings.ContainsKey(m_objectRoot));
            if (!m_released)
            {
                m_playerRingAnchor = m_playerRoot.position;
                m_objectRingAnchor = m_objectRoot.TransformPoint(m_objectFootprint);
                m_objectRingHeading = m_objectRoot.forward;
                if (m_age >= m_nextGroundSample)
                {
                    m_nextGroundSample = m_age + .065f;
                    m_playerGround = SampleGround(m_playerRingAnchor + Vector3.up * .42f * m_playerScale, 2.2f * m_playerScale);
                    if (showObjectRing) m_objectGround = SampleGround(m_objectRingAnchor + Vector3.up * .25f, 3f);
                }
            }
            DrawRing(m_playerRing, m_playerGround, m_playerRingAnchor,
                Vector3.forward, m_playerRingRadii, m_phase, fade);
            DrawRing(m_objectRing, showObjectRing ? m_objectGround : default,
                m_objectRingAnchor, m_objectRingHeading, m_objectRingRadii, Mathf.Repeat(m_phase + .12f, 1f), fade);
        }

        private float ContactPulse(float peak)
        {
            float distance = Mathf.Abs(Mathf.Repeat(m_phase - peak + .5f, 1f) - .5f);
            return 1f - Mathf.SmoothStep(0f, 1f, distance / .19f);
        }

        private Vector3 RibbonPoint(float t)
        {
            float envelope = 4f * t * (1f - t);
            float wave = t * 10.5f - m_waveTime;
            float packet = Mathf.Clamp01(1f - Mathf.Abs(t - m_phase) * 6f);
            float sway = m_waveHeight * envelope * (1f + .32f * packet);
            return Vector3.Lerp(m_start, m_end, t) +
                m_waveUp * (sway * (.21f + .79f * Mathf.Sin(wave))) +
                m_waveSide * (sway * .48f * Mathf.Cos(wave + t * 2.4f));
        }

        private void DrawContact(MeshRenderer contact, Vector3 position, float radius, float fade, float pulse)
        {
            contact.enabled = true;
            contact.transform.position = position;
            contact.transform.localScale = Vector3.one * (2f * radius * (1f + .18f * pulse));
            SetAppearance(contact, RenderMode.Contact, fade, pulse, m_waveTime);
        }

        private GroundSample SampleGround(Vector3 origin, float distance)
        {
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, m_groundHits, distance,
                m_groundLayers, QueryTriggerInteraction.Ignore);
            GroundSample ground = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_groundHits[i];
                Transform surface = hit.collider.transform;
                if (hit.distance >= distance || hit.normal.y < .47f ||
                    surface.IsChildOf(m_playerRoot) || surface.IsChildOf(m_objectRoot)) continue;
                distance = hit.distance;
                ground = new GroundSample { Point = hit.point, Normal = hit.normal, Valid = true };
            }
            return ground;
        }

        private void DrawRing(MeshRenderer ring, GroundSample ground, Vector3 anchor, Vector3 heading,
            Vector2 radii, float phase, float fade)
        {
            ring.enabled = ground.Valid;
            if (!ground.Valid) return;
            // Follow horizontal motion every frame across the last sampled surface plane.
            Vector3 offset = anchor - ground.Point;
            offset.y = -(offset.x * ground.Normal.x + offset.z * ground.Normal.z) / ground.Normal.y;
            Vector3 forward = Vector3.ProjectOnPlane(heading, ground.Normal);
            if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(Vector3.forward, ground.Normal);
            var ringTransform = ring.transform;
            ringTransform.SetPositionAndRotation(ground.Point + offset + ground.Normal * .025f,
                Quaternion.LookRotation(ground.Normal, forward));
            ringTransform.localScale = new Vector3(radii.x * 2f, radii.y * 2f, 1f);
            SetAppearance(ring, RenderMode.Ring, fade * m_ringStrength, phase, m_waveTime);
        }

        private void DrawTurret()
        {
            float pulse = .8f + .2f * Mathf.Sin(m_age * m_pulseSpeed);
            for (int hand = 0; hand < m_streams.Length; hand++)
            {
                LineRenderer line = m_streams[hand];
                Vector3[] positions = hand == 0 ? m_linePositions : m_turretPositions;
                line.startColor = line.endColor = ParticleTint(m_fade * pulse);
                line.widthMultiplier = m_streamWidth * m_fade;
                for (int i = 0; i < positions.Length; i++)
                    positions[i] = TurretPoint(hand, i / (positions.Length - 1f));
                line.SetPositions(positions);
                SetAppearance(line, RenderMode.Turret, 1f, 0f, 0f);
            }
            Vector3 tangent = Vector3.Cross(m_normal, Vector3.up).normalized;
            if (tangent.sqrMagnitude < .01f) tangent = Vector3.right;
            Vector3 bitangent = Vector3.Cross(m_normal, tangent).normalized;
            for (int i = 0; i < m_pulsePositions.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / m_pulsePositions.Length;
                m_pulsePositions[i] = m_end + (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) *
                    m_pulseRadius * (1f + .12f * pulse);
            }
            m_pulse.SetPositions(m_pulsePositions);
            m_pulse.startColor = m_pulse.endColor = ParticleTint(m_fade * pulse * .65f);
            m_pulse.widthMultiplier = m_streamWidth * .65f * m_fade;
            SetAppearance(m_pulse, RenderMode.Turret, 1f, 0f, 0f);
            SetAppearance(m_burstRenderer, RenderMode.Turret, m_fade, 0f, 0f);
        }

        private Vector3 TurretPoint(int hand, float t) => Vector3.Lerp(m_hands[hand], m_end, t) +
            Vector3.up * (Mathf.Sin(t * Mathf.PI) * m_curveHeight *
                (1f + .18f * Mathf.Sin(m_age * m_pulseSpeed + t * 5f + hand)));

        private void UpdateParticles(float dt)
        {
            SetAppearance(m_particleRenderer, m_turret ? RenderMode.Turret : RenderMode.Spark, m_fade, 0f, 0f);
            if (!m_released) m_emit += dt * (m_turret ? m_turretParticleCount * 2f : m_particleCount);
            int count = Mathf.Min(m_buffer.Length, Mathf.FloorToInt(m_emit));
            m_emit -= count;
            for (int i = 0; i < count; i++)
            {
                uint seed = ++m_particleSeed;
                var emit = new ParticleSystem.EmitParams
                {
                    position = m_turret ? m_hands[(int)(seed & 1u)] : m_start,
                    startLifetime = m_turret ? .5f : .46f + (seed % 7u) * .032f,
                    startSize = (m_turret ? .035f : .021f + (seed % 5u) * .004f) * m_playerScale,
                    randomSeed = seed
                };
                m_particles.Emit(emit, 1);
            }
            int alive = m_particles.GetParticles(m_buffer);
            for (int i = 0; i < alive; i++)
            {
                var particle = m_buffer[i];
                float t = Mathf.Clamp01(1f - particle.remainingLifetime / particle.startLifetime);
                float edge = Mathf.Sin(t * Mathf.PI);
                uint seed = particle.randomSeed;
                float drift = ((int)(seed % 9u) - 4) * .031f * m_ribbonScale;
                particle.position = m_turret ? TurretPoint((int)(seed & 1u), t) :
                    RibbonPoint(t) + edge * drift * (m_waveSide + m_waveUp * Mathf.Sin(seed % 17u));
                particle.startColor = m_turret ? ParticleTint(edge) : new Color(1f, 1f, 1f, edge);
                m_buffer[i] = particle;
            }
            m_particles.SetParticles(m_buffer, alive);
        }

        private Color ParticleTint(float alpha) =>
            new(m_turretColour.r, m_turretColour.g, m_turretColour.b, m_turretColour.a * alpha);

        private void SetAppearance(Renderer renderer, RenderMode mode, float fade, float phase, float time)
        {
            m_properties.SetFloat(Intensity, m_turret ? m_turretIntensity : m_intensity * m_powerMultiplier);
            m_properties.SetColor(Tint, m_colour);
            m_properties.SetFloat(Mode, (float)mode);
            m_properties.SetVector(Animation, new Vector4(fade, phase, time, 0f));
            renderer.SetPropertyBlock(m_properties);
        }
    }
}
