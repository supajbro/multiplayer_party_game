using CouchGuys.Networking;
using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    // Authored in the destination scene so no island assets are referenced by the Suburbs.
    public sealed class WaterRegionArrival : MonoBehaviour
    {
        public const string SceneName = "WaterRegion";
        public static WaterRegionArrival Active { get; private set; }

        [SerializeField] private Transform m_landingCentre;
        [SerializeField, Min(1.5f)] private float m_spacing = 2.5f;
        [SerializeField, Min(.6f)] private float m_revealSeconds = 1.1f;
        [SerializeField, Min(.1f)] private float m_rideSpeed = 18f;
        [SerializeField, Min(.5f)] private float m_flightSeconds = 3.5f;
        [SerializeField, Min(0f)] private float m_arcHeight = 16f;
        [SerializeField, Min(1f)] private float m_rescueDepth = 3f;

        public float RevealSeconds => m_revealSeconds;
        public float Duration => m_revealSeconds + m_flightSeconds;
        public Quaternion Heading => transform.rotation;

        private void OnEnable() => Active = this;
        private void OnDisable() { if (Active == this) Active = null; }

        private void Update()
        {
            // The prototype ocean has no swimming or floor. Recover the locally
            // controlled character if they step off the sandbar after landing.
            var player = NetworkPlayerOwnership.LocalPlayer;
            if (player == null || player.gameObject.scene != gameObject.scene ||
                player.transform.position.y >= m_landingCentre.position.y - m_rescueDepth) return;
            if (player.TryGetComponent(out ThirdPersonPlayerController motor) && !motor.ExternalControlPaused)
                motor.Teleport(Landing(player.OwnerId % 4), Heading);
        }

        public Vector3 Landing(int seat) =>
            m_landingCentre.position + transform.right * ((1.5f - seat) * m_spacing);

        public Vector3 CouchPosition(float elapsed)
        {
            float fall = Mathf.Max(0f, elapsed - m_revealSeconds);
            return transform.position + transform.forward * (m_rideSpeed * Mathf.Max(0f, elapsed))
                + Vector3.down * (4.905f * fall * fall);
        }

        public Vector3 FlightPosition(int seat, Vector3 seatOffset, float elapsed)
        {
            float t = Mathf.Clamp01((elapsed - m_revealSeconds) / m_flightSeconds);
            Vector3 start = CouchPosition(m_revealSeconds) + Heading * seatOffset;
            return Vector3.Lerp(start, Landing(seat), t) + Vector3.up * (4f * m_arcHeight * t * (1f - t));
        }
    }
}
