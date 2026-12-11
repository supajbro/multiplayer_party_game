using UnityEngine;

namespace CouchGuys.Gameplay.Couch
{
    /// <summary>Editable collision envelope and optional grab positions for a saved couch visual, in couch-local metres.</summary>
    public sealed class CouchVisualBounds : MonoBehaviour
    {
        [SerializeField] private Bounds m_collisionBounds = new Bounds(new Vector3(0, .72f, 0), new Vector3(2.12f, 1.44f, 1f));
        public Bounds CollisionBounds => m_collisionBounds;

        [Header("Grab point overrides")]
        [Tooltip("Enable to use this model's positions. Otherwise keep the shared Couch prefab's grab points.")]
        [SerializeField] private bool m_overrideGrabPoints;
        [Tooltip("Positions in couch-root local metres, independent of visual animation.")]
        [SerializeField] private Vector3 m_frontLeftGrabPosition = new Vector3(-.85f, .35f, -.58f);
        [SerializeField] private Vector3 m_frontRightGrabPosition = new Vector3(.85f, .35f, -.58f);
        [SerializeField] private Vector3 m_rearLeftGrabPosition = new Vector3(-.85f, .35f, .58f);
        [SerializeField] private Vector3 m_rearRightGrabPosition = new Vector3(.85f, .35f, .58f);

        public bool TryGetGrabPosition(int pointIndex, out Vector3 position)
        {
            position = pointIndex switch
            {
                0 => m_frontLeftGrabPosition,
                1 => m_frontRightGrabPosition,
                2 => m_rearLeftGrabPosition,
                3 => m_rearRightGrabPosition,
                _ => default
            };
            return m_overrideGrabPoints && pointIndex >= 0 && pointIndex < CouchCarryController.MaximumCarryPoints;
        }
    }
}
