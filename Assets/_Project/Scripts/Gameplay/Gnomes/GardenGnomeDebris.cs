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

        public void Play(GardenGnomeSettings settings, Vector3 direction, uint seed)
        {
            var random = new System.Random(unchecked((int)seed));
            m_duration = m_remaining = settings.DebrisLifetime;
            m_ground = transform.position.y;
            m_scale = transform.localScale;
            direction = direction.sqrMagnitude > .0001f && float.IsFinite(direction.sqrMagnitude)
                ? direction.normalized : Vector3.up;
            m_velocity = new Vector3[m_pieces.Length];
            m_spin = new Vector3[m_pieces.Length];
            m_pieceScales = new Vector3[m_pieces.Length];
            m_floorOffset = new float[m_pieces.Length];
            for (int i = 0; i < m_pieces.Length; i++)
            {
                if (m_pieces[i] == null) continue;
                m_pieceScales[i] = m_pieces[i].localScale;
                Vector3 radial = m_pieces[i].position - (transform.position + Vector3.up * .45f * m_scale.y);
                Vector3 jitter = new Vector3((float)random.NextDouble()-.5f, (float)random.NextDouble(), (float)random.NextDouble()-.5f);
                m_velocity[i] = (radial.normalized + jitter * .4f) * settings.BurstSpeed +
                    direction * settings.BurstSpeed * .35f + Vector3.up * settings.UpwardSpeed;
                m_spin[i] = jitter * 360f;
                var renderer = m_pieces[i].GetComponent<Renderer>();
                m_floorOffset[i] = renderer != null ? Mathf.Clamp(renderer.bounds.extents.y, .015f, .15f) : .025f;
            }
            // The debris outlives the network gnome, so despawning cannot cut off the sound.
            float lifetime = m_duration;
            if (m_shatterAudio != null && m_shatterAudio.clip != null)
            {
                m_shatterAudio.Play();
                lifetime = Mathf.Max(lifetime, m_shatterAudio.clip.length / Mathf.Max(.01f, Mathf.Abs(m_shatterAudio.pitch)));
            }
            Destroy(gameObject, lifetime);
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
