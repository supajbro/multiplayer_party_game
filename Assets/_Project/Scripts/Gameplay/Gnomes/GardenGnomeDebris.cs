using CouchGuys.Feedback;
using UnityEngine;

namespace CouchGuys.Gameplay.Gnomes
{
    /// <summary>Moves the saved fracture pieces cosmetically; no gameplay colliders or spawned hierarchy.</summary>
    public sealed class GardenGnomeDebris : MonoBehaviour
    {
        [SerializeField] private Transform[] m_pieces;
        [SerializeField] private AudioSource m_shatterAudio;
        private Vector3[] m_velocity, m_spin, m_pieceScales;
        private float[] m_floorOffset;
        private float m_remaining, m_duration, m_ground;
        private Vector3 m_scale;
        private Vector3[] m_positions;
        private Quaternion[] m_rotations;
        private Renderer[] m_renderers;

        internal static void Spawn(GardenGnomeSettings settings, UnityEngine.SceneManagement.Scene scene,
            Vector3 position, Quaternion rotation, Vector3 scale,
            Vector3 direction, uint seed)
        {
            var item = LocalEffectPool.RentWorld(settings.FracturedPrefab.gameObject,
                position, rotation, scale, scene);
            item.Object.GetComponent<GardenGnomeDebris>().Play(settings, direction, seed, item);
        }

        private void CachePieces()
        {
            m_velocity = new Vector3[m_pieces.Length];
            m_spin = new Vector3[m_pieces.Length];
            m_pieceScales = new Vector3[m_pieces.Length];
            m_floorOffset = new float[m_pieces.Length];
            m_positions = new Vector3[m_pieces.Length];
            m_rotations = new Quaternion[m_pieces.Length];
            m_renderers = new Renderer[m_pieces.Length];
            for (int i = 0; i < m_pieces.Length; i++)
            {
                var piece = m_pieces[i];
                if (piece == null) continue;
                m_positions[i] = piece.localPosition;
                m_rotations[i] = piece.localRotation;
                m_pieceScales[i] = piece.localScale;
                m_renderers[i] = piece.GetComponent<Renderer>();
            }
        }

        public void Play(GardenGnomeSettings settings, Vector3 direction, uint seed) =>
            Play(settings, direction, seed, null);

        private void Play(GardenGnomeSettings settings, Vector3 direction, uint seed, LocalEffectPool.Item item)
        {
            var random = new System.Random(unchecked((int)seed));
            m_duration = m_remaining = settings.DebrisLifetime;
            m_ground = transform.position.y;
            m_scale = transform.localScale;
            direction = direction.sqrMagnitude > .0001f && float.IsFinite(direction.sqrMagnitude)
                ? direction.normalized : Vector3.up;
            if (m_velocity == null) CachePieces();
            for (int i = 0; i < m_pieces.Length; i++)
            {
                if (m_pieces[i] == null) continue;
                m_pieces[i].SetLocalPositionAndRotation(m_positions[i], m_rotations[i]);
                m_pieces[i].localScale = m_pieceScales[i];
                Vector3 radial = m_pieces[i].position - (transform.position + Vector3.up * .45f * m_scale.y);
                Vector3 jitter = new Vector3((float)random.NextDouble()-.5f, (float)random.NextDouble(), (float)random.NextDouble()-.5f);
                m_velocity[i] = (radial.normalized + jitter * .4f) * settings.BurstSpeed +
                    direction * settings.BurstSpeed * .35f + Vector3.up * settings.UpwardSpeed;
                m_spin[i] = jitter * 360f;
                var renderer = m_renderers[i];
                m_floorOffset[i] = renderer != null ? Mathf.Clamp(renderer.bounds.extents.y, .015f, .15f) : .025f;
            }
            // The debris outlives the network gnome, so despawning cannot cut off the sound.
            float lifetime = m_duration;
            if (m_shatterAudio != null && m_shatterAudio.clip != null)
            {
                m_shatterAudio.Play();
                lifetime = Mathf.Max(lifetime, m_shatterAudio.clip.length / Mathf.Max(.01f, Mathf.Abs(m_shatterAudio.pitch)));
            }
            if (item != null) item.ReturnAfter(lifetime);
            else Destroy(gameObject, lifetime);
        }

        private void Update()
        {
            if (m_velocity == null) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            m_remaining -= Time.deltaTime;
            float shrink = Mathf.Clamp01(m_remaining / Mathf.Min(.7f, m_duration));
            for (int i = 0; i < m_pieces.Length; i++)
            {
                Transform piece = m_pieces[i];
                if (piece == null) continue;
                m_velocity[i] += Physics.gravity * dt;
                Vector3 next = piece.position + m_velocity[i] * dt;
                if (next.y < m_ground + m_floorOffset[i])
                {
                    next.y = m_ground + m_floorOffset[i];
                    m_velocity[i].y = Mathf.Abs(m_velocity[i].y) > .6f ? Mathf.Abs(m_velocity[i].y) * .22f : 0f;
                    m_velocity[i].x *= Mathf.Exp(-8f * dt);
                    m_velocity[i].z *= Mathf.Exp(-8f * dt);
                    m_spin[i] *= Mathf.Exp(-8f * dt);
                }
                piece.position = next;
                piece.Rotate(m_spin[i] * dt, Space.World);
                piece.localScale = m_pieceScales[i] * shrink;
            }
        }
    }
}
