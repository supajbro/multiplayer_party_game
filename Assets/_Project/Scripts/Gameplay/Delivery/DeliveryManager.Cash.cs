using System.Collections.Generic;
using CouchGuys.Feedback;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Delivery
{
    public sealed partial class DeliveryManager
    {
        // Replicate one trajectory per bundle. Late joiners see its current age and position.
        public struct CashDrop
        {
            public int Id, Amount;
            public uint StartTick;
            public Vector3 Origin, Landing;
            public bool Jackpot;
        }

        [SerializeField] private NpcCashSettings m_cashSettings;
        private readonly SyncList<CashDrop> m_cashDrops = new();
        private readonly Dictionary<int, Transform> m_cashViews = new();
        private int m_cashSequence;
        private const float Flight = .45f;

        internal static void DropCashServer(NetworkBehaviour victim, CashTier tier)
        {
            if (!victim.IsServerInitialized) return;
            foreach (var manager in FindObjectsByType<DeliveryManager>(FindObjectsSortMode.None))
            {
                if (!manager.IsServerInitialized || manager.NetworkManager != victim.NetworkManager) continue;
                manager.SpawnCash(victim.transform.position, tier);
                return;
            }
        }

        private void SpawnCash(Vector3 position, CashTier tier)
        {
            if (m_cashSettings == null || m_cashSettings.Bundle == null) return;
            int amount = m_cashSettings.Roll(tier, out bool jackpot);
            if (amount <= 0) return;

            Vector3 origin = position + Vector3.up * .7f;
            Vector3 scatter = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
            Vector3 target = origin + scatter * (tier == CashTier.Officer ? 2.4f : 1.1f);
            // Ignore moving vehicles and ragdolls when finding the resting surface.
            float closest = float.PositiveInfinity;
            Vector3 landing = position;
            foreach (var hit in Physics.RaycastAll(target + Vector3.up * .4f, Vector3.down,
                         100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody != null || hit.normal.y < .55f || hit.distance >= closest) continue;
                closest = hit.distance;
                landing = hit.point;
            }
            m_cashDrops.Add(new CashDrop
            {
                Id = ++m_cashSequence, StartTick = TimeManager.Tick, Amount = amount,
                Jackpot = jackpot, Origin = origin, Landing = landing + Vector3.up * .12f
            });
        }

        private void TickCash()
        {
            if (m_cashSettings == null || m_cashDrops.Count == 0) return;
            for (int i = m_cashDrops.Count - 1; i >= 0; --i)
            {
                var drop = m_cashDrops[i];
                float age = (float)TimeManager.TimePassed(drop.StartTick);
                if (IsServerInitialized)
                {
                    if (age >= m_cashSettings.Lifetime)
                    {
                        m_cashDrops.RemoveAt(i);
                        continue;
                    }
                    if (age >= Flight && HasCollector(drop.Landing))
                    {
                        m_cashDrops.RemoveAt(i);
                        AddCurrencyServer(drop.Amount);
                        CashCollectedObserversRpc(drop.Landing);
                        continue;
                    }
                }
                if (IsClientInitialized) ShowCash(drop, age);
            }
        }

        private bool HasCollector(Vector3 landing)
        {
            float radius = m_cashSettings.PickupRadius;
            foreach (var player in PlayerHealth.Instances)
            {
                if (player == null || !player.IsSpawned || player.NetworkManager != NetworkManager ||
                    !player.IsAlive || player.IsKnockedDown) continue;
                if ((player.transform.position - landing).sqrMagnitude <= radius * radius) return true;
            }
            return false;
        }

        private void ShowCash(CashDrop drop, float age)
        {
            if (!m_cashViews.TryGetValue(drop.Id, out Transform view) || view == null)
            {
                view = Instantiate(m_cashSettings.Bundle, drop.Origin, Quaternion.identity).transform;
                if (drop.Jackpot) view.localScale *= 1.6f;
                m_cashViews[drop.Id] = view;
            }
            float t = Mathf.Clamp01(age / Flight);
            float bounce = Mathf.Clamp01((age - Flight) / .3f);
            float height = 3f * t * (1f - t) + .95f * bounce * (1f - bounce);
            if (bounce >= 1f) height += .055f * Mathf.Sin((age - Flight - .3f) * 4f);
            view.SetPositionAndRotation(Vector3.Lerp(drop.Origin, drop.Landing, t) + Vector3.up * height,
                Quaternion.Euler(12f, age * 100f + drop.Id * 43f, 360f * t));
        }

        private void CashChanged(SyncListOperation op, int index, CashDrop oldDrop, CashDrop next, bool asServer)
        {
            if (op == SyncListOperation.Clear) ClearCashViews();
            else if (op == SyncListOperation.RemoveAt && m_cashViews.Remove(oldDrop.Id, out var view) && view != null)
                Destroy(view.gameObject);
        }

        private void ClearCashViews()
        {
            foreach (var view in m_cashViews.Values)
                if (view != null) Destroy(view.gameObject);
            m_cashViews.Clear();
        }

        [ObserversRpc]
        private void CashCollectedObserversRpc(Vector3 position)
        {
            if (m_cashSettings == null || m_cashSettings.Voice == null || m_cashSettings.PickupSound == null) return;
            var clip = m_cashSettings.PickupSound;
            var voice = LocalEffectPool.RentAudio(m_cashSettings.Voice, position, clip.length + .1f);
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.maxDistance = 16f;
            voice.minDistance = 2f;
            voice.pitch = 1f;
            voice.PlayOneShot(clip, .65f);
        }
    }
}
