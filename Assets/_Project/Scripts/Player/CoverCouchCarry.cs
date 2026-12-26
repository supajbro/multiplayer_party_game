using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>Connects the staged carrier to the couch without a network carry session.</summary>
    public sealed class CoverCouchCarry : MonoBehaviour
    {
        [SerializeField] private PlayerCharacterVisual m_passenger;
        [SerializeField] private Transform m_couch;
        [SerializeField] private MagneticCarryEffect m_aura;
        [SerializeField] private RobotFaceDisplay m_face;
        [SerializeField] private RobotFaceExpression m_expression = RobotFaceExpression.Happy;

        private void Start()
        {
            if (m_face != null) m_face.SetExpression(m_expression);
            var pose = m_passenger.Animation;
            m_aura.Attach(pose.m_handLeft, pose.m_handRight, m_passenger.CameraBodyRoot,
                m_couch, m_passenger.transform, m_couch);
        }
    }
}
