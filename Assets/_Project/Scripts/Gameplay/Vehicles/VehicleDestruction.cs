using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    /// <summary>Server simulates the wreck; the existing NetworkTransform replicates its pose.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(NetworkObject))]
    public sealed class VehicleDestruction : NetworkBehaviour
    {
        [SerializeField] private ExplosionVfxSet m_explosion;
        [SerializeField, Min(.1f)] private float m_explosionRadius = 5f;
        [Header("Explosion Audio")]
        [SerializeField] private AudioSource m_explosionAudioPrefab;
        [SerializeField] private Vector2 m_explosionPitchRange = new(.85f, 1.15f);
        private bool m_started;
        private float m_despawnAt;

        public override void OnStartServer()
        {
            base.OnStartServer();
            m_started = false;
        }

        // Controllers must mark themselves destroyed and release cargo/occupants first.
        [Server]
        public void DestroyServer(VehicleDestructionSettings settings)
        {
            if (!IsServerInitialized || m_started) return;
            m_started = true;
            var obstacle = GetComponent<UnityEngine.AI.NavMeshObstacle>();
            if (obstacle != null) obstacle.enabled = false;
            m_despawnAt = Time.time + Mathf.Max(.1f, settings.DestroyedVehicleLifetime);
            Vector2 horizontal = Random.insideUnitCircle;
            if (horizontal.sqrMagnitude < .001f) horizontal = Vector2.right;
            horizontal = horizontal.normalized * Mathf.Max(0f, settings.RandomHorizontalForce);
            Vector3 spin = Random.onUnitSphere;
            // Ensure a tumble rather than a nearly pure yaw spin.
            spin.y *= .35f;
            Launch(GetComponent<Rigidbody>(), settings,
                new Vector3(horizontal.x, 0f, horizontal.y), spin.normalized);
            float minimumPitch = Mathf.Clamp(Mathf.Min(m_explosionPitchRange.x, m_explosionPitchRange.y), .1f, 3f);
            float maximumPitch = Mathf.Clamp(Mathf.Max(m_explosionPitchRange.x, m_explosionPitchRange.y), minimumPitch, 3f);
            ExplodeObserversRpc(transform.position, m_explosion != null ? m_explosion.ChooseIndex() : -1,
                Random.Range(minimumPitch, maximumPitch));
        }

        internal static void Launch(Rigidbody body, VehicleDestructionSettings settings,
            Vector3 horizontal, Vector3 spin)
        {
            body.isKinematic = false;
            body.constraints = RigidbodyConstraints.None;
            body.useGravity = true;
            body.detectCollisions = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = .05f;
            body.angularDamping = .1f;
            body.maxAngularVelocity = Mathf.Max(body.maxAngularVelocity, settings.RotationalTorque);
            body.WakeUp();
            body.AddForce(Vector3.up * Mathf.Max(0f, settings.ExplosionLaunchForce) + horizontal,
                ForceMode.VelocityChange);
            body.AddTorque(spin * Mathf.Max(0f, settings.RotationalTorque), ForceMode.VelocityChange);
        }

        [ObserversRpc]
        private void ExplodeObserversRpc(Vector3 position, int effectIndex, float pitch)
        {
            CouchGuys.Feedback.PlayerGameFeel.Explosion(position, m_explosionRadius);
            CouchGuys.Integrations.CaptureAndPromoteEvents.Report("Vehicle explosion", "Explosion");
            GetComponent<VehicleAudioEmitter>()?.StopLocal();
            PlayExplosionAudio(position, pitch);
            if (m_explosion != null)
                m_explosion.Play(effectIndex, position + Vector3.up, m_explosionRadius);
        }

        private void PlayExplosionAudio(Vector3 position, float pitch)
        {
            if (m_explosionAudioPrefab == null || m_explosionAudioPrefab.clip == null) return;

            // A detached saved voice keeps the blast at its origin and outlives the wreck.
            pitch = Mathf.Clamp(pitch, .1f, 3f);
            AudioSource source = CouchGuys.Feedback.LocalEffectPool.RentAudio(m_explosionAudioPrefab, position,
                m_explosionAudioPrefab.clip.length / pitch + .1f);
            source.pitch = pitch;
            source.Play();
        }

        private void Update()
        {
            if (IsServerInitialized && m_started && Time.time >= m_despawnAt && IsSpawned)
                Despawn(NetworkObject, DespawnType.Destroy);
        }
    }
}
