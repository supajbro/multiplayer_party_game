using System.Collections.Generic;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Player;
using CouchGuys.Networking;
using FishNet;
using FishNet.Object;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Gameplay.Enemies
{
    public sealed partial class EnemySpawnManager
    {
        private sealed class RaiderDelivery
        {
            public int Total;
            public float CheckAt;
            public readonly List<HoverboardRaider> Boards = new();
            public readonly List<NetworkObject> Occupants = new();
        }
        private readonly Dictionary<int, RaiderDelivery> m_raiderDeliveries = new();
        private readonly HashSet<HoverboardRaider> m_capturedRaiderBoards = new();
        private readonly List<int> m_finishedRaiderDeliveries = new();
        private float m_nextRaiderUpdate;

        private void UpdateRaiderSpawning()
        {
            if (!IsServerStarted()) { m_raiderDeliveries.Clear(); m_capturedRaiderBoards.Clear(); return; }
            if (m_deliveryManager == null || Time.time < m_nextRaiderUpdate) return;
            m_nextRaiderUpdate = Time.time + .5f;
            m_finishedRaiderDeliveries.Clear();
            foreach (var pair in m_raiderDeliveries)
                if (!m_deliveryManager.TryGetDelivery(pair.Key, out var existing) ||
                    existing.Status != DeliveryState.Transport && existing.Status != DeliveryState.CouchSpawned)
                    m_finishedRaiderDeliveries.Add(pair.Key);
            foreach (int id in m_finishedRaiderDeliveries) RemoveDeliveryRaidersServer(id);
            if (!m_regionReady || GameplaySessionController.IsServerGameOver) return;
            foreach (var job in m_deliveryManager.Deliveries)
            {
                if (job.Status != DeliveryState.Transport || job.Couch == null) continue;
                var settings = m_deliveryManager.GetTierConfig(job.TierIndex)?.HoverboardRaiders;
                if (settings == null || settings.Prefab == null || settings.MaxSpawnsPerDelivery <= 0 ||
                    settings.MaxActiveBoards <= 0 || settings.SpawnChance <= 0) continue;
                if (!settings.Prefab.TryGetComponent<HoverboardRaider>(out _)) continue;
                if (!m_raiderDeliveries.TryGetValue(job.Id, out var runtime))
                {
                    runtime = new RaiderDelivery { CheckAt = Time.time + Mathf.Max(0, settings.InitialSpawnDelay) };
                    m_raiderDeliveries.Add(job.Id, runtime);
                }
                if (Time.time < runtime.CheckAt) continue;
                runtime.CheckAt = Time.time + Mathf.Max(.1f, settings.SpawnCheckInterval);
                int active = 0;
                foreach (var board in runtime.Boards)
                    if (board != null && board.IsSpawned && !board.IsCaptured && !board.Board.IsDestroyed && board.Board.Driver != null) active++;
                if (!settings.CanSpawn(runtime.Total, active, Random.value) ||
                    !TryFindRaiderSpawn(settings, job.Couch.transform.position, out var position, out var rotation)) continue;
                var instance = Instantiate(settings.Prefab, position, rotation);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(instance.gameObject, gameObject.scene);
                var raider = instance.GetComponent<HoverboardRaider>();
                if (raider == null) { Destroy(instance.gameObject); continue; }
                InstanceFinder.ServerManager.Spawn(instance);
                if (!instance.IsSpawned) { Destroy(instance.gameObject); continue; }
                if (!raider.SpawnCrewServer()) { if (instance.IsSpawned) raider.DespawnSquadServer(); continue; }
                runtime.Total++;
                runtime.Boards.Add(raider);
                foreach (var member in raider.Crew) runtime.Occupants.Add(member.NetworkObject);
            }
        }

        private bool TryFindRaiderSpawn(HoverboardRaiderSpawnSettings settings, Vector3 deliveryPosition,
            out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            PlayerHealth target = null;
            float closest = float.PositiveInfinity;
            foreach (var player in PlayerHealth.Instances)
            {
                if (player == null || !player.IsSpawned || !player.IsEnemyTargetable || DepotSafeZone.Contains(player.transform.position)) continue;
                float squared = (deliveryPosition - player.transform.position).sqrMagnitude;
                if (squared < closest) { closest = squared; target = player; }
            }
            if (target == null) return false;
            float minimum = Mathf.Max(10, settings.MinimumPlayerDistance);
            for (int i = 0; i < m_spawnPositionAttempts * 2; i++)
            {
                Vector2 circle = Random.insideUnitCircle.normalized * Random.Range(minimum, Mathf.Max(minimum, settings.MaximumPlayerDistance));
                Vector3 candidate = target.transform.position + new Vector3(circle.x, 0, circle.y);
                if (!NavMesh.SamplePosition(candidate, out var hit, 6f, DepotSafeZone.ThiefAreaMask) ||
                    DepotSafeZone.Contains(hit.position)) continue;
                bool safe = true;
                foreach (var player in PlayerHealth.Instances)
                    if (player != null && player.IsSpawned && (player.transform.position - hit.position).sqrMagnitude < minimum * minimum)
                    { safe = false; break; }
                if (!safe || !NavMesh.SamplePosition(target.transform.position, out var end, 6f, DepotSafeZone.ThiefAreaMask) ||
                    !NavMesh.CalculatePath(hit.position, end.position, DepotSafeZone.ThiefAreaMask, m_path) ||
                    m_path.status != NavMeshPathStatus.PathComplete) continue;
                Vector3 heading = Vector3.ProjectOnPlane(target.transform.position - hit.position, Vector3.up);
                rotation = Quaternion.LookRotation(heading.sqrMagnitude > .01f ? heading : Vector3.forward);
                // Clearance covers the saved chassis and standing crew, rather than a pedestrian capsule.
                if (Physics.CheckBox(hit.position + Vector3.up * 1.7f, new Vector3(1.15f, 1.35f, 2.9f),
                    rotation, ~0, QueryTriggerInteraction.Ignore)) continue;
                position = hit.position + Vector3.up * settings.Prefab.GetComponent<HoverboardRaider>().Board.Settings.HoverHeight;
                return true;
            }
            return false;
        }

        private void RemoveDeliveryRaidersServer(int id, bool preserveCapturedBoards = true)
        {
            if (!m_raiderDeliveries.Remove(id, out var runtime) || !IsServerStarted()) return;
            foreach (var crew in runtime.Occupants)
                if (crew != null && crew.IsSpawned) InstanceFinder.ServerManager.Despawn(crew);
            foreach (var board in runtime.Boards)
            {
                if (board == null || !board.IsSpawned) continue;
                if (preserveCapturedBoards && board.IsCaptured) m_capturedRaiderBoards.Add(board);
                else board.DespawnSquadServer();
            }
        }

        private void ClearRaidersServer()
        {
            m_finishedRaiderDeliveries.Clear();
            m_finishedRaiderDeliveries.AddRange(m_raiderDeliveries.Keys);
            foreach (int id in m_finishedRaiderDeliveries) RemoveDeliveryRaidersServer(id, preserveCapturedBoards: false);
            foreach (var board in m_capturedRaiderBoards)
                if (board != null && board.IsSpawned) board.DespawnSquadServer();
            m_capturedRaiderBoards.Clear();
            m_nextRaiderUpdate = 0;
        }
    }
}
