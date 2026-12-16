using CouchGuys.Gameplay.Traffic;
using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    /// <summary>Local presentation of replicated movement/health; every effect is prefab-authored.</summary>
    public sealed class RogueCarWorldPresentation : MonoBehaviour
    {
        [SerializeField] private TrafficVehicleController m_vehicle;
        [SerializeField] private RogueCarSettings m_settings;
        [SerializeField] private Transform m_bodyVisual;
        [SerializeField] private AudioSource m_horn;
        [SerializeField] private AudioSource m_engine;
        [SerializeField] private ParticleSystem m_damageSmoke;
        [SerializeField] private ParticleSystem[] m_tireSmoke;
        [SerializeField] private TrailRenderer[] m_skidMarks;
        [SerializeField] private Transform[] m_loosePanels;
        [SerializeField, Min(0f)] private float m_hornDistance = 65f;
        [SerializeField, Min(1f)] private float m_hornInterval = 14f;
        [SerializeField, Range(0f, 8f)] private float m_maximumLean = 3f;
        [SerializeField, Range(0f, 1f)] private float m_smokeHealthFraction = .6f;
        [SerializeField, Range(0f, 1f)] private float m_loosePanelHealthFraction = .3f;
        private Vector3 m_previousPosition;
        private Quaternion m_previousRotation, m_restRotation;
        private Quaternion[] m_panelRotations;
        private float m_nextHorn;
        private float m_speed, m_turn;
        private bool m_sampled;
        private Vehicles.VehicleAudioEmitter m_audio;
        private readonly RaycastHit[] m_groundHits = new RaycastHit[16];

        private void Awake()
        {
            m_audio = GetComponent<Vehicles.VehicleAudioEmitter>();
            m_restRotation = m_bodyVisual.localRotation;
            m_panelRotations = new Quaternion[m_loosePanels.Length];
            for (int i = 0; i < m_loosePanels.Length; i++) m_panelRotations[i] = m_loosePanels[i].localRotation;
        }

        private void LateUpdate()
        {
            if (!m_vehicle.IsClientInitialized || !m_vehicle.IsSpawned) return;
            float dt = Mathf.Max(.001f, Time.deltaTime);
            Vector3 velocity = m_sampled ? (transform.position - m_previousPosition) / dt : Vector3.zero;
            float yaw = m_sampled ? Mathf.DeltaAngle(m_previousRotation.eulerAngles.y, transform.eulerAngles.y) / dt : 0f;
            m_previousPosition = transform.position; m_previousRotation = transform.rotation; m_sampled = true;
            bool running = !m_vehicle.IsDestroyed && !m_vehicle.IsBatLaunched;
            float blend = 1f - Mathf.Exp(-8f * dt);
            m_speed = Mathf.Lerp(m_speed, Mathf.Min(30f, velocity.magnitude), blend);
            m_turn = Mathf.Lerp(m_turn, Mathf.Clamp(yaw, -120f, 120f), blend);
            float health = Mathf.Clamp01(m_vehicle.CurrentHealth / Mathf.Max(1f, m_settings.MaxHealth));
            m_audio.UpdateEngineLoop(running, Mathf.Clamp01(m_speed / Mathf.Max(1f, m_settings.MaxSpeed)), dt);
            if (running && m_engine != null && health < m_loosePanelHealthFraction)
                m_engine.volume *= .65f + .35f * Mathf.Abs(Mathf.Sin(Time.time * 19f));
            if (running && m_horn != null && Time.time >= m_nextHorn && Camera.main != null &&
                (Camera.main.transform.position - transform.position).sqrMagnitude < m_hornDistance * m_hornDistance)
            {
                m_horn.Play(); m_nextHorn = Time.time + m_hornInterval;
            }
            bool ground = false;
            Vector3 groundPoint = transform.position;
            int hits = Physics.RaycastNonAlloc(transform.position + Vector3.up, Vector3.down, m_groundHits, 2.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (m_groundHits[i].collider.attachedRigidbody == null && m_groundHits[i].normal.y > .5f)
                { ground = true; groundPoint = m_groundHits[i].point; }
            bool skid = running && ground && m_speed > 5f &&
                (Mathf.Abs(m_turn) > 32f || Mathf.Abs(Vector3.Dot(velocity, transform.right)) > 2.5f);
            foreach (var trail in m_skidMarks) if (trail != null)
            {
                var position = trail.transform.position; position.y = groundPoint.y + .025f;
                trail.transform.position = position;
                trail.emitting = skid;
            }
            foreach (var smoke in m_tireSmoke) SetEmission(smoke, skid ? 18f : 0f);
            SetEmission(m_damageSmoke, running && health < m_smokeHealthFraction ? Mathf.Lerp(5f, 24f, 1f - health) : 0f);
            if (m_bodyVisual != null)
                m_bodyVisual.localRotation = m_restRotation * Quaternion.Euler(0f, 0f,
                    running && ground ? Mathf.Clamp(-m_turn * m_speed * .005f, -m_maximumLean, m_maximumLean) : 0f);
            for (int i = 0; i < m_loosePanels.Length; i++)
                if (m_loosePanels[i] != null) m_loosePanels[i].localRotation = m_panelRotations[i] * Quaternion.Euler(
                    running && health < m_loosePanelHealthFraction ? 5f + Mathf.Sin(Time.time * 13f + i) * Mathf.Min(m_speed, 8f) : 0f, 0f, 0f);
        }

        private static void SetEmission(ParticleSystem system, float rate)
        {
            if (system == null) return;
            var emission = system.emission; emission.rateOverTime = rate;
            if (rate > 0f && !system.isPlaying) system.Play();
        }

        private void OnDisable()
        {
            m_sampled = false;
            foreach (var trail in m_skidMarks) if (trail != null) { trail.emitting = false; trail.Clear(); }
            foreach (var smoke in m_tireSmoke) if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (m_damageSmoke != null) m_damageSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (m_horn != null) m_horn.Stop();
        }
    }
}
