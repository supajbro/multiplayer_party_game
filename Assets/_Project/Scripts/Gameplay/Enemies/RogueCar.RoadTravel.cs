using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    public sealed partial class RogueCar
    {
        private Vector3[] m_roadPoints;
        private int m_roadIndex;
        private bool m_departing;
        internal bool IsDeparting => m_departing;

        internal void BeginRoadTravel(Vector3[] points, bool departing)
        {
            m_roadPoints = points;
            m_roadIndex = 0;
            m_departing = departing;
            m_target = null;
            m_vehiclePhase = ThreatAttackPhase.Idle;
            m_telegraph?.CancelServer();
        }

        private bool UpdateRoadTravelServer()
        {
            if (m_roadPoints == null || m_roadIndex >= m_roadPoints.Length)
            {
                if (!m_departing) return false;
                m_motor.Stop(m_settings);
                return true;
            }
            var target = m_roadPoints[m_roadIndex];
            if (Depot.DepotSafeZone.Intersects(transform.position, target))
            {
                m_roadPoints = null;
                m_motor.Stop(m_settings, true);
                return true;
            }
            if (Vector3.ProjectOnPlane(target - transform.position, Vector3.up).sqrMagnitude < 16f)
            {
                m_roadIndex++;
                return true;
            }
            float steering = m_motor.Drive(m_settings, target, m_settings.RoadArrivalSpeed,
                0f, Time.fixedDeltaTime);
            m_vehicle.UpdateRogueImpactsServer(steering * 32f);
            return true;
        }
    }
}
