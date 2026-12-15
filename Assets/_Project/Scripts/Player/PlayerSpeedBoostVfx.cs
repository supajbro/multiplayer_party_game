using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>One locally animated saved mesh per replica; no particle or VFX network traffic.</summary>
    [DefaultExecutionOrder(220)]
    [DisallowMultipleComponent]
    public sealed class PlayerSpeedBoostVfx : MonoBehaviour
    {
        [SerializeField] private MeshRenderer m_lightning;
        [Header("Lightning")]
        [SerializeField, ColorUsage(true, true)] private Color m_colour = new(1f, .025f, .045f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color m_coreColour = new(1f, .82f, .8f, 1f);
        [SerializeField, Min(0f), Tooltip("Degrees per second before individual orbit variation.")]
        private float m_orbitSpeed = 650f;
        [SerializeField, Min(.1f)] private float m_radius = .72f;
        [SerializeField, Range(1, 18)] private int m_lightningDensity = 12;
        [SerializeField, Range(0f, 5f)] private float m_intensity = 1.4f;
        [SerializeField, Min(.001f)] private float m_width = .035f;
        [SerializeField, Range(.05f, 1f)] private float m_dashLength = .45f;
        [SerializeField, Min(1f)] private float m_regenerationRate = 13f;
        [SerializeField] private Vector3 m_centre = new(0f, .95f, 0f);
        [SerializeField, Min(0f)] private float m_orbitHeight = .55f;
        [Header("Movement streaks")]
        [SerializeField, Range(0f, 1f)] private float m_trailIntensity = .32f;
        [SerializeField, Min(0f)] private float m_trailLength = .8f;
        private PlayerSpeedBoost m_boost;
        private PlayerHealth m_health;
        private MaterialPropertyBlock m_properties;
        private Vector3 m_previousPosition, m_velocity;
        private float m_age;
        public bool IsVisible => m_lightning != null && m_lightning.enabled;

        private static readonly int Colour = Shader.PropertyToID("_Tint");
        private static readonly int Core = Shader.PropertyToID("_CoreTint");
        private static readonly int Orbit = Shader.PropertyToID("_Orbit");
        private static readonly int Shape = Shader.PropertyToID("_Shape");
        private static readonly int Centre = Shader.PropertyToID("_Centre");
        private static readonly int Motion = Shader.PropertyToID("_Motion");
        private static readonly int Trail = Shader.PropertyToID("_Trail");

        private void Awake()
        {
            m_boost = GetComponentInParent<PlayerSpeedBoost>();
            m_health = GetComponentInParent<PlayerHealth>();
            m_properties = new MaterialPropertyBlock();
            Clear();
        }
        private void OnEnable() { m_previousPosition = transform.position; m_velocity = Vector3.zero; }
        private void OnDisable() => Clear();
        private void Clear()
        {
            if (m_lightning != null) m_lightning.enabled = false;
            m_age = 0f; m_velocity = Vector3.zero;
        }
        private void LateUpdate()
        {
            Vector3 position = transform.position;
            Vector3 displacement = position - m_previousPosition;
            m_previousPosition = position;
            bool active = m_boost != null && m_boost.NetworkObject != null &&
                m_boost.IsClientInitialized && m_boost.IsSpawned && m_boost.Remaining > 0f &&
                m_health != null && m_health.IsAlive;
            if (!active) { if (IsVisible) Clear(); return; }
            Vector3 velocity = Time.deltaTime > .0001f ? displacement / Time.deltaTime : Vector3.zero;
            // Teleports and scene transitions must never produce giant lightning streaks.
            if (velocity.sqrMagnitude > 900f) velocity = Vector3.zero;
            m_velocity = Vector3.Lerp(m_velocity, velocity, 1f - Mathf.Exp(-18f * Time.deltaTime));
            m_age += Time.deltaTime;
            Apply(m_age, m_velocity);
        }
        // Shared by the local simulation and the non-interactive rendered validation harness.
        private void Apply(float age, Vector3 worldVelocity)
        {
            if (m_lightning == null) return;
            m_properties ??= new MaterialPropertyBlock();
            m_properties.SetColor(Colour, m_colour);
            m_properties.SetColor(Core, m_coreColour);
            m_properties.SetVector(Orbit, new Vector4(m_radius, m_orbitSpeed * Mathf.Deg2Rad, m_orbitHeight, age));
            m_properties.SetVector(Shape, new Vector4(m_width, m_dashLength, m_regenerationRate, m_lightningDensity));
            m_properties.SetVector(Centre, m_centre);
            m_properties.SetVector(Motion, transform.InverseTransformDirection(worldVelocity));
            m_properties.SetVector(Trail, new Vector4(m_trailLength, m_trailIntensity, m_intensity, 0f));
            m_lightning.SetPropertyBlock(m_properties);
            m_lightning.enabled = true;
        }
    }
}
