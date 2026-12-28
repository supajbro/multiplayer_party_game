using System.Collections.Generic;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Networking;
using FishNet.Object;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CouchGuys.Player
{
    /// <summary>Server-only, all-or-nothing squad placement.</summary>
    public static class WheelieSquadSpawner
    {
        public static bool TrySpawnServer(NetworkPlayerOwnership owner, WheelieSettings settings, Vector3? rewardPosition = null)
        {
            if (owner == null || !owner.IsServerInitialized || !owner.IsSpawned || settings == null ||
                settings.Prefab == null || !settings.TrySelectWeapon(0f, out _)) return false;
            if (!settings.Prefab.TryGetComponent(out WheelieController controller) || controller.Settings != settings) return false;
            var leader = owner.GetComponent<PlayerHealth>();
            if (leader == null) return false;
            int count = rewardPosition.HasValue ? 1 : settings.SquadSize;
            var positions = new List<Vector3>(count);
            bool foundPositions = rewardPosition.HasValue
                ? TryFindPositions(rewardPosition.Value, settings, positions, true)
                : TryFindPositions(leader.transform.position, settings, positions);
            if (!foundPositions)
            {
                Debug.LogWarning("Wheelie squad: no room for the requested robots at the spawn location.", owner);
                return false;
            }

            var spawned = new List<NetworkObject>(count);
            int squad = WheelieController.NextSquadId();
            try
            {
                for (int i = 0; i < count; i++)
                {
                    settings.TrySelectWeapon(Random.value, out PlayerWeaponType weapon);
                    NetworkObject instance = Object.Instantiate(settings.Prefab, positions[i], owner.transform.rotation);
                    spawned.Add(instance);
                    SceneManager.MoveGameObjectToScene(instance.gameObject, owner.gameObject.scene);
                    instance.GetComponent<WheelieController>().Initialise(leader.NetworkObject, squad, i, weapon, rewardPosition.HasValue);
                }

                foreach (NetworkObject member in spawned) owner.ServerManager.Spawn(member);
                return true;
            }
            catch (System.Exception exception)
            {
                foreach (NetworkObject member in spawned)
                    if (member != null)
                    {
                        if (member.IsSpawned) owner.ServerManager.Despawn(member);
                        else Object.Destroy(member.gameObject);
                    }
                Debug.LogException(exception, owner);
                return false;
            }
        }

        internal static bool TryFindPositions(Vector3 centre, WheelieSettings settings, List<Vector3> result,
            bool courier = false)
        {
            result.Clear();
            int count = courier ? 1 : settings.SquadSize;
            if (!NavMesh.SamplePosition(centre, out NavMeshHit anchorHit, settings.SpawnSearchRadius, NavMesh.AllAreas)) return false;
            Vector3 anchor = anchorHit.position;
            var path = new NavMeshPath();
            float separation = Mathf.Max(settings.SquadMemberSpacing, settings.AgentRadius * 2f + settings.GroundClearance);
            float phase = Random.value * Mathf.PI * 2f;
            for (int attempt = 0; attempt < settings.SpawnPositionAttempts && result.Count < count; attempt++)
            {
                float angle = phase + attempt * 2.39996323f; // evenly spread golden-angle candidates
                float radius = Mathf.Lerp(settings.SpawnRadius, settings.SpawnSearchRadius,
                    (float)attempt / Mathf.Max(1, settings.SpawnPositionAttempts - 1));
                Vector3 candidate = anchor + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, settings.NavigationSampleRadius, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y - anchor.y) > settings.MaximumNavigationHeightDifference ||
                    Vector3.Distance(hit.position, anchor) > settings.SpawnSearchRadius ||
                    !HasClearance(hit.position, settings) ||
                    !NavMesh.CalculatePath(anchor, hit.position, NavMesh.AllAreas, path) ||
                    path.status != NavMeshPathStatus.PathComplete) continue;
                candidate = hit.position;
                bool overlaps = false;
                foreach (Vector3 other in result)
                    overlaps |= Vector3.Distance(other, candidate) < separation;
                if (!overlaps) result.Add(candidate);
            }
            if (result.Count == count) return true;
            result.Clear();
            return false;
        }

        internal static bool HasClearance(Vector3 position, WheelieSettings settings)
        {
            GetCapsule(position, settings, settings.GroundClearance, out Vector3 bottom, out Vector3 top);
            return !Physics.CheckCapsule(bottom, top, settings.AgentRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        internal static void GetCapsule(Vector3 feet, WheelieSettings settings, float clearance, out Vector3 bottom, out Vector3 top)
        {
            float bottomHeight = settings.AgentRadius + clearance;
            bottom = feet + Vector3.up * bottomHeight;
            top = feet + Vector3.up * Mathf.Max(bottomHeight, settings.AgentHeight - settings.AgentRadius);
        }
    }
}
