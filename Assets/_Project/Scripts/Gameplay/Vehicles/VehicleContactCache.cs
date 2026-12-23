using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    // Player vehicles can gain/lose cargo and riders. Share one hierarchy scan across
    // all traffic cars in the physics step. Traffic has a fixed hierarchy per variant.
    internal sealed class VehicleContactCache
    {
        private readonly List<Collider> m_candidates = new();
        private double m_step = double.NegativeInfinity;
        private bool m_dirty = true;
        internal readonly List<Collider> Active = new();
        internal Rigidbody Body { get; private set; }
        internal Bounds Bounds { get; private set; }
        internal int Revision { get; private set; }

        internal void Invalidate()
        {
            m_dirty = true;
            Revision++;
        }

        internal VehicleContactCache Refresh(Rigidbody body, bool dynamicHierarchy)
        {
            if (!m_dirty && Body == body && m_step == Time.fixedTimeAsDouble) return this;
            m_step = Time.fixedTimeAsDouble;
            if (m_dirty || dynamicHierarchy || Body != body)
            {
                Body = body;
                body.GetComponentsInChildren(true, m_candidates);
                m_dirty = false;
            }

            int count = 0;
            Bounds bounds = default;
            foreach (var collider in m_candidates)
            {
                if (collider == null || collider.isTrigger || !collider.enabled ||
                    !collider.gameObject.activeInHierarchy || collider.attachedRigidbody != body) continue;
                if (count == 0) bounds = collider.bounds;
                else bounds.Encapsulate(collider.bounds);
                if (count == Active.Count)
                {
                    Active.Add(collider);
                    Revision++;
                }
                else if (Active[count] != collider)
                {
                    Active[count] = collider;
                    Revision++;
                }
                count++;
            }
            if (count < Active.Count)
            {
                Active.RemoveRange(count, Active.Count - count);
                Revision++;
            }
            Bounds = bounds;
            return this;
        }
    }
}
