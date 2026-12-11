using CouchGuys.Gameplay.Sled;
using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class ThirdPersonPlayerController
    {
        private SledController m_sledPlatform;
        private Matrix4x4 m_previousSledMatrix;
        private Quaternion m_previousSledRotation;

        private void ClearSledPlatform() => m_sledPlatform = null;

        private void OnDisable() => ClearSledPlatform();

        private void RecordSledPlatformContact(Collider surface, Vector3 normal)
        {
            // Side/underside impacts must never attach a rider. Loaded cargo is
            // parented under the sled, so standing on it uses the same support.
            if (normal.y < .65f || normal.y < m_groundNormal.y) return;
            ClearSledPlatform();
            if (m_verticalVelocity > 0f || m_externalControlPaused || surface == null) return;
            var sled = surface.GetComponentInParent<SledController>();
            if (sled == null || !sled.isActiveAndEnabled) return;
            m_sledPlatform = sled;
            m_previousSledMatrix = sled.transform.localToWorldMatrix;
            m_previousSledRotation = sled.transform.rotation;
        }

        private Vector3 ConsumeSledPlatformDisplacement()
        {
            var sled = m_sledPlatform;
            if (sled == null || !sled.isActiveAndEnabled || m_externalControlPaused ||
                m_verticalVelocity > 0f || CatapultInFlight || m_worldGrappleActive ||
                (m_trolleyInteractor != null && (m_trolleyInteractor.IsPushing || m_trolleyInteractor.RidingTrolley != null)) ||
                (m_hoverboardInteractor != null && (m_hoverboardInteractor.IsMounted || m_hoverboardInteractor.RidingBoard != null)))
            {
                ClearSledPlatform();
                return Vector3.zero;
            }

            // Follow the point underneath the player's current position, including
            // turns and vertical travel, without parenting the networked player or
            // changing couch/sled simulation. Normal owner movement replicates it.
            Matrix4x4 current = sled.transform.localToWorldMatrix;
            Vector3 carriedPosition = current.MultiplyPoint3x4(
                m_previousSledMatrix.inverse.MultiplyPoint3x4(transform.position));
            float yaw = Mathf.DeltaAngle(m_previousSledRotation.eulerAngles.y, sled.transform.eulerAngles.y);
            transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * transform.rotation;
            m_previousSledMatrix = current;
            m_previousSledRotation = sled.transform.rotation;
            return carriedPosition - transform.position;
        }
    }
}
