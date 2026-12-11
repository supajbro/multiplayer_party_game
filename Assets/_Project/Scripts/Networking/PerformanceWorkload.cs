using System;
using System.Diagnostics;

namespace CouchGuys.Networking
{
    /// <summary>Allocation-free, inclusive main-thread timings. No stopwatch reads when inactive.</summary>
    public static class PerformanceWorkload
    {
        public enum SystemId { TeammateAI, DeliveryUpdate, DeliveryPhysics, TeammateSpawn, Count }
        public struct Totals
        {
            public double aiMs, deliveryMs, deliveryPhysicsMs, spawnMs;
            public int aiCalls, deliveryCalls, deliveryPhysicsCalls, spawnCalls;
        }
        internal static bool Active;
        private static readonly Totals[] s_totals = new Totals[2];
        private static readonly int[] s_frames = { -1, -1 };
        public readonly struct Scope : IDisposable
        {
            private readonly SystemId m_id;
            private readonly long m_started;
            private readonly int m_frame;
            internal Scope(SystemId id, int frame) { m_id = id; m_frame = frame; m_started = Active ? Stopwatch.GetTimestamp() : 0; }
            public void Dispose()
            {
                if (m_started == 0 || !Active) return;
                double ms = (Stopwatch.GetTimestamp() - m_started) * 1000.0 / Stopwatch.Frequency;
                int slot = m_frame & 1;
                if (s_frames[slot] != m_frame) { s_frames[slot] = m_frame; s_totals[slot] = default; }
                ref Totals totals = ref s_totals[slot];
                switch (m_id)
                {
                    case SystemId.TeammateAI: totals.aiMs += ms; totals.aiCalls++; break;
                    case SystemId.DeliveryUpdate: totals.deliveryMs += ms; totals.deliveryCalls++; break;
                    case SystemId.DeliveryPhysics: totals.deliveryPhysicsMs += ms; totals.deliveryPhysicsCalls++; break;
                    case SystemId.TeammateSpawn: totals.spawnMs += ms; totals.spawnCalls++; break;
                }
            }
        }
        public static Scope Measure(SystemId id, int unityFrame) => new(id, unityFrame);
        internal static Totals Take(int frame)
        {
            int slot = frame & 1;
            if (s_frames[slot] != frame) return default;
            var result = s_totals[slot]; s_totals[slot] = default; s_frames[slot] = -1; return result;
        }
        internal static void Reset() { Array.Clear(s_totals, 0, s_totals.Length); s_frames[0] = s_frames[1] = -1; }
    }
}
