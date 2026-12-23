using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    public sealed partial class TrafficVehicleController
    {
        // Four independently breakable panes, officer and seat state in one snapshot.
        private readonly SyncVar<byte> m_cabin = new();
        private const byte Down = 16, Occupied = 32, Pursuing = 64;
        internal bool IsPursuing => (m_cabin.Value & Pursuing) != 0;
        internal void SetPursuing(bool pursuing) =>
            m_cabin.Value = (byte)(pursuing ? m_cabin.Value | Pursuing : m_cabin.Value & ~Pursuing);
        internal bool OfficerDown => (m_cabin.Value & Down) != 0;
        internal bool PatrolOccupied => (m_cabin.Value & Occupied) != 0;

        private void CabinChanged(byte previous, byte next, bool asServer) =>
            m_patrol?.ApplyCabin(IsDestroyed ? 15 : next, (next & Down) != 0 || IsDestroyed);

        internal bool HitPatrolWindow(Ray shot, float damage, Component offender) =>
            m_patrol != null && IsServerInitialized && !IsDestroyed && damage > 0 &&
            CanTakeDamageFrom(offender) && m_patrol.HitCabin(shot, damage);

        internal bool BreakPane(int pane, Vector3 local)
        {
            int bit = 1 << pane;
            if ((m_cabin.Value & bit) != 0) return false;
            m_cabin.Value |= (byte)bit;
            ShatterObserversRpc(local);
            return true;
        }

        [ObserversRpc]
        private void ShatterObserversRpc(Vector3 local) => m_patrol?.Shatter(local);

        internal void ReplacePatrolServer(PoliceSettings policy)
        {
            var server = ServerManager;
            var manager = m_manager;
            var position = m_rigidbody.position;
            var heading = Quaternion.Euler(0f, m_rigidbody.rotation.eulerAngles.y, 0f);

            // Retire the pursuit without triggering wreck damage or leaving two colliders at the seat.
            m_rigidbody.detectCollisions = false;
            Despawn(DespawnType.Destroy);
            SpawnPlayerPatrolServer(server, policy, position, heading, manager);
        }

        internal static void SpawnPlayerPatrolServer(FishNet.Managing.Server.ServerManager server,
            PoliceSettings policy, Vector3 position, Quaternion heading, TrafficManager manager = null)
        {
            var car = Instantiate(policy.Car, position, heading);
            var vehicle = car.GetComponent<TrafficVehicleController>();
            vehicle.m_cabin.Value = Down;
            vehicle.m_patrol.StartAbandonedLifetime();
            server.Spawn(car);
            vehicle.InitialiseRogueServer(policy.Driving, manager, 0);
            // FishNet configures isKinematic again when the host client starts observing.
            // Hold the exact handoff pose independently of that network initialization.
            vehicle.m_rigidbody.constraints = RigidbodyConstraints.FreezeAll;
            vehicle.m_rigidbody.Sleep();
        }

        internal void SetPatrolOccupied(bool occupied)
        {
            if (occupied)
            {
                m_rigidbody.constraints = RigidbodyConstraints.FreezeRotation;
                m_rigidbody.maxDepenetrationVelocity = 2f;
                m_rigidbody.linearVelocity = Vector3.zero;
                m_rigidbody.WakeUp();
            }
            else if (m_rigidbody.constraints != RigidbodyConstraints.FreezeAll)
                m_rigidbody.constraints = RigidbodyConstraints.FreezeRotation;
            m_cabin.Value = (byte)(occupied ? m_cabin.Value | Occupied : m_cabin.Value & ~Occupied);
        }
    }
}
