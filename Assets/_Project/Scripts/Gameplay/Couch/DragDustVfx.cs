using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.Gameplay.Couch
{
    public sealed class DragDustVfx : MonoBehaviour
    {
        [SerializeField] private ParticleSystem m_puffs;
        [SerializeField] private ParticleSystem m_wisps;
        [SerializeField] private ParticleSystem m_debris;
        [SerializeField, Min(0f)] private float m_minimumSpeed = .5f;
        [SerializeField, Min(.01f)] private float m_fullSpeed = 4f;
        [SerializeField] private Vector2 m_puffsPerSecond = new(7f, 32f);
        [SerializeField] private Vector2 m_puffSize = new(.24f, .57f);
        [SerializeField] private Vector2 m_lifetime = new(.35f, .72f);
        [SerializeField] private Vector2 m_driftSpeed = new(.32f, 1.28f);
        [SerializeField, Range(0f, 1f)] private float m_wispChance = .72f;
        [SerializeField, Range(0f, 1f)] private float m_debrisChance = .19f;
        [SerializeField] private LayerMask m_surfaceLayers = Physics.DefaultRaycastLayers;
        [SerializeField, Min(.01f)] private float m_contactReach = .16f;

        private readonly RaycastHit[] m_hits = new RaycastHit[8];
        private readonly System.Random m_random = new();
        private Vector3 m_previousPosition;
        private bool m_hasPreviousPosition;
        private bool m_otherSide;
        private float m_pendingPuffs;

        internal void ResetEffect()
        {
            m_puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            m_pendingPuffs = 0f;
            m_hasPreviousPosition = false;
        }

        internal void Tick(Transform body, Bounds hull, Vector3[] contacts, bool grounded,
            bool authoritative, Vector3 velocity, float dt)
        {
            if (dt <= 0f) return;
            Vector3 position = body.position;
            Vector3 displacement = position - m_previousPosition;
            bool continuous = m_hasPreviousPosition && displacement.sqrMagnitude < 4f;
            m_previousPosition = position;
            m_hasPreviousPosition = true;

            // Kinematic observers receive the motion through FishNet's interpolated transform.
            Vector3 horizontal = authoritative ? velocity : displacement / dt;
            horizontal.y = 0f;
            float speed = horizontal.magnitude;
            if (!grounded || !continuous || speed <= m_minimumSpeed || speed <= Mathf.Epsilon)
            {
                m_pendingPuffs = 0f;
                return;
            }

            float strength = Mathf.InverseLerp(m_minimumSpeed, Mathf.Max(m_minimumSpeed + .01f, m_fullSpeed), speed);
            m_pendingPuffs = Mathf.Min(4f, m_pendingPuffs + Mathf.Max(0f, AtSpeed(m_puffsPerSecond, strength)) * dt);
            if (m_pendingPuffs < 1f) return;

            Vector3 rearward = -horizontal / speed;
            FindTrailingPoints(body, hull, contacts, rearward, out Vector3 first, out Vector3 second);
            PhysicsScene physics = body.gameObject.scene.GetPhysicsScene();
            bool hasFirst = TryFindSurface(physics, body, first, out RaycastHit firstHit);
            bool hasSecond = TryFindSurface(physics, body, second, out RaycastHit secondHit);
            if (!hasFirst && !hasSecond)
            {
                m_pendingPuffs = 0f;
                return;
            }
            if (!m_puffs.isPlaying) m_puffs.Play(true);
            while (m_pendingPuffs >= 1f)
            {
                m_pendingPuffs--;
                Emit(hasSecond && (m_otherSide || !hasFirst) ? secondHit : firstHit, rearward, strength);
                m_otherSide = !m_otherSide;
            }
        }

        private static void FindTrailingPoints(Transform body, Bounds hull, Vector3[] contacts, Vector3 rearward,
            out Vector3 first, out Vector3 second)
        {
            if (contacts == null || contacts.Length < 2)
            {
                first = TrailingPoint(body, hull, rearward, -.62f);
                second = TrailingPoint(body, hull, rearward, .62f);
                return;
            }

            first = second = default;
            float firstScore = float.NegativeInfinity;
            float secondScore = float.NegativeInfinity;
            foreach (Vector3 contact in contacts)
            {
                Vector3 offset = body.TransformVector(contact);
                float score = Vector3.Dot(offset, rearward);
                if (score > firstScore)
                {
                    secondScore = firstScore;
                    second = first;
                    firstScore = score;
                    first = offset;
                }
                else if (score > secondScore)
                {
                    secondScore = score;
                    second = offset;
                }
            }
            first += body.position;
            second += body.position;
        }

        internal static Vector3 TrailingPoint(Transform body, Bounds hull, Vector3 rearward, float lane)
        {
            // Pick the downward face, including when a couch is resting on its side.
            Vector3 down = body.InverseTransformDirection(Vector3.down);
            int face = Mathf.Abs(down.x) > Mathf.Abs(down.y) ? 0 : 1;
            if (Mathf.Abs(down.z) > Mathf.Abs(down[face])) face = 2;
            int u = (face + 1) % 3;
            int v = (face + 2) % 3;
            Vector3 extents = hull.extents;
            Vector3 direction = body.InverseTransformVector(rearward);
            Vector2 acrossFace = new Vector2(direction[u] / Mathf.Max(.01f, extents[u]),
                direction[v] / Mathf.Max(.01f, extents[v])).normalized;
            Vector2 offset = new Vector2(-acrossFace.y, acrossFace.x) * lane;
            const float rim = .94f;
            float reachU = Mathf.Abs(acrossFace.x) > .001f
                ? (rim * Mathf.Sign(acrossFace.x) - offset.x) / acrossFace.x : float.PositiveInfinity;
            float reachV = Mathf.Abs(acrossFace.y) > .001f
                ? (rim * Mathf.Sign(acrossFace.y) - offset.y) / acrossFace.y : float.PositiveInfinity;
            offset += acrossFace * Mathf.Min(reachU, reachV);
            Vector3 local = hull.center;
            local[face] += Mathf.Sign(down[face]) * extents[face];
            local[u] += offset.x * extents[u];
            local[v] += offset.y * extents[v];
            return body.TransformPoint(local);
        }

        private bool TryFindSurface(PhysicsScene physics, Transform body, Vector3 point, out RaycastHit surface)
        {
            int count = physics.Raycast(point + Vector3.up * m_contactReach, Vector3.down, m_hits,
                2f * m_contactReach, m_surfaceLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            surface = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_hits[i];
                if (hit.normal.y < .5f || hit.distance >= nearest || hit.rigidbody != null ||
                    hit.collider is CharacterController || hit.transform.IsChildOf(body)) continue;
                nearest = hit.distance;
                surface = hit;
            }
            return nearest < float.PositiveInfinity;
        }

        private void Emit(RaycastHit surface, Vector3 rearward, float strength)
        {
            Vector3 normal = surface.normal;
            // Solve for the slope's rise while preserving the horizontal heading.
            Vector3 tangent = rearward;
            tangent.y = -Vector3.Dot(rearward, normal) / normal.y;
            Vector3 sideways = Vector3.Cross(normal, tangent).normalized;
            Vector3 drift = tangent * AtSpeed(m_driftSpeed, strength);
            float size = AtSpeed(m_puffSize, strength) * Mathf.Lerp(.74f, 1.18f, Sample());
            float lifetime = Mathf.Clamp(AtSpeed(m_lifetime, strength), .3f, .8f);
            Vector3 position = surface.point + sideways * Mathf.Lerp(-.07f, .07f, Sample());
            EmitParticle(m_puffs, position + normal * (.105f * size),
                drift * Mathf.Lerp(.7f, 1.12f, Sample()) + Vector3.up * .045f, size, lifetime);
            if (Sample() < m_wispChance)
                EmitParticle(m_wisps, position + normal * .058f, drift * 1.38f, size * .26f, lifetime);
            if (Sample() < m_debrisChance)
                EmitParticle(m_debris, position + normal * .055f, drift * 1.37f + Vector3.up * .32f,
                    size * .16f, Mathf.Max(.3f, lifetime * .66f));
        }

        private static void EmitParticle(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float lifetime)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize = size,
                startLifetime = lifetime
            };
            system.Emit(particle, 1);
        }

        private float Sample() => (float)m_random.NextDouble();
        private static float AtSpeed(Vector2 range, float speed) => Mathf.Lerp(range.x, range.y, speed);
    }
}
