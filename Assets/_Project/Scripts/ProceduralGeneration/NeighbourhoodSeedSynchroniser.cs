using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using CouchGuys.UI;
using System.Collections.Generic;
using CouchGuys.Gameplay.Delivery;

namespace CouchGuys.ProceduralGeneration
{
    public struct StreetlightPose
    {
        public int Index;
        public Vector3 Position;
        public Quaternion Rotation;
    }

    /// <summary>
    /// Synchronises the host-selected layout and server-simulated street light poses.
    /// Add this and a NetworkObject beside the generator in multiplayer scenes.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NeighbourhoodGenerator))]
    [DisallowMultipleComponent]
    public sealed class NeighbourhoodSeedSynchroniser : NetworkBehaviour
    {
        private readonly SyncVar<int> m_authoritativeSeed = new SyncVar<int>();
        private readonly SyncVar<int> m_authoritativeRegionIndex = new SyncVar<int>(-1);
        private readonly SyncVar<DispatcherRoamingPose> m_dispatcherPose = new(new SyncTypeSettings(.1f));
        private uint m_dispatcherRevision;
        [SerializeField] private NeighbourhoodGenerator m_generator;

        private int? m_appliedSeed;
        private int? m_appliedRegionIndex;
        private bool m_authoritativeSeedSelected;
        private bool m_selectingAuthoritativeState;
        private float m_nextStreetlightSync;
        private readonly List<StreetlightPose> m_streetlightPoses = new();
        // Signed, one-based indices preserve the impact side without networking every panel.
        private readonly SyncList<int> m_brokenPanels = new();
        private readonly SyncList<int> m_brokenGrills = new();
        private int m_appliedGrills;
        internal void RecordGrillBreak(int index) => m_brokenGrills.Add(index);

        [ObserversRpc]
        internal void RattleGrillObserversRpc(int index)
        {
            if (!IsServerInitialized && m_generator && (uint)index < m_generator.YardGrills.Count)
                m_generator.YardGrills[index].Rattle();
        }
        private int m_appliedBreaks;
        private bool m_fencesReady;

        internal void RecordFenceBreak(int index, int sign)
        {
            m_brokenPanels.Add((index + 1) * sign);
        }

        [ServerRpc(RequireOwnership = false)]
        internal void RequestFenceBreak(int index, FishNet.Connection.NetworkConnection sender = null)
        {
            if (sender == null || !m_generator.IsGenerationReady ||
                (uint)index >= m_generator.FencePanels.Count) return;
            var panel = m_generator.FencePanels[index];
            if (!panel.gameObject.activeSelf) return;
            foreach (var owned in sender.Objects)
            {
                if (owned == null || !owned.TryGetComponent<Player.ThirdPersonPlayerController>(out _)) continue;
                Vector3 delta = panel.GetComponent<BoxCollider>().ClosestPoint(owned.transform.position) - owned.transform.position;
                if (delta.sqrMagnitude <= 4f) panel.Break(panel.transform.position - owned.transform.position);
                return;
            }
        }

        private void Update()
        {
            if (IsClientInitialized && !IsServerInitialized && m_generator != null)
            {
                if (!m_generator.IsGenerationReady)
                {
                    m_appliedGrills = 0;
                    m_appliedBreaks = 0;
                    m_fencesReady = false;
                    return;
                }
                while (m_appliedBreaks < m_brokenPanels.Count)
                {
                    int value = m_brokenPanels[m_appliedBreaks++];
                    int index = Mathf.Abs(value) - 1;
                    if ((uint)index < m_generator.FencePanels.Count)
                        m_generator.FencePanels[index].Scatter(value > 0 ? 1 : -1, m_fencesReady);
                }
                while (m_appliedGrills < m_brokenGrills.Count)
                {
                    int index = m_brokenGrills[m_appliedGrills++];
                    if ((uint)index < m_generator.YardGrills.Count)
                        m_generator.YardGrills[index].Scatter(m_fencesReady);
                }
                m_fencesReady = true;
            }
            if (!IsServerInitialized || m_generator == null || !m_generator.IsGenerationReady ||
                Time.unscaledTime < m_nextStreetlightSync) return;
            m_nextStreetlightSync = Time.unscaledTime + 0.1f;
            m_streetlightPoses.Clear();
            for (int i = 0; i < m_generator.GeneratedStreetlightCount; i++)
            {
                StreetlightPlaceholder light = m_generator.GetStreetlight(i);
                if (light == null || !light.IsKnockedDown) continue;
                m_streetlightPoses.Add(new StreetlightPose
                {
                    Index = i, Position = light.transform.position, Rotation = light.transform.rotation
                });
            }
            // Include resting lights so late joiners and clients still generating catch up.
            if (m_streetlightPoses.Count > 0)
                SyncStreetlights(m_authoritativeSeed.Value, m_authoritativeRegionIndex.Value,
                    m_streetlightPoses.ToArray());
        }

        [ObserversRpc]
        private void SyncStreetlights(int seed, int region, StreetlightPose[] poses)
        {
            if (IsServerInitialized || m_generator == null || !m_generator.IsGenerationReady ||
                m_appliedSeed != seed || m_appliedRegionIndex != region) return;
            foreach (StreetlightPose pose in poses)
                m_generator.GetStreetlight(pose.Index)?.ApplyNetworkPose(pose.Position, pose.Rotation);
        }

        public int AuthoritativeSeed => m_authoritativeSeed.Value;
        public int AuthoritativeRegionIndex => m_authoritativeRegionIndex.Value;

        public void PublishDispatcherPose(Vector3 position, Quaternion rotation, bool snap)
        {
            if (!IsServerInitialized || m_generator == null) return;
            m_dispatcherPose.Value = new DispatcherRoamingPose
            {
                Valid = true, Seed = m_generator.CurrentSeed, Region = m_generator.SelectedRegionIndex,
                Revision = ++m_dispatcherRevision, Position = position, Rotation = rotation, Snap = snap
            };
        }

        public bool TryGetDispatcherPose(out DispatcherRoamingPose pose)
        {
            pose = m_dispatcherPose.Value;
            return pose.Valid && m_generator != null && m_generator.IsGenerationReady &&
                pose.Seed == m_generator.CurrentSeed && pose.Region == m_generator.SelectedRegionIndex;
        }

        private void Awake()
        {
            m_generator ??= GetComponent<NeighbourhoodGenerator>();
            m_authoritativeSeed.OnChange += OnSeedChanged;
            m_authoritativeRegionIndex.OnChange += OnRegionChanged;
        }

        private void OnDestroy()
        {
            m_authoritativeSeed.OnChange -= OnSeedChanged;
            m_authoritativeRegionIndex.OnChange -= OnRegionChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            EnsureAuthoritativeGeneration();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ApplyState(m_authoritativeRegionIndex.Value, m_authoritativeSeed.Value);
        }

        private void OnSeedChanged(int previous, int next, bool asServer)
        {
            if (!m_selectingAuthoritativeState)
            {
                ApplyState(m_authoritativeRegionIndex.Value, next);
            }
        }

        private void OnRegionChanged(int previous, int next, bool asServer)
        {
            if (!m_selectingAuthoritativeState)
            {
                ApplyState(next, m_authoritativeSeed.Value);
            }
        }

        /// <summary>
        /// Ensures server-side terrain exists before a Player is instantiated. The first
        /// call selects the only authoritative seed; subsequent calls reuse it.
        /// </summary>
        public bool EnsureAuthoritativeGeneration()
        {
            if (!IsServerInitialized || m_generator == null)
            {
                return false;
            }

            if (!m_authoritativeSeedSelected)
            {
                m_selectingAuthoritativeState = true;
                m_authoritativeRegionIndex.Value = m_generator.SelectedRegionIndex;
                m_authoritativeSeed.Value = m_generator.SelectSeed();
                m_authoritativeSeedSelected = true;
                m_selectingAuthoritativeState = false;
            }

            ApplyState(m_authoritativeRegionIndex.Value, m_authoritativeSeed.Value);
            return m_generator.HasGeneratedNeighbourhood;
        }

        private void ApplyState(int regionIndex, int seed)
        {
            if (m_generator == null ||
                (m_appliedSeed.HasValue && m_appliedSeed.Value == seed &&
                 m_appliedRegionIndex.HasValue && m_appliedRegionIndex.Value == regionIndex))
            {
                return;
            }

            if (!m_generator.TrySelectRegion(regionIndex))
            {
                Debug.LogError($"Cannot generate synchronised region index {regionIndex}.", this);
                return;
            }

            m_appliedSeed = seed;
            if (IsServerInitialized)
            {
                m_brokenPanels.Clear();
                m_brokenGrills.Clear();
            }
            m_appliedGrills = 0;
            m_appliedBreaks = 0;
            m_fencesReady = false;
            m_appliedRegionIndex = regionIndex;
            if (GameLaunchContext.UseLoadingFlow)
                m_generator.GenerateAsync(seed);
            else
                m_generator.Generate(seed);
        }
    }
}
