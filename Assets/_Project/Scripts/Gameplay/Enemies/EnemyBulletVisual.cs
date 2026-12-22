using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    /// <summary>Lightweight visual-only projectile for an already-resolved hitscan shot.</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyBulletVisual : MonoBehaviour
    {
        private Vector3 m_start;
        private Vector3 m_end;
        private float m_duration;
        private float m_elapsed;

        private MeshRenderer m_renderer;
        private MaterialPropertyBlock m_properties;

        internal void Initialise(Vector3 start, Vector3 end, float duration, float width,
            Color colour)
        {
            m_start = start;
            m_end = end;
            m_duration = Mathf.Max(0.01f, duration);
            m_elapsed = 0f;

            Vector3 direction = end - start;
            transform.SetPositionAndRotation(start, direction.sqrMagnitude > .0001f
                ? Quaternion.LookRotation(direction, Vector3.up) : Quaternion.identity);
            float visualWidth = Mathf.Max(0.025f, width * 2f);
            transform.localScale = new Vector3(visualWidth, visualWidth, visualWidth * 4f);

            m_renderer ??= GetComponent<MeshRenderer>();
            m_properties ??= new MaterialPropertyBlock();
            m_properties.SetColor("_Color", colour);
            m_properties.SetColor("_BaseColor", colour);
            m_renderer.SetPropertyBlock(m_properties);
        }

        private void Update()
        {
            m_elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(m_elapsed / m_duration);
            transform.position = Vector3.Lerp(m_start, m_end, progress);
        }
    }
}
