using System;
using System.Collections.Generic;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.UI;
using CouchGuys.CameraSystem;
using CouchGuys.Feedback;
using CouchGuys.Input;
using CouchGuys.Player;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.Networking
{
    /// <summary>
    /// Enables input and the gameplay camera only for the client which owns this player.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class NetworkPlayerOwnership : NetworkBehaviour
    {
        public static event Action<NetworkPlayerOwnership> ServerPlayerStarted;
        public static event Action<NetworkPlayerOwnership> ServerPlayerStopped;
        public static NetworkPlayerOwnership LocalPlayer { get; private set; }

        // Identity belongs to this owned network object, never to a lobby index or object name.
        // SyncVar state is included when a late observer receives the player spawn.
        private readonly SyncVar<string> m_displayName = new(string.Empty);
        public string DisplayName => m_displayName.Value;
        // Keep iteration unrestricted in the Editor and Development Builds.
        // Release access follows this player's replicated name on both client and server.
        public bool CanUseDebugFeatures
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return string.Equals(DisplayName, "supajbro", StringComparison.OrdinalIgnoreCase);
#endif
            }
        }
        public Color IdentityColour => TryGetComponent(out PlayerCharacterAppearance appearance)
            ? appearance.Colour.Tint() : m_colourPalette.GetColour(OwnerId);

        private static readonly List<NetworkPlayerOwnership> s_clientPlayers = new(8);
        public static IReadOnlyList<NetworkPlayerOwnership> ClientPlayers => s_clientPlayers;
        [Header("Local-only Components")]
        [SerializeField] private PlayerInputReader m_input;
        [SerializeField] private ThirdPersonPlayerController m_playerController;
        [SerializeField] private ThirdPersonCameraController m_cameraController;
        [SerializeField] private Camera m_playerCamera;
        public Camera PlayerCamera => m_playerCamera;

        [Header("Temporary Player Identification")]
        [SerializeField] private Renderer m_playerRenderer;
        [SerializeField] private ColourPalette m_colourPalette = new ColourPalette();

        private static readonly int BaseColourProperty = Shader.PropertyToID("_BaseColor");
        private static readonly int ColourProperty = Shader.PropertyToID("_Color");
        private static readonly int EmissionColourProperty = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock m_propertyBlock;
        private Renderer[] m_playerRenderers;
        private Transform m_cameraRig;
        private Transform m_cameraRigOriginalParent;
        private Vector3 m_cameraRigOriginalLocalPosition;
        private Quaternion m_cameraRigOriginalLocalRotation;
        private Vector3 m_cameraRigOriginalLocalScale;
        private bool m_cameraRigDetached;

        [System.Serializable]
        private sealed class ColourPalette
        {
            [SerializeField] private Color[] m_colours =
            {
                new Color(0.13f, 0.55f, 1f),
                new Color(1f, 0.25f, 0.20f),
                new Color(0.20f, 0.85f, 0.35f),
                new Color(1f, 0.72f, 0.12f)
            };

            public Color GetColour(int playerIndex)
            {
                return m_colours != null && m_colours.Length > 0
                    ? m_colours[Mathf.Abs(playerIndex) % m_colours.Length]
                    : Color.white;
            }
        }

        private void Awake()
        {
            ResolveReferences();
            CacheCameraRigHierarchy();
            SetLocalControl(false);
            if (GetComponent<PlayerDebugMenu>() == null) gameObject.AddComponent<PlayerDebugMenu>();
        }

        private float m_nextDebugActionTime;
        [SerializeField] private WheelieSettings m_wheelieSettings;

        [ServerRpc]
        public void DebugSetPlayerModelServerRpc(int index)
        {
            if (!CanUseDebugFeatures || GameplaySessionController.IsServerGameOver ||
                Time.unscaledTime < m_nextDebugActionTime) return;
            if (TryGetComponent(out PlayerCharacterAppearance appearance) && appearance.TrySetDebugModelServer(index))
                m_nextDebugActionTime = Time.unscaledTime + 0.25f;
        }

        // Ownership is required by FishNet: each client can request actions only for its own player.
        [ServerRpc]
        public void DebugSpawnServerRpc(int spawnIndex)
        {
            if (!CanUseDebugFeatures) return;
            if (GameplaySessionController.IsServerGameOver || Time.unscaledTime < m_nextDebugActionTime) return;
            m_nextDebugActionTime = Time.unscaledTime + 0.25f;
            if (spawnIndex == 8)
            {
                WheelieSquadSpawner.TrySpawnServer(this, m_wheelieSettings);
                return;
            }
            bool hoverboard = spawnIndex == 7;
            bool policeCar = spawnIndex == 12;
            bool vehicle = spawnIndex == 3 || hoverboard || policeCar;
            if (spawnIndex < 0 || spawnIndex > 14) return;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 position = transform.position + forward * (vehicle ? 8f : 2f);
            if (spawnIndex == 14)
            {
                if (Physics.Raycast(position + Vector3.up, Vector3.down, out var floor, 50f, ~0, QueryTriggerInteraction.Ignore))
                    position = floor.point;
                CouchGuys.Gameplay.Weapons.WeaponPickup.SpawnServer(
                    CouchGuys.Gameplay.Weapons.PlayerWeaponType.Grillnade, position + Vector3.up * .45f,
                    Quaternion.LookRotation(forward), Vector3.zero, scene: gameObject.scene);
                return;
            }
            if (spawnIndex == 13)
            {
                // Sample the player's floor even inside the depot under its roof.
                if (!UnityEngine.AI.NavMesh.SamplePosition(position, out var ground, 2f, UnityEngine.AI.NavMesh.AllAreas))
                    return;
                var registry = NetworkManager.SpawnablePrefabs;
                if (registry == null) return;
                for (int i = 0; i < registry.GetObjectCount(); i++)
                {
                    var reward = registry.GetObject(true, i);
                    if (reward == null || !reward.TryGetComponent<WheelieSquadReward>(out _)) continue;
                    var cube = Instantiate(reward, ground.position + Vector3.up, Quaternion.LookRotation(forward));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cube.gameObject, gameObject.scene);
                    ServerManager.Spawn(cube);
                    return;
                }
                Debug.LogWarning("Floating Wheelie Head is missing from the network spawnable prefabs.");
                return;
            }
            // Ground the spawn rather than inheriting the player's altitude while jumping.
            if (Physics.Raycast(position + Vector3.up * 10f, Vector3.down, out RaycastHit hit,
                    50f, ~0, QueryTriggerInteraction.Ignore)) position = hit.point;
            Quaternion rotation = Quaternion.LookRotation(forward);
            if (policeCar)
            {
                var policy = Resources.Load<PoliceSettings>("Traffic/PoliceSettings");
                if (policy == null || policy.Car == null || policy.Driving == null) return;
                TrafficVehicleController.SpawnPlayerPatrolServer(ServerManager, policy, position, rotation);
                return;
            }
            if (!vehicle)
            {
                CouchGuys.Gameplay.Weapons.WeaponPickup.SpawnServer(
                    spawnIndex == 11 ? CouchGuys.Gameplay.Weapons.PlayerWeaponType.GnomeRailgun :
                    spawnIndex == 10 ? CouchGuys.Gameplay.Weapons.PlayerWeaponType.BalloonGun :
                    spawnIndex == 9 ? CouchGuys.Gameplay.Weapons.PlayerWeaponType.Jetpack :
                    spawnIndex == 6 ? CouchGuys.Gameplay.Weapons.PlayerWeaponType.BaseballBat :
                    spawnIndex == 5 ? CouchGuys.Gameplay.Weapons.PlayerWeaponType.RocketLauncher :
                    spawnIndex == 4 ? CouchGuys.Gameplay.Weapons.PlayerWeaponType.GrappleGun :
                        (CouchGuys.Gameplay.Weapons.PlayerWeaponType)spawnIndex,
                    position + Vector3.up * 0.5f, rotation, Vector3.zero);
                return;
            }

            string prefabName = hoverboard ? "ArmedMagneticHoverboard" : "Truck";
            var prefabs = NetworkManager.SpawnablePrefabs;
            if (prefabs == null) return;
            for (int index = 0; index < prefabs.GetObjectCount(); index++)
            {
                NetworkObject prefab = prefabs.GetObject(true, index);
                if (prefab == null || prefab.name != prefabName) continue;
                var board = prefab.GetComponent<CouchGuys.Gameplay.Vehicles.MagneticHoverboardController>();
                if (hoverboard ? board == null || board.Settings == null :
                    prefab.GetComponent<CouchGuys.Gameplay.Vehicles.TruckController>() == null) continue;
                float groundOffset = hoverboard ? board.Settings.HoverHeight : .3f;
                NetworkObject spawned = Instantiate(prefab, position + Vector3.up * groundOffset, rotation);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(spawned.gameObject, gameObject.scene);
                ServerManager.Spawn(spawned);
                return;
            }
            Debug.LogWarning($"Debug spawn: {prefabName} is missing from the network spawnable prefabs.");
        }

        [ServerRpc]
        public void DebugSpawnTeammateServerRpc(AITeammateRole role)
        {
            if (!CanUseDebugFeatures || GameplaySessionController.IsServerGameOver ||
                Time.unscaledTime < m_nextDebugActionTime) return;
            m_nextDebugActionTime = Time.unscaledTime + 0.25f;
            var spawner = NetworkManager.GetComponentInChildren<NeighbourhoodPlayerSpawner>(true);
            if (spawner == null || !spawner.TrySpawnDebugTeammateServer(this, role))
                Debug.LogWarning($"Debug spawn: could not spawn {role} teammate near the player.", this);
        }

        [ServerRpc]
        public void DebugAddCurrencyServerRpc(int amount)
        {
            if (!CanUseDebugFeatures) return;
            if (GameplaySessionController.IsServerGameOver || amount < 1 || amount > 100000 ||
                Time.unscaledTime < m_nextDebugActionTime) return;
            m_nextDebugActionTime = Time.unscaledTime + 0.25f;
            FindFirstObjectByType<CouchGuys.Gameplay.Delivery.DeliveryManager>()?.AddTestCurrencyServer(amount);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            NetworkManager.SceneManager.OnLoadStart += MoveDetachedCamera;
            SetCameraRigDetached(IsOwner);
            SetLocalControl(IsOwner);
            ApplyIdentityColour();
            if (!s_clientPlayers.Contains(this)) s_clientPlayers.Add(this);
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            m_spawnViewReceivedAt = float.NegativeInfinity;
            m_spawnViewPlanes = null;
            ServerPlayerStarted?.Invoke(this);
        }

        public override void OnStopServer()
        {
            ServerPlayerStopped?.Invoke(this);
            base.OnStopServer();
        }

        public override void OnOwnershipClient(NetworkConnection previousOwner)
        {
            base.OnOwnershipClient(previousOwner);
            ResetVoice();
            m_received = false;
            SetCameraRigDetached(IsOwner);
            SetLocalControl(IsOwner);
            ApplyIdentityColour();
            PublishLocalDisplayName();
        }

        public override void OnOwnershipServer(NetworkConnection previousOwner)
        {
            base.OnOwnershipServer(previousOwner);
            m_spawnViewReceivedAt = float.NegativeInfinity;
            m_spawnViewPlanes = null;
        }

        private void PublishLocalDisplayName()
        {
            if (!IsOwner) return;
            string displayName = SteamClientBootstrap.IsInitialised
                ? SteamFriends.GetPersonaName()
                : $"Player {OwnerId + 1}";
            SetDisplayNameServerRpc(displayName);
        }

        [ServerRpc]
        private void SetDisplayNameServerRpc(string displayName)
        {
            // FishNet requires ownership for this RPC. Bound presentation data once at entry;
            // rich text is disabled on the view so Steam names cannot inject formatting.
            if (string.IsNullOrWhiteSpace(displayName)) return;
            displayName = displayName.Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ').Trim();
            if (displayName.Length > 128)
            {
                int length = char.IsHighSurrogate(displayName[127]) ? 127 : 128;
                displayName = displayName.Substring(0, length);
            }
            m_displayName.Value = displayName;
        }

        public override void OnStopClient()
        {
            ResetVoice();
            m_received = false;
            NetworkManager.SceneManager.OnLoadStart -= MoveDetachedCamera;
            s_clientPlayers.Remove(this);
            SetLocalControl(false);
            SetCameraRigDetached(false);
            base.OnStopClient();
        }

        private void OnDestroy()
        {
            PersistentAudioListener.Release(this);
            s_clientPlayers.Remove(this);
            if (LocalPlayer == this) LocalPlayer = null;
            // A detached camera is no longer a child of the network Player, so it must be
            // explicitly cleaned up if the Player is destroyed without OnStopClient.
            if (m_cameraRigDetached && m_cameraRig != null)
            {
                Destroy(m_cameraRig.gameObject);
            }
        }

        private void LateUpdate() => ReportSpawnView();

        private void ResolveReferences()
        {
            m_input ??= GetComponent<PlayerInputReader>();
            m_playerController ??= GetComponent<ThirdPersonPlayerController>();
            m_cameraController ??= GetComponentInChildren<ThirdPersonCameraController>(true);
            m_playerCamera ??= GetComponentInChildren<Camera>(true);
            m_playerRenderer ??= GetComponentInChildren<Renderer>(true);
            m_playerRenderers = GetComponentsInChildren<Renderer>(true);
        }

        private void CacheCameraRigHierarchy()
        {
            if (m_cameraController == null)
            {
                return;
            }

            m_cameraRig = m_cameraController.transform;
            m_cameraRigOriginalParent = m_cameraRig.parent;
            m_cameraRigOriginalLocalPosition = m_cameraRig.localPosition;
            m_cameraRigOriginalLocalRotation = m_cameraRig.localRotation;
            m_cameraRigOriginalLocalScale = m_cameraRig.localScale;
        }

        private void MoveDetachedCamera(FishNet.Managing.Scened.SceneLoadStartEventArgs args)
        {
            if (!m_cameraRigDetached || m_cameraRig == null) return;
            // FishNet has already moved travelling players into its temporary scene.
            // Include the detached local camera in that same transfer before unload.
            var transit = NetworkManager.SceneManager.GetSceneProcessor().GetMovedObjectsScene();
            if (gameObject.scene == transit && m_cameraRig.gameObject.scene != transit)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(m_cameraRig.gameObject, transit);
        }

        private void SetCameraRigDetached(bool shouldDetach)
        {
            // FishNet invokes OnStopClient from NetworkObject.OnDestroy as well as
            // pooled despawns. Never reparent into a player already being destroyed;
            // our OnDestroy removes the detached rig. Pooled players still restore it.
            if (NetworkObject != null && NetworkObject.IsDestroying)
            {
                return;
            }

            if (m_cameraRig == null || shouldDetach == m_cameraRigDetached)
            {
                return;
            }

            if (shouldDetach)
            {
                // The player root rotates to face the camera or an interaction target.
                // Keeping the camera underneath that root makes it inherit the rotation
                // before its LateUpdate can run, producing a visible correction on every turn.
                m_cameraRig.SetParent(null, true);
                m_cameraRigDetached = true;
                return;
            }

            m_cameraRig.SetParent(m_cameraRigOriginalParent, false);
            m_cameraRig.localPosition = m_cameraRigOriginalLocalPosition;
            m_cameraRig.localRotation = m_cameraRigOriginalLocalRotation;
            m_cameraRig.localScale = m_cameraRigOriginalLocalScale;
            m_cameraRigDetached = false;
        }

        private void SetLocalControl(bool isLocalOwner)
        {
            if (isLocalOwner) LocalPlayer = this;
            else if (LocalPlayer == this) LocalPlayer = null;
            if (m_input != null)
            {
                m_input.enabled = isLocalOwner;
            }

            if (m_playerController != null)
            {
                m_playerController.enabled = isLocalOwner;
            }

            if (m_cameraController != null)
            {
                m_cameraController.enabled = isLocalOwner;
            }

            if (m_playerCamera != null)
            {
                m_playerCamera.enabled = isLocalOwner;
                if (isLocalOwner)
                {
                    m_playerCamera.tag = "MainCamera";
                }
            }

            if (isLocalOwner && m_playerCamera != null)
                PersistentAudioListener.Claim(this, m_playerCamera.transform);
            else
                PersistentAudioListener.Release(this);
        }

        private void OnDisable()
        {
            ResetVoice();
            PersistentAudioListener.Release(this);
        }

        private void OnEnable()
        {
            if (IsClientInitialized && IsOwner && m_playerCamera != null)
                PersistentAudioListener.Claim(this, m_playerCamera.transform);
        }

        private void ApplyIdentityColour()
        {
            PlayerHealth health = GetComponent<PlayerHealth>();
            if ((health == null || !health.IsAiTeammate) && TryGetComponent(out PlayerCharacterAppearance appearance))
            {
                appearance.ApplyColour();
                return;
            }
            ApplyPlayerColour(health != null && health.IsAiTeammate ? 2 : OwnerId);
        }

        private void ApplyPlayerColour(int playerIndex)
        {
            if (m_playerRenderer == null && (m_playerRenderers == null || m_playerRenderers.Length == 0))
            {
                return;
            }

            m_propertyBlock ??= new MaterialPropertyBlock();
            Color colour = m_colourPalette.GetColour(playerIndex);
            Color emissionColour = colour * 4f;
            emissionColour.a = 1f;
            bool appliedGlowColour = false;

            foreach (Renderer playerRenderer in m_playerRenderers)
            {
                if (playerRenderer == null)
                {
                    continue;
                }

                Material[] materials = playerRenderer.sharedMaterials;
                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    Material material = materials[materialIndex];
                    if (material == null || !material.name.StartsWith("PlayerGlow", System.StringComparison.Ordinal))
                    {
                        continue;
                    }

                    playerRenderer.GetPropertyBlock(m_propertyBlock, materialIndex);
                    m_propertyBlock.SetColor(BaseColourProperty, colour);
                    m_propertyBlock.SetColor(ColourProperty, colour);
                    m_propertyBlock.SetColor(EmissionColourProperty, emissionColour);
                    playerRenderer.SetPropertyBlock(m_propertyBlock, materialIndex);
                    m_propertyBlock.Clear();
                    appliedGlowColour = true;
                }
            }

            // Preserve the temporary capsule's whole-body colour until the robot FBX exists.
            if (!appliedGlowColour && m_playerRenderer != null)
            {
                m_playerRenderer.GetPropertyBlock(m_propertyBlock);
                m_propertyBlock.SetColor(BaseColourProperty, colour);
                m_propertyBlock.SetColor(ColourProperty, colour);
                m_playerRenderer.SetPropertyBlock(m_propertyBlock);
                m_propertyBlock.Clear();
            }
        }
    }
}
