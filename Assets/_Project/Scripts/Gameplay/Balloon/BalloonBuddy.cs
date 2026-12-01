using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.Gameplay.Balloon
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject))]
    public sealed class BalloonBuddy : NetworkBehaviour
    {
        [SerializeField] private BalloonBuddySettings m_settings;
        [SerializeField] private Animator m_animator;
        [SerializeField] private GameObject m_visual;
        [SerializeField] private Collider[] m_hurtboxes;
        [SerializeField] private WeaponPickup m_balloonGunPickup;
        [SerializeField] private ParticleSystem m_popPrefab;
        private readonly SyncVar<bool> m_dead = new();
        private readonly SyncVar<uint> m_danceStartedTick = new();
        private float m_health;
        private float m_despawnAt = float.PositiveInfinity;
        public bool IsAlive => !m_dead.Value;
        public float CurrentHealth => m_health;
        public uint DanceStartedTick => m_danceStartedTick.Value;

        private void Awake() => m_dead.OnChange += OnDeadChanged;
        private void OnDestroy() => m_dead.OnChange -= OnDeadChanged;

        public override void OnStartServer()
        {
            base.OnStartServer();
            m_health = m_settings != null ? Mathf.Max(1f, m_settings.MaximumHealth) : 50f;
            m_dead.Value = false;
            m_danceStartedTick.Value = TimeManager.Tick;
            m_despawnAt = float.PositiveInfinity;
            ApplyDeadState();
        }

        public override void OnStartClient() { base.OnStartClient(); ApplyDeadState(); }
        private void OnDeadChanged(bool previous, bool next, bool asServer) => ApplyDeadState();
        private void ApplyDeadState()
        {
            if (m_visual != null) m_visual.SetActive(IsAlive);
            foreach (Collider hurtbox in m_hurtboxes)
                if (hurtbox != null) hurtbox.enabled = IsAlive;
        }

        private void Update()
        {
            if (IsServerInitialized && !IsAlive && Time.time >= m_despawnAt)
                Despawn(NetworkObject);
        }

        private void LateUpdate()
        {
            if ((!IsClientInitialized && !IsServerInitialized) || !IsAlive || m_animator == null) return;
            // Evaluate the same authored skeletal clip against the authoritative tick.
            // Late joiners enter the current phase without replaying an old spawn event.
            double age = System.Math.Max(0d, TimeManager.TimePassed(m_danceStartedTick.Value));
            float duration = m_settings != null ? Mathf.Max(.1f, m_settings.DanceDuration) : 4f;
            m_animator.speed = 0f;
            m_animator.Play("Dance", 0, (float)(age / duration % 1d));
            m_animator.Update(0f);
        }

        [Server]
        public void ApplyDamageServer(float damage)
        {
            if (!IsServerInitialized || !IsAlive || float.IsNaN(damage) ||
                float.IsInfinity(damage) || damage <= 0f) return;
            m_health = Mathf.Max(0f, m_health - damage);
            if (m_health > 0f) return;
            // Latch before callbacks: shotgun pellets / simultaneous attacks drop exactly once.
            m_dead.Value = true;
            ApplyDeadState();
            Vector3 deathPosition = transform.position;
            if (m_balloonGunPickup != null)
            {
                WeaponPickup drop = Instantiate(m_balloonGunPickup,
                    deathPosition + Vector3.up * .35f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(drop.gameObject, gameObject.scene);
                Spawn(drop.NetworkObject);
                if (drop.TryGetComponent(out Rigidbody body)) body.linearVelocity = Vector3.up * 1.5f;
            }
            PopObserversRpc(deathPosition + Vector3.up * 1.1f, TimeManager.Tick);
            m_despawnAt = Time.time + .35f;
        }

        // Unbuffered: existing observers see one burst; late joiners only see the dropped gun.
        [ObserversRpc]
        private void PopObserversRpc(Vector3 position, uint seed)
        {
            if (!IsClientInitialized || m_popPrefab == null) return;
            ParticleSystem pop = Instantiate(m_popPrefab, position, Quaternion.identity);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pop.gameObject, gameObject.scene);
            pop.useAutoRandomSeed = false;
            pop.randomSeed = seed == 0 ? 1u : seed;
            pop.Play(true);
            Destroy(pop.gameObject, 2f);
        }
    }
}

