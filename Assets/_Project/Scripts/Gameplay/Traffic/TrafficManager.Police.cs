using System.Collections.Generic;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Player;
using FishNet;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    public sealed partial class TrafficManager
    {
        [SerializeField] private PoliceSettings m_police;
        private static event System.Action<NetworkBehaviour, bool> Casualty;
        private Vehicles.GetawayRoadRouter m_policeRoads;
        private readonly Dictionary<NetworkBehaviour, Pursuit> m_pursuits = new();
        private readonly List<NetworkBehaviour> m_closedCases = new();

        internal sealed class Pursuit
        {
            public NetworkBehaviour Target;
            public readonly List<PoliceCar> Cars = new();
            public int Heat, Level, Dispatched, Quota;
            public float CoolAt, DispatchAt, AttackAt;
            // Dispatched counts every unit ever sent, including wrecks. Only escalation increases Quota.
            public bool Closed => Level > 0 && Dispatched >= Quota && Cars.Count == 0;

            public void Cool(float now, PoliceSettings settings)
            {
                if (Level > 0 || Heat == 0 || now < CoolAt) return;
                float interval = Mathf.Max(.1f, settings.CoolingInterval);
                int steps = 1 + Mathf.FloorToInt((now - CoolAt) / interval);
                Heat = Mathf.Max(0, Heat - steps);
                CoolAt += steps * interval;
            }

            public void Record(float now, int amount, PoliceSettings settings)
            {
                Cool(now, settings);
                Heat += amount;
                CoolAt = now + settings.CoolingDelay;
                var thresholds = settings.Thresholds;
                Level = Heat >= thresholds.z ? 3 : Heat >= thresholds.y ? 2 : Heat >= thresholds.x ? 1 : 0;
                if (Level > 0) Quota = Mathf.Max(Mathf.Max(1, Quota), settings.SquadSizes[Level - 1]);
            }
        }

        private void StartPolice()
        {
            if (m_police == null) m_police = Resources.Load<PoliceSettings>("Traffic/PoliceSettings");
            Casualty += RecordCasualty;
        }

        internal static void ReportCasualty(Component source, bool vehicle)
        {
            if (source == null) return;
            NetworkBehaviour actor = source.GetComponent<PlayerHealth>();
            if (actor == null) actor = source.GetComponent<ThiefHealth>();
            if (actor == null) actor = source as Vehicles.GetawayTruckController;
            if (actor != null && actor.IsServerInitialized) Casualty?.Invoke(actor, vehicle);
        }

        public int WantedLevelServer(NetworkBehaviour actor) =>
            actor != null && m_pursuits.TryGetValue(actor, out var pursuit) && !pursuit.Closed ? pursuit.Level : 0;

        private void RecordCasualty(NetworkBehaviour actor, bool vehicle)
        {
            if (!m_regionReady || m_police == null || m_police.Driving == null || m_police.Car == null) return;
            if (!m_pursuits.TryGetValue(actor, out var pursuit) || pursuit.Closed)
                m_pursuits[actor] = pursuit = new Pursuit { Target = actor };
            pursuit.Record(Time.time, vehicle ? m_police.CarHeat : m_police.PedestrianHeat, m_police);
        }

        private void UpdatePolice()
        {
            if (m_pursuits.Count == 0) return;
            if (!IsServerStarted()) { ClearPolice(); return; }
            m_closedCases.Clear();
            foreach (var pair in m_pursuits)
            {
                var pursuit = pair.Value;
                var actor = pair.Key;
                if (actor == null || !actor.IsSpawned || actor is ThiefHealth thief && !thief.IsAlive ||
                    actor is Vehicles.GetawayTruckController getaway && getaway.State == Vehicles.GetawayTruckState.Destroyed)
                {
                    ReleaseSquad(pursuit);
                    m_closedCases.Add(actor);
                    continue;
                }
                pursuit.Cool(Time.time, m_police);
                if (pursuit.Heat == 0 || pursuit.Closed) { m_closedCases.Add(actor); continue; }
                if (pursuit.Dispatched >= pursuit.Quota || Time.time < pursuit.DispatchAt ||
                    DepotSafeZone.Contains(actor.transform.position)) continue;
                pursuit.DispatchAt = Time.time + Mathf.Max(.1f, m_police.DispatchInterval);
                if (!FindPatrolRoad(pursuit, out var position, out var rotation)) continue;
                NetworkObject car = Instantiate(m_police.Car, position, rotation);
                InstanceFinder.ServerManager.Spawn(car);
                car.GetComponent<TrafficVehicleController>().InitialiseRogueServer(m_police.Driving, this, 0);
                var patrol = car.GetComponent<PoliceCar>();
                if (m_policeRoads == null)
                {
                    m_policeRoads = new Vehicles.GetawayRoadRouter();
                    m_policeRoads.Build(m_generator);
                }
                patrol.Assign(pursuit, m_police, pursuit.Dispatched++, m_policeRoads);
                if (actor is ThiefHealth && actor.TryGetComponent(out ThiefNavigator navigator))
                    navigator.PolicePursuit = pursuit;
                pursuit.Cars.Add(patrol);
            }
            foreach (var actor in m_closedCases) m_pursuits.Remove(actor);
        }

        private bool FindPatrolRoad(Pursuit pursuit, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            var target = pursuit.Target.transform.position;
            var settings = m_police.Driving;
            float best = float.PositiveInfinity;
            float minimum = Mathf.Max(settings.MinimumSpawnDistance, m_settings.MinimumPlayerSpawnDistance);
            foreach (var route in m_laneGraph.Routes)
            for (int i = 0; i + 1 < route.Waypoints.Length; i++)
            {
                Vector3 road = route.Waypoints[i];
                Vector3 toward = Vector3.ProjectOnPlane(target - road, Vector3.up);
                float distance = toward.magnitude;
                if (distance < minimum || distance >= best) continue;
                Vector3 direction = Vector3.ProjectOnPlane(route.Waypoints[i + 1] - road, Vector3.up).normalized;
                if (direction.sqrMagnitude < .1f) continue;
                if (Vector3.Dot(direction, toward) < 0) direction = -direction;
                float score = distance + 15f * (1f - Vector3.Dot(direction, toward.normalized));
                foreach (var unit in pursuit.Cars)
                    if ((unit.transform.position - road).sqrMagnitude < 400f) score += 35f;
                if (score >= best || DepotSafeZone.ContainsExpanded(road, settings.DepotClearance)) continue;
                bool close = false;
                foreach (var player in PlayerHealth.Instances)
                    if (player != null && player.IsSpawned && (player.transform.position - road).sqrMagnitude < minimum * minimum)
                    { close = true; break; }
                if (close || !IsSpawnClear(road)) continue;
                var candidate = road + Vector3.up * .7f;
                var facing = Quaternion.LookRotation(direction);
                if (Physics.CheckBox(candidate + Vector3.up * .9f, new Vector3(1.18f, .75f, 2f),
                    facing, ~0, QueryTriggerInteraction.Ignore)) continue;
                // Missing camera reports must not prevent a squad from ever arriving.
                if (!HiddenFromAllPlayers(candidate)) score += 50f;
                if (score >= best) continue;
                best = score;
                position = candidate;
                rotation = facing;
            }
            return !float.IsPositiveInfinity(best);
        }

        private static void ReleaseSquad(Pursuit pursuit)
        {
            if (!IsServerStarted()) return;
            foreach (var car in pursuit.Cars)
                if (car != null && car.TryGetComponent(out NetworkObject obj) && obj.IsSpawned)
                    InstanceFinder.ServerManager.Despawn(obj, DespawnType.Destroy);
        }

        private void ClearPolice()
        {
            foreach (var pursuit in m_pursuits.Values) ReleaseSquad(pursuit);
            m_pursuits.Clear();
            m_policeRoads = null;
        }
    }
}
