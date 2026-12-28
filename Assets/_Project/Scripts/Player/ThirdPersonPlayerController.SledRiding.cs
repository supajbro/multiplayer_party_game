using CouchGuys.Gameplay.Sled;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Couch;
using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class ThirdPersonPlayerController
    {
        private Behaviour m_platform;
        private CouchCarryController m_surfing, m_orbit;
        private float m_lastOrbitYaw;
        private Vector3 m_lastOrbitCentre;

        private CouchCarryController SpinningCouch =>
            m_teammateCarrier != null && m_teammateCarrier.CarriedCouch is CouchCarryController couch &&
            couch.IsSpinning ? couch : null;

        private Vector3 ConsumeSpinOrbit()
        {
            var couch = SpinningCouch;
            Vector3 delta = Vector3.zero;
            if (couch != null)
            {
                float yaw = couch.transform.eulerAngles.y;
                Vector3 centre = couch.transform.position;
                if (m_orbit == couch)
                {
                    float angle = Mathf.DeltaAngle(m_lastOrbitYaw, yaw);
                    Vector3 rotated = Quaternion.AngleAxis(angle, Vector3.up) * (transform.position - m_lastOrbitCentre);
                    delta = Vector3.ProjectOnPlane(centre + rotated - transform.position, Vector3.up);
                }
                m_lastOrbitYaw = yaw;
                m_lastOrbitCentre = centre;
            }
            m_orbit = couch;
            return Vector3.ClampMagnitude(delta, 16f * Time.deltaTime);
        }
        private Matrix4x4 m_previousSledMatrix;
        private Quaternion m_previousSledRotation;

        private void ClearSledPlatform()
        {
            if (m_surfing != null) m_surfing.SurfersLaunched -= LaunchSurfer;
            m_surfing = null;
            m_platform = null;
        }

        private void LaunchSurfer(Vector3 velocity, double launchAt)
        {
            ClearSledPlatform();
            if (launchAt > 0d) TryLaunchFromCatapult(velocity, 3f, .25f, launchAt);
            else
            {
                m_groundNormal = Vector3.zero;
                m_verticalVelocity = Mathf.Max(5f, velocity.y + 2f);
                ApplyExternalImpulse(Vector3.ProjectOnPlane(velocity, Vector3.up), true);
            }
        }

        private void OnDisable()
        {
            ClearJumpWindows();
            ClearSledPlatform();
        }

        private void RecordSledPlatformContact(Collider surface, Vector3 normal)
        {
            // Side/underside impacts must never attach a rider. Loaded cargo is
            // parented under the sled, so standing on it uses the same support.
            if (normal.y < .65f || normal.y < m_groundNormal.y) return;
            ClearSledPlatform();
            if (m_verticalVelocity > 0f || m_externalControlPaused || surface == null) return;
            var sled = surface.GetComponentInParent<SledController>();
            if (sled != null && sled.isActiveAndEnabled) m_platform = sled;
            else if (surface.attachedRigidbody != null &&
                     surface.attachedRigidbody.TryGetComponent(out WaterBoatMotor boat))
                m_platform = boat;
            else
            {
                var couch = surface.GetComponentInParent<CouchCarryController>();
                if (couch == null || !couch.isActiveAndEnabled || couch.IsSled || couch.IsLoaded ||
                    !couch.IsPickupAvailable || couch.CatapultInFlight ||
                    (m_teammateCarrier != null && m_teammateCarrier.IsCarrying)) return;
                m_platform = m_surfing = couch;
                couch.SurfersLaunched += LaunchSurfer;
            }
            m_previousSledMatrix = m_platform.transform.localToWorldMatrix;
            m_previousSledRotation = m_platform.transform.rotation;
        }

        private Vector3 ConsumeSledPlatformDisplacement()
        {
            var platform = m_platform;
            if (m_surfing != null && (m_surfing.IsLoaded || !m_surfing.IsPickupAvailable ||
                (m_teammateCarrier != null && m_teammateCarrier.IsCarrying))) platform = null;
            if (platform == null || !platform.isActiveAndEnabled || m_externalControlPaused ||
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
            Matrix4x4 current = platform.transform.localToWorldMatrix;
            Vector3 carriedPosition = current.MultiplyPoint3x4(
                m_previousSledMatrix.inverse.MultiplyPoint3x4(transform.position));
            float yaw = Mathf.DeltaAngle(m_previousSledRotation.eulerAngles.y, platform.transform.eulerAngles.y);
            // Surfing keeps world-space aim independent from a spinning couch.
            if (m_surfing != null && (carriedPosition - transform.position).sqrMagnitude > 4f)
                return Vector3.zero;
            if (m_surfing == null) transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * transform.rotation;
            m_previousSledMatrix = current;
            m_previousSledRotation = platform.transform.rotation;
            return carriedPosition - transform.position;
        }
    }
}
