using System.Collections.Generic;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Player;
using FishNet;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        [Header("Baseball bat robot encounter")]
        [Tooltip("Defaults to Resources/BaseballBatRobotSettings. One region-wide roll per interval in gameplay Suburbs only.")]
        [SerializeField] private BaseballBatRobotSettings m_baseballBatRobotSettings;
        private readonly List<BaseballBatRobot> m_baseballBatRobots = new();
        private readonly List<PlayerHealth> m_batRobotCandidates = new();
        private float m_nextBatRobotRoll = float.PositiveInfinity;
        private PlayerHealth m_pendingBatRobotTarget;
        public IReadOnlyList<BaseballBatRobot> SpawnedBaseballBatRobots => m_baseballBatRobots;

        private void Update() => TickBaseballBatRobots(Time.time);
        private void OnDisable() => ClearBaseballBatRobots();
        private void TickBaseballBatRobots(float now)
        {
            if (!Application.isPlaying || FishNet.Managing.NetworkManager.Instances.Count == 0 ||
                !InstanceFinder.IsServerStarted || !IsGenerationReady || !IsNavMeshReady ||
                CurrentRegionId != "suburbs" || GetComponent<CouchGuys.UI.MainMenuEnvironment>() != null)
            { m_nextBatRobotRoll = float.PositiveInfinity; m_pendingBatRobotTarget = null; return; }
            m_baseballBatRobotSettings ??= Resources.Load<BaseballBatRobotSettings>(BaseballBatRobotSettings.ResourcesPath);
            var settings = m_baseballBatRobotSettings;
            if (settings == null || settings.Prefab == null) return;
            m_baseballBatRobots.RemoveAll(r => r == null || !r.IsSpawned);
            // Count corpses until they despawn as well: never have two spawned robots.
            if (m_baseballBatRobots.Count > 0) { m_pendingBatRobotTarget = null; return; }
            if (m_pendingBatRobotTarget != null)
            {
                if (!m_pendingBatRobotTarget.IsServerInitialized || !m_pendingBatRobotTarget.IsEnemyTargetable ||
                    m_pendingBatRobotTarget.gameObject.scene != gameObject.scene)
                { m_pendingBatRobotTarget = null; m_nextBatRobotRoll = now + settings.RollInterval; return; }
                TrySpawnPendingBatRobot(settings,now);
                return;
            }
            if (float.IsPositiveInfinity(m_nextBatRobotRoll)) { m_nextBatRobotRoll = now + settings.RollInterval; return; }
            if (now < m_nextBatRobotRoll) return;
            // One roll, no catch-up bursts after loading, pause, or a slow frame.
            m_nextBatRobotRoll = now + settings.RollInterval;
            if (!settings.ShouldSpawn(Random.value)) return;
            m_batRobotCandidates.Clear();
            foreach (var player in PlayerHealth.Instances)
                if (player.IsServerInitialized && player.IsEnemyTargetable && player.gameObject.scene == gameObject.scene)
                    m_batRobotCandidates.Add(player);
            if (m_batRobotCandidates.Count == 0) return;
            m_pendingBatRobotTarget = m_batRobotCandidates[Random.Range(0,m_batRobotCandidates.Count)];
            TrySpawnPendingBatRobot(settings,now);
        }
        private void TrySpawnPendingBatRobot(BaseballBatRobotSettings settings, float now)
        {
            var target = m_pendingBatRobotTarget;
            // Finite work per frame, unlimited total retries for this successful roll.
            if (!TryBatRobotSpawnPosition(target,settings,out var position)) return;
            Vector3 heading = Vector3.ProjectOnPlane(BaseballBatRobot.ResolveTargetBody(target).transform.position-position,Vector3.up);
            var robot = Instantiate(settings.Prefab,position,Quaternion.LookRotation(heading.normalized));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(robot.gameObject,gameObject.scene);
            robot.ConfigureServer(settings,target);
            InstanceFinder.ServerManager.Spawn(robot.gameObject);
            m_baseballBatRobots.Add(robot);
            m_pendingBatRobotTarget = null;
            m_nextBatRobotRoll = now + settings.RollInterval;
        }
        private bool TryBatRobotSpawnPosition(PlayerHealth target, BaseballBatRobotSettings settings, out Vector3 position)
        {
            position = default;
            Vector3 goal = BaseballBatRobot.ResolveTargetBody(target).transform.position;
            Rect playable = CalculatePlayableLocalBounds();
            var agent = settings.Prefab.GetComponent<NavMeshAgent>();
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask & DepotSafeZone.ThiefAreaMask };
            if (!NavMesh.SamplePosition(goal,out var targetNav,8f,filter)) return false;
            Physics.SyncTransforms();
            for (int i=0;i<settings.SpawnAttemptsPerFrame;i++)
            {
                float angle = Random.value * Mathf.PI * 2;
                float distance = Random.Range(settings.SpawnDistance.x,settings.SpawnDistance.y);
                Vector3 point = goal + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*distance;
                if (!TrySampleGeneratedTerrain(point,out var ground)) continue;
                point.y = ground.point.y;
                if (!NavMesh.SamplePosition(point,out var nav,3f,filter) || Mathf.Abs(nav.position.y-point.y) > .5f) continue;
                Vector3 local = WorldToMapLocal(nav.position);
                float inset = agent.radius + .5f;
                float actualDistance = Vector3.ProjectOnPlane(nav.position-goal,Vector3.up).magnitude;
                if (local.x < playable.xMin+inset || local.x > playable.xMax-inset || local.z < playable.yMin+inset ||
                    local.z > playable.yMax-inset || actualDistance < settings.SpawnDistance.x || actualDistance > settings.SpawnDistance.y ||
                    DepotSafeZone.ContainsExpanded(nav.position, agent.radius)) continue;
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(nav.position,targetNav.position,filter,path) || path.status != NavMeshPathStatus.PathComplete) continue;
                if (Physics.CheckCapsule(nav.position+Vector3.up*(agent.radius+.06f),
                    nav.position+Vector3.up*(agent.height-agent.radius),agent.radius,~0,QueryTriggerInteraction.Ignore)) continue;
                position = nav.position; return true;
            }
            return false;
        }
        private void ClearBaseballBatRobots()
        {
            foreach (var robot in m_baseballBatRobots)
                if (robot != null && robot.IsSpawned && robot.IsServerInitialized)
                    robot.NetworkManager.ServerManager.Despawn(robot.NetworkObject);
            m_baseballBatRobots.Clear();
            m_pendingBatRobotTarget = null;
            m_nextBatRobotRoll = float.PositiveInfinity;
        }
    }
}
