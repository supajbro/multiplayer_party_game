using System;
using UnityEngine;

namespace CouchGuys.Gameplay
{
    // Owned by one simulation component. Consume results before the next query of the same
    // kind. A full buffer may omit the closest valid hit, so repeat until all hits fit.
    internal struct PhysicsQueryBuffer
    {
        private RaycastHit[] m_hits;
        private Collider[] m_overlaps;

        internal ArraySegment<RaycastHit> Raycast(Ray ray, float distance, int mask, QueryTriggerInteraction triggers)
            => Raycast(ray.origin, ray.direction, distance, mask, triggers);

        internal ArraySegment<RaycastHit> Raycast(Vector3 origin, Vector3 direction,
            float distance, int mask, QueryTriggerInteraction triggers)
        {
            m_hits ??= new RaycastHit[8];
            int count;
            while ((count = Physics.RaycastNonAlloc(origin, direction, m_hits, distance, mask, triggers)) == m_hits.Length)
                m_hits = new RaycastHit[m_hits.Length * 2];
            return new ArraySegment<RaycastHit>(m_hits, 0, count);
        }

        internal ArraySegment<RaycastHit> SphereCast(Vector3 origin, float radius, Vector3 direction,
            float distance, int mask, QueryTriggerInteraction triggers)
        {
            m_hits ??= new RaycastHit[8];
            int count;
            while ((count = Physics.SphereCastNonAlloc(origin, radius, direction, m_hits, distance, mask, triggers)) == m_hits.Length)
                m_hits = new RaycastHit[m_hits.Length * 2];
            return new ArraySegment<RaycastHit>(m_hits, 0, count);
        }

        internal ArraySegment<RaycastHit> BoxCast(Vector3 centre, Vector3 halfExtents, Vector3 direction,
            Quaternion rotation, float distance, int mask, QueryTriggerInteraction triggers)
        {
            m_hits ??= new RaycastHit[8];
            int count;
            while ((count = Physics.BoxCastNonAlloc(centre, halfExtents, direction, m_hits,
                rotation, distance, mask, triggers)) == m_hits.Length)
                m_hits = new RaycastHit[m_hits.Length * 2];
            return new ArraySegment<RaycastHit>(m_hits, 0, count);
        }

        internal ArraySegment<Collider> OverlapSphere(Vector3 centre, float radius, int mask,
            QueryTriggerInteraction triggers)
        {
            m_overlaps ??= new Collider[16];
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(centre, radius, m_overlaps, mask, triggers)) == m_overlaps.Length)
                m_overlaps = new Collider[m_overlaps.Length * 2];
            return new ArraySegment<Collider>(m_overlaps, 0, count);
        }
    }
}
