using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(NetworkObject))]
    public sealed class JetpackFlyerController : NetworkBehaviour
    {
        public enum FlightState : byte { Flying, Falling, Landed, Recovered }
        [SerializeField] private JetpackFlyerSettings m_settings;
        [SerializeField] private Rigidbody m_body;
        [SerializeField] private GameObject m_mountedJetpack;
        [SerializeField] private JetpackSmoke m_smokePrefab;
        private JetpackSmoke m_smoke;
        [SerializeField] private Collider m_bodyCollider;
        [Tooltip("Generous airborne bullet target. Disabled as soon as the flyer is shot down; the body collider handles the crash and recovery.")]
        [SerializeField] private Collider m_flightHitCollider;
        [SerializeField] private AudioSource m_flightAudio;
        private readonly SyncVar<FlightState> m_state = new();
        private readonly SyncVar<bool> m_showMountedPack = new(true);
        private readonly SyncVar<bool> m_settled = new();
        private Bounds m_roamBounds;
        private Vector3 m_waypoint;
        private float m_speed, m_health, m_waypointDeadline, m_landedAt, m_cleanupAt = float.PositiveInfinity;
        internal float CurrentHealth => m_health;
        private bool m_configured;
        private float m_lastGroundContact;
        private readonly RaycastHit[] m_obstacles = new RaycastHit[32];
        private readonly Collider[] m_overlaps = new Collider[32];
        public FlightState State => m_state.Value;
        public bool IsFlying => State == FlightState.Flying;
        public JetpackFlyerSettings Settings => m_settings;
        public bool CanRecover => State == FlightState.Landed && m_settled.Value;
        public Vector3 InteractionPosition => m_bodyCollider != null ? m_bodyCollider.bounds.center : transform.position;
        private void Awake() => m_body ??= GetComponent<Rigidbody>();
        public void ConfigureServer(JetpackFlyerSettings settings, Bounds roamBounds)
        {
            if (IsSpawned && !IsServerInitialized) return;
            m_settings = settings;m_roamBounds = roamBounds;m_configured = true;
        }
        public override void OnStartServer()
        {
            base.OnStartServer();
            if (m_settings == null) { Debug.LogError("Jetpack flyer is missing settings.", this); return; }
            if (!m_configured) m_roamBounds = new Bounds(transform.position, new Vector3(150f, 20f, 150f));
            m_state.Value = FlightState.Flying;m_showMountedPack.Value = true;m_settled.Value = false;
            m_health = m_settings.Health;m_speed = m_settings.FlightSpeed;
            m_cleanupAt = float.PositiveInfinity;
            ApplyPresentation();
            ChooseWaypoint();
        }
        public override void OnStartClient() { base.OnStartClient();ApplyPresentation(); }
        public override void OnStopClient() { StopFlightEffects();base.OnStopClient(); }
        private void OnDisable() => StopFlightEffects();
        private void Update() => ApplyPresentation();
        private void StopFlightEffects()
        {
            if (m_flightAudio != null) m_flightAudio.Stop();
            if (m_smoke != null) m_smoke.Present(false);
        }
        private void ApplyPresentation()
        {
            if (m_flightHitCollider != null && m_flightHitCollider.enabled != IsFlying)
                m_flightHitCollider.enabled = IsFlying;
            if (m_mountedJetpack != null && m_mountedJetpack.activeSelf != m_showMountedPack.Value)
                m_mountedJetpack.SetActive(m_showMountedPack.Value);
            bool flying = IsClientInitialized && IsFlying;
            bool emitting = flying && m_mountedJetpack != null && m_mountedJetpack.activeInHierarchy;
            if (emitting && m_smoke == null && m_smokePrefab != null)
            {
                // Keep the trail visible as it dissipates after the pack is hidden.
                m_smoke = Instantiate(m_smokePrefab, transform, false);
                m_smoke.Follow(m_mountedJetpack.transform);
            }
            if (m_smoke != null) m_smoke.Present(emitting);
            if (m_flightAudio == null) return;
            if (flying)
            {
                if (!m_flightAudio.isPlaying) m_flightAudio.Play();
            }
            else if (m_flightAudio.isPlaying) m_flightAudio.Stop();
        }
        private void FixedUpdate()
        {
            // Only the server moves or simulates the body; NetworkTransform replicates it.
            bool dynamicBody = IsServerInitialized && (State == FlightState.Falling ||
                (State == FlightState.Landed && !m_settled.Value));
            m_body.isKinematic = !dynamicBody;
            m_body.useGravity = dynamicBody;
            if (!IsServerInitialized || m_settings == null) return;
            if (State == FlightState.Flying) StepFlight();
            else if (State == FlightState.Landed && !m_settled.Value && Time.time >= m_landedAt + m_settings.SettleSeconds &&
                (Time.time - m_lastGroundContact < .2f || m_body.IsSleeping()) && m_body.linearVelocity.sqrMagnitude < .25f)
            {
                m_settled.Value = true;m_body.isKinematic = true;m_body.useGravity = false;
            }
            else if (State == FlightState.Recovered && Time.time >= m_cleanupAt) Despawn(NetworkObject);
            if (State == FlightState.Falling && transform.position.y < m_roamBounds.min.y - m_settings.GroundProbeDistance)
                Despawn(NetworkObject); // Unrecoverable out-of-world body must not exhaust the population cap.
        }
        private void ChooseWaypoint()
        {
            Vector3 best = transform.position;float farthest = -1f;
            for (int i = 0; i < m_settings.SpawnAttempts; i++)
            {
                if (!JetpackFlyerSpawner.TrySampleAirPosition(m_roamBounds, m_settings, out Vector3 point)) continue;
                float distance = Vector3.Distance(point, transform.position);
                if (distance > farthest) { best = point;farthest = distance; }
                if (distance >= m_settings.MinimumLegDistance) break;
            }
            m_waypoint = best;m_waypointDeadline = Time.time + m_settings.WaypointTimeout;
        }
        private void StepFlight()
        {
            if (Vector3.Distance(transform.position, m_waypoint) < m_settings.WaypointRadius || Time.time >= m_waypointDeadline)
                ChooseWaypoint();
            Vector3 delta = m_waypoint - m_body.position;
            Vector3 direction = delta.sqrMagnitude > .001f ? delta.normalized : transform.forward;
            Vector3 next = CalculateNextFlightPosition(Time.fixedDeltaTime);
            if ((next - m_body.position).sqrMagnitude < .000001f) ChooseWaypoint();
            m_body.MovePosition(next);
            Vector3 heading = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (heading.sqrMagnitude > .001f) m_body.MoveRotation(Quaternion.RotateTowards(m_body.rotation,
                Quaternion.LookRotation(heading), m_settings.TurnSpeed * Time.fixedDeltaTime));
        }
        private Vector3 CalculateNextFlightPosition(float deltaTime)
        {
            Vector3 position = m_body.position;
            Vector3 next = Vector3.MoveTowards(position, m_waypoint, m_speed * deltaTime);
            next.x = Mathf.Clamp(next.x, m_roamBounds.min.x, m_roamBounds.max.x);
            next.z = Mathf.Clamp(next.z, m_roamBounds.min.z, m_roamBounds.max.z);
            next.y = Mathf.Clamp(next.y, position.y - m_settings.DescentSpeed * deltaTime,
                position.y + m_settings.AvoidanceClimbSpeed * deltaTime);
            Vector3 horizontal = Vector3.ProjectOnPlane(next - position, Vector3.up);
            Vector3 climb = Vector3.up * (m_settings.AvoidanceClimbSpeed * deltaTime);
            // Look ahead horizontally: a descending waypoint must not make the flyer
            // repeatedly dive at a roof it just climbed over.
            if (horizontal.sqrMagnitude > .000001f && !IsFlightPathClear(horizontal.normalized *
                Mathf.Max(m_settings.ObstacleLookAhead, horizontal.magnitude)))
                return IsFlightPathClear(climb) ? position + climb : position;
            if (IsFlightPathClear(next - position)) return next;
            // Stay above a roof until the whole body clears its edge before descending.
            if (horizontal.sqrMagnitude > .000001f && IsFlightPathClear(horizontal)) return position + horizontal;
            return IsFlightPathClear(climb) ? position + climb : position;
        }
        private bool IsFlightPathClear(Vector3 offset)
        {
            Collider flightCollider = m_flightHitCollider != null ? m_flightHitCollider : m_bodyCollider;
            Bounds bodyBounds = flightCollider != null ? flightCollider.bounds :
                new Bounds(m_body.position + Vector3.up, new Vector3(1.5f, 2.5f, 1.5f));
            Vector3 relativeCentre = bodyBounds.center - m_body.position;
            // A conservative box around the complete body, including room to rotate.
            float radius = Mathf.Max(m_settings.ClearanceRadius, new Vector2(
                bodyBounds.extents.x + Mathf.Abs(relativeCentre.x),
                bodyBounds.extents.z + Mathf.Abs(relativeCentre.z)).magnitude);
            Vector3 halfExtents = new(radius, bodyBounds.extents.y + .1f, radius);
            Vector3 centre = m_body.position + Vector3.up * relativeCentre.y;
            float distance = offset.magnitude;
            if (distance > .0001f)
            {
                int count = Physics.BoxCastNonAlloc(centre, halfExtents, offset / distance, m_obstacles,
                    Quaternion.identity, distance, m_settings.EnvironmentMask, QueryTriggerInteraction.Ignore);
                // Fail closed if a crowded query fills the buffer.
                if (count == m_obstacles.Length) return false;
                for (int i = 0; i < count; i++)
                    if (!m_obstacles[i].transform.IsChildOf(transform)) return false;
            }
            int overlaps = Physics.OverlapBoxNonAlloc(centre + offset, halfExtents, m_overlaps,
                Quaternion.identity, m_settings.EnvironmentMask, QueryTriggerInteraction.Ignore);
            if (overlaps == m_overlaps.Length) return false;
            for (int i = 0; i < overlaps; i++)
                if (!m_overlaps[i].transform.IsChildOf(transform)) return false;
            return true;
        }
        [Server]
        public void ApplyDamageServer(float damage, Vector3 impulse)
        {
            if (!IsSpawned || !IsFlying || damage <= 0f || m_settings == null) return;
            m_health -= damage;
            if (m_health > 0f) return;
            m_state.Value = FlightState.Falling;
            m_body.isKinematic = false;m_body.useGravity = true;
            m_body.linearVelocity = transform.forward * m_speed + Vector3.ClampMagnitude(impulse, m_settings.HitImpulse);
            m_body.angularVelocity = Random.onUnitSphere * m_settings.CrashSpin;
            ApplyPresentation();
        }
        private void OnCollisionEnter(Collision collision)
        {
            RecordGroundContact(collision);
        }
        private void OnCollisionStay(Collision collision) => RecordGroundContact(collision);
        private void RecordGroundContact(Collision collision)
        {
            if (!IsServerInitialized || (State != FlightState.Falling && State != FlightState.Landed)) return;
            for (int i = 0; i < collision.contactCount; i++)
                if (collision.GetContact(i).normal.y > .5f)
                {
                    if (State == FlightState.Falling)
                    {
                        m_state.Value = FlightState.Landed;
                        m_landedAt = Time.time;
                        Delivery.DeliveryManager.DropCashServer(this, Delivery.CashTier.Jetpack);
                    }
                    m_lastGroundContact = Time.time;break;
                }
        }
        [Server]
        public void RecoverJetpackServer()
        {
            if (!CanRecover) return;
            m_showMountedPack.Value = false;m_state.Value = FlightState.Recovered;
            m_cleanupAt = Time.time + m_settings.CleanupSeconds;
        }
    }
}
