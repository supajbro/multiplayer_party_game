using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    /// <summary>Configures the saved long summit tunnel without stretching its repeated bays.</summary>
    [DisallowMultipleComponent]
    public sealed class SummitTunnelGeometry : MonoBehaviour
    {
        [SerializeField] private Vector2 m_authoredCrossSection = new Vector2(12f, 8f);
        [SerializeField, Min(12f)] private float m_authoredLength = 120f;
        [SerializeField] private float m_entranceOffset = -6f;
        [SerializeField, Min(8f)] private float m_sceneryHalfWidth = 65f;
        [SerializeField, Min(12f)] private float m_sceneryForwardExtent = 165f;
        [SerializeField] private RegionTransitionTrigger m_transition;
        [SerializeField] private BoxCollider m_transitionVolume;

        public float Length => m_authoredLength;
        public float EntranceOffset => m_entranceOffset;
        public float ForwardExtent => m_entranceOffset + m_authoredLength;
        public float SceneryHalfWidth => m_sceneryHalfWidth;
        public float SceneryForwardExtent => m_sceneryForwardExtent;

        public void Configure(NeighbourhoodBorderSettings settings, float transitionDepth, string destination)
        {
            transform.localScale = Vector3.Scale(transform.localScale, new Vector3(
                settings.TunnelWidth / m_authoredCrossSection.x,
                settings.TunnelHeight / m_authoredCrossSection.y, 1f));
            if (m_transition == null || m_transitionVolume == null) return;
            m_transition.gameObject.SetActive(true);
            Vector3 size = m_transitionVolume.size;
            size.z = transitionDepth;
            m_transitionVolume.size = size;
            m_transition.Initialise(destination);
        }
    }
}
