using System.Collections.Generic;
using CouchGuys.Player;
using FishNet.Component.Transforming;
using FishNet.Managing.Scened;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    public sealed partial class FlameCouchController
    {
        private readonly SyncVar<uint> m_revealTick = new();
        private float m_readyDeadline;
        public bool IsTransferring => Phase == FlameCouchRidePhase.LoadingWater || Phase == FlameCouchRidePhase.Launch;
        public float ArrivalSeconds => (float)(TimeManager.TimePassed(m_revealTick.Value, true)
            + TimeManager.GetTickPercentAsDouble() * TimeManager.TickDelta);

        private void BeginWaterTransferServer()
        {
            ClearAmbushServer();
            m_route = null;
            m_generator = null;
            m_depot = null;
            m_phase.Value = FlameCouchRidePhase.LoadingWater;
            m_readyDeadline = 0f;
            var party = new List<NetworkObject>(5) { NetworkObject };
            for (int i = 0; i < 4; i++)
                if (GetOccupant(i) != null) party.Add(GetOccupant(i));

            NetworkManager.SceneManager.LoadGlobalScenes(new SceneLoadData(WaterRegionArrival.SceneName)
            {
                ReplaceScenes = ReplaceOption.All,
                MovedNetworkObjects = party.ToArray()
            });
        }

        private void UpdateWaterTransferServer()
        {
            var arrival = WaterRegionArrival.Active;
            if (arrival == null || gameObject.scene != arrival.gameObject.scene) return;
            if (Phase == FlameCouchRidePhase.LoadingWater)
            {
                if (m_readyDeadline == 0f)
                {
                    m_readyDeadline = Time.realtimeSinceStartup + 120f;
                    m_body.position = arrival.transform.position;
                    m_body.rotation = arrival.Heading;
                    GetComponent<NetworkTransform>().Teleport();
                }

                // Server scene completion alone doesn't mean the riders have loaded.
                NetworkManager.SceneManager.SceneConnections.TryGetValue(gameObject.scene, out var ready);
                for (int i = 0; i < 4; i++)
                {
                    var passenger = GetOccupant(i);
                    if (passenger == null || !passenger.Owner.IsActive || ready != null && ready.Contains(passenger.Owner)) continue;
                    if (Time.realtimeSinceStartup > m_readyDeadline) passenger.Owner.Disconnect(true);
                    return;
                }
                m_revealTick.Value = TimeManager.Tick + (uint)Mathf.CeilToInt(.4f / (float)TimeManager.TickDelta);
                m_phase.Value = FlameCouchRidePhase.Launch;
            }

            float elapsed = ArrivalSeconds;
            m_body.MovePosition(arrival.CouchPosition(elapsed));
            if (elapsed < arrival.Duration) return;
            for (int i = 0; i < 4; i++)
                if (GetOccupant(i) != null && GetOccupant(i).TryGetComponent(out PlayerTruckInteractor rider))
                    rider.LandFromFlameCouchServer(this, arrival.Landing(i), arrival.Heading);
            Despawn();
        }
    }
}
