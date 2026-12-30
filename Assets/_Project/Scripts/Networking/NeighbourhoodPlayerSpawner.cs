using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using CouchGuys.UI;
using FishNet;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using FishNet.Broadcast;
using UnityEngine;
using UnityEngine.AI;
using System.Collections;
using System.Collections.Generic;

namespace CouchGuys.Networking
{
    public struct PlayerCharacterMessage : IBroadcast { public string CharacterId; public byte Colour; }

    /// <summary>
    /// Spawns each connected Player only after the authoritative neighbourhood exists,
    /// using the generated Starting Area spawn markers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NeighbourhoodPlayerSpawner : MonoBehaviour
    {
        [SerializeField] private NetworkObject m_playerPrefab;
        [SerializeField] private PlayerCharacterCatalog m_characterCatalog;
        [SerializeField] private bool m_addToDefaultScene = true;

        [Header("AI Teammates")]
        [SerializeField, Range(0, 3)] private int m_aiTeammateCount = 3;
        [SerializeField, Min(1f)] private float m_aiSpawnRadius = 3f;
        [SerializeField, Min(0.5f)] private float m_aiNavMeshSampleRadius = 4f;
        [Tooltip("Saved role prefabs available from the AI teammates debug tab. Matched by their role settings.")]
        [SerializeField] private NetworkObject[] m_debugTeammatePrefabs;

        private NetworkManager m_networkManager;
        [SerializeField] private NetworkObject m_trolleyTeammatePrefab;
        [SerializeField] private bool m_spawnTrolleyTeammate = true;
        private bool m_aiTeamSpawned;
        private readonly HashSet<int> m_pendingConnections = new HashSet<int>();
        private readonly HashSet<int> m_spawnedConnections = new HashSet<int>();
        private readonly Dictionary<int, byte> m_colourChoices = new();
        private readonly Dictionary<int, string> m_characterChoices = new();

        public NetworkObject PlayerPrefab => m_playerPrefab;

        private void Awake()
        {
            m_networkManager = GetComponentInParent<NetworkManager>();
            m_networkManager ??= InstanceFinder.NetworkManager;
            if (m_networkManager == null)
            {
                Debug.LogError("Neighbourhood Player Spawner could not find the FishNet NetworkManager.", this);
                return;
            }

            m_networkManager.SceneManager.OnClientLoadedStartScenes += OnClientLoadedStartScenes;
            m_networkManager.ServerManager.RegisterBroadcast<PlayerCharacterMessage>(OnPlayerCharacter);
            m_networkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
            m_networkManager.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
        }

        private void OnDestroy()
        {
            if (m_networkManager != null && m_networkManager.SceneManager != null)
            {
                m_networkManager.SceneManager.OnClientLoadedStartScenes -= OnClientLoadedStartScenes;
                m_networkManager.ServerManager.UnregisterBroadcast<PlayerCharacterMessage>(OnPlayerCharacter);
                m_networkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
                m_networkManager.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
            }
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                m_aiTeamSpawned = false;
                m_pendingConnections.Clear();
                m_spawnedConnections.Clear();
                m_characterChoices.Clear();
                m_colourChoices.Clear();
            }
        }

        private void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Stopped) return;
            m_pendingConnections.Remove(connection.ClientId);
            m_spawnedConnections.Remove(connection.ClientId);
            m_characterChoices.Remove(connection.ClientId);
            m_colourChoices.Remove(connection.ClientId);
        }

        private void OnPlayerCharacter(NetworkConnection connection, PlayerCharacterMessage message, Channel channel)
        {
            if (m_spawnedConnections.Contains(connection.ClientId) || m_characterCatalog == null || m_characterCatalog.Count == 0) return;
            var character = m_characterCatalog.Resolve(message.CharacterId);
            m_colourChoices[connection.ClientId] = (byte)RobotPalette.Validate(message.Colour);
            m_characterChoices[connection.ClientId] = character != null ? character.Id : string.Empty;
        }

        public void SetPlayerPrefab(NetworkObject playerPrefab)
        {
            m_playerPrefab = playerPrefab;
        }

        public void ResetForRetry()
        {
            StopAllCoroutines();
            m_pendingConnections.Clear();
            m_spawnedConnections.Clear();
            m_aiTeamSpawned = false;
        }

        public void SpawnForRetry(NetworkConnection connection) => OnClientLoadedStartScenes(connection, true);

        private void OnClientLoadedStartScenes(NetworkConnection connection, bool asServer)
        {
            if (!asServer)
            {
                if (m_characterCatalog != null && m_characterCatalog.Count > 0)
                    m_networkManager.ClientManager.Broadcast(new PlayerCharacterMessage
                    { CharacterId = m_characterCatalog[m_characterCatalog.SelectedIndex].Id, Colour = (byte)m_characterCatalog.SelectedColour });
                return;
            }

            int clientId = connection.ClientId;
            if (m_spawnedConnections.Contains(clientId) || !m_pendingConnections.Add(clientId)) return;
            StartCoroutine(SpawnPlayerWhenNeighbourhoodReady(connection));
        }

        private IEnumerator SpawnPlayerWhenNeighbourhoodReady(NetworkConnection connection)
        {
            if (m_playerPrefab == null)
            {
                Debug.LogError($"Player prefab is missing; connection {connection.ClientId} cannot spawn.", this);
                m_pendingConnections.Remove(connection.ClientId);
                yield break;
            }

            float sceneTimeoutAt = Time.realtimeSinceStartup + 600f;
            NeighbourhoodGenerator generator = FindGameplayGenerator();
            while (generator == null && connection.IsActive && Time.realtimeSinceStartup < sceneTimeoutAt)
            {
                yield return null;
                generator = FindGameplayGenerator();
            }

            if (generator == null)
            {
                m_pendingConnections.Remove(connection.ClientId);
                if (connection.IsActive)
                    Debug.LogError("The gameplay scene did not provide a NeighbourhoodGenerator before the scene-load timeout; Player spawning was stopped.", this);
                yield break;
            }

            var gameplayScene = generator.gameObject.scene;
            // Solo loads the scene directly in the shared host/client process.
            if (connection.IsActive && GameLaunchContext.Mode == GameLaunchMode.Solo && connection.IsLocalClient &&
                !connection.Scenes.Contains(gameplayScene))
            {
                m_networkManager.SceneManager.AddConnectionToScene(connection, gameplayScene);
            }

            // The initial connection callback can run while the client is still in
            // the lobby. Wait for FishNet's gameplay-scene acknowledgement before
            // spawning owned objects (owners can bypass observer conditions).
            while (connection.IsActive && !connection.Scenes.Contains(gameplayScene) &&
                   Time.realtimeSinceStartup < sceneTimeoutAt)
                yield return null;
            if (!connection.IsActive || !connection.Scenes.Contains(gameplayScene))
            {
                m_pendingConnections.Remove(connection.ClientId);
                if (connection.IsActive)
                    Debug.LogError($"Client {connection.ClientId} did not finish loading the gameplay scene.", this);
                yield break;
            }

            NeighbourhoodSeedSynchroniser seedSynchroniser =
                generator.GetComponent<NeighbourhoodSeedSynchroniser>();
            if (seedSynchroniser != null)
            {
                seedSynchroniser.EnsureAuthoritativeGeneration();
            }
            else
            {
                // Give the generator's normal Start method the first opportunity to run.
                yield return null;
                if (!generator.HasGeneratedNeighbourhood && !generator.IsGenerating)
                {
                    if (GameLaunchContext.UseLoadingFlow)
                    {
                        int seed = GameLaunchContext.AuthoritativeSeed != 0
                            ? GameLaunchContext.AuthoritativeSeed
                            : generator.SelectSeed();
                        generator.GenerateAsync(seed);
                    }
                    else
                    {
                        generator.Generate();
                    }
                }
            }

            // Scenes without the optional network synchroniser still generate from the
            // launch-context seed. This is the current Solo scene setup and also serves
            // as a deterministic Steam-lobby fallback.
            float timeoutAt = Time.realtimeSinceStartup + 120f;
            while (!generator.HasGeneratedNeighbourhood && connection.IsActive && Time.realtimeSinceStartup < timeoutAt)
                yield return null;
            if (!generator.HasGeneratedNeighbourhood)
            {
                m_pendingConnections.Remove(connection.ClientId);
                if (connection.IsActive)
                    Debug.LogError("The host neighbourhood did not become ready within 120 seconds; Player spawning was stopped.", this);
                yield break;
            }

            Transform spawnPoint = SelectSpawnPoint(generator.GeneratedStartingArea, connection.ClientId);
            if (spawnPoint == null)
            {
                Debug.LogError("The generated Starting Area has no valid PlayerSpawnPoint; Player spawning was stopped.", this);
                m_pendingConnections.Remove(connection.ClientId);
                yield break;
            }

            // The client's scene acknowledgement can arrive just before its character broadcast.
            float selectionTimeout = Time.realtimeSinceStartup + 5f;
            while (m_characterCatalog != null && !m_characterChoices.ContainsKey(connection.ClientId) &&
                   connection.IsActive && Time.realtimeSinceStartup < selectionTimeout) yield return null;
            if (!connection.IsActive) { m_pendingConnections.Remove(connection.ClientId); yield break; }
            string selectedCharacter = m_characterChoices.TryGetValue(connection.ClientId, out var choice)
                ? choice : string.Empty;
            NetworkObject player = m_networkManager.GetPooledInstantiated(
                m_playerPrefab,
                spawnPoint.position,
                spawnPoint.rotation,
                true);
            if (player.TryGetComponent(out PlayerCharacterAppearance appearance))
                appearance.PrepareForSpawn(selectedCharacter, m_colourChoices.TryGetValue(connection.ClientId, out var colour) ? colour : (byte)0);
            m_networkManager.ServerManager.Spawn(player, connection);
            m_pendingConnections.Remove(connection.ClientId);
            m_spawnedConnections.Add(connection.ClientId);

            if (m_addToDefaultScene)
            {
                m_networkManager.SceneManager.AddOwnerToDefaultScene(player);
            }

            SpawnAiTeammatesServer(player, generator);
        }

        private static NeighbourhoodGenerator FindGameplayGenerator()
        {
            foreach (NeighbourhoodGenerator generator in
                     FindObjectsByType<NeighbourhoodGenerator>(FindObjectsSortMode.None))
            {
                if (generator.gameObject.scene.name == "SampleScene") return generator;
            }
            return null;
        }

        private void SpawnAiTeammatesServer(
            NetworkObject leaderObject,
            NeighbourhoodGenerator generator)
        {
            if (m_aiTeamSpawned || (m_aiTeammateCount <= 0 && (!m_spawnTrolleyTeammate || m_trolleyTeammatePrefab == null)) || leaderObject == null ||
                generator == null || !generator.IsGenerationReady || !generator.IsNavMeshReady ||
                !leaderObject.TryGetComponent(out PlayerHealth leaderHealth) ||
                !leaderObject.TryGetComponent(out PlayerCouchCarrier leaderCarrier))
            {
                return;
            }

            // Set this before spawning so connection callbacks cannot create a second team.
            m_aiTeamSpawned = true;
            int regularCount = Mathf.Clamp(m_aiTeammateCount, 0, 3);
            int count = regularCount + (m_spawnTrolleyTeammate && m_trolleyTeammatePrefab != null ? 1 : 0);
            for (int index = 0; index < count; index++)
            {
                if (!TryFindAiSpawnPosition(leaderObject.transform, index, count, out Vector3 position))
                {
                    Debug.LogError($"No NavMesh position was found for AI teammate {index + 1}.", this);
                    continue;
                }

                NetworkObject bot = Instantiate(
                    index >= regularCount ? m_trolleyTeammatePrefab : m_playerPrefab,
                    position,
                    leaderObject.transform.rotation);
                if (!bot.TryGetComponent(out DebugCouchBotController controller))
                {
                    Debug.LogError("The Player prefab is missing DebugCouchBotController.", bot);
                    Destroy(bot.gameObject);
                    continue;
                }

                controller.Initialise(leaderCarrier.DebugBotSettings, index, leaderHealth);
                m_networkManager.ServerManager.Spawn(bot);
            }
        }

        public NetworkObject GetDebugTeammatePrefab(AITeammateRole role)
        {
            if (m_debugTeammatePrefabs == null) return null;
            foreach (var prefab in m_debugTeammatePrefabs)
                if (prefab != null && prefab.TryGetComponent(out DebugCouchBotController controller) &&
                    controller.RoleSettings != null && controller.RoleSettings.Role == role)
                    return prefab;
            return null;
        }

        public bool TrySpawnDebugTeammateServer(NetworkPlayerOwnership requester, AITeammateRole role)
        {
            using var performanceScope = PerformanceWorkload.Measure(PerformanceWorkload.SystemId.TeammateSpawn, Time.frameCount);
            GamePerformanceRecorder.RecordEvent("teammate_spawn_requested", "Role: " + role);
            if (m_networkManager == null || !m_networkManager.IsServerStarted || requester == null ||
                requester.NetworkManager != m_networkManager || !requester.IsSpawned ||
                !requester.Owner.IsValid || !requester.CanUseDebugFeatures || GameplaySessionController.IsServerGameOver ||
                !requester.TryGetComponent(out PlayerHealth leader) || !leader.IsAlive) return false;
            var prefab = GetDebugTeammatePrefab(role);
            if (prefab == null || !prefab.TryGetComponent(out CharacterController capsule)) return false;

            // Sample grounded, unoccupied positions rather than overlapping the player or another bot.
            Vector3 position = default;
            bool found = false;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Vector3 candidate = requester.transform.position +
                    Quaternion.Euler(0f, attempt * 45f, 0f) * requester.transform.forward *
                    (m_aiSpawnRadius + attempt / 8 * capsule.radius * 3f);
                if (!NavMesh.SamplePosition(candidate, out var hit, m_aiNavMeshSampleRadius, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y - requester.transform.position.y) > 2f) continue;
                Vector3 centre = hit.position + prefab.transform.rotation * capsule.center;
                float radius = capsule.radius;
                float halfSegment = Mathf.Max(0f, capsule.height * 0.5f - radius);
                if (Physics.CheckCapsule(centre - Vector3.up * halfSegment + Vector3.up * 0.1f,
                        centre + Vector3.up * halfSegment, radius * 0.9f,
                        Physics.AllLayers, QueryTriggerInteraction.Ignore)) continue;
                position = hit.position;
                found = true;
                break;
            }
            if (!found) return false;

            int botIndex = 0;
            foreach (var health in PlayerHealth.Instances)
                if (health != null && health.IsSpawned && health.IsAiTeammate)
                    botIndex = Mathf.Max(botIndex, health.AiTeammateIndex + 1);
            var bot = Instantiate(prefab, position, requester.transform.rotation);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(bot.gameObject, requester.gameObject.scene);
            var controller = bot.GetComponent<DebugCouchBotController>();
            controller.Initialise(bot.GetComponent<PlayerCouchCarrier>().DebugBotSettings, botIndex, leader);
            m_networkManager.ServerManager.Spawn(bot);
            return true;
        }

        private bool TryFindAiSpawnPosition(
            Transform leader,
            int index,
            int count,
            out Vector3 position)
        {
            float angleStep = 360f / Mathf.Max(1, count);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float angle = angleStep * index + attempt * 45f;
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) *
                                 (Vector3.back * m_aiSpawnRadius);
                Vector3 candidate = leader.position + offset;
                if (NavMesh.SamplePosition(
                        candidate,
                        out NavMeshHit hit,
                        m_aiNavMeshSampleRadius,
                        NavMesh.AllAreas))
                {
                    position = hit.position;
                    return true;
                }
            }

            if (NavMesh.SamplePosition(
                    leader.position,
                    out NavMeshHit fallback,
                    m_aiNavMeshSampleRadius * 2f,
                    NavMesh.AllAreas))
            {
                position = fallback.position;
                return true;
            }

            position = default;
            return false;
        }

        /// <summary>Returns the stable depot spawn assigned to a network client.</summary>
        public static Transform SelectSpawnPoint(StartingArea startingArea, int clientId)
        {
            if (startingArea == null || startingArea.PlayerSpawnPoints == null ||
                startingArea.PlayerSpawnPoints.Length == 0)
            {
                return null;
            }

            Transform[] spawnPoints = startingArea.PlayerSpawnPoints;
            int firstIndex = Mathf.Abs(clientId) % spawnPoints.Length;
            for (int offset = 0; offset < spawnPoints.Length; offset++)
            {
                Transform spawnPoint = spawnPoints[(firstIndex + offset) % spawnPoints.Length];
                if (spawnPoint != null)
                {
                    return spawnPoint;
                }
            }

            return null;
        }
    }
}
