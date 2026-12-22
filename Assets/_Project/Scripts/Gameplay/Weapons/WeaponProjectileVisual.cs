using CouchGuys.Feedback;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    [DisallowMultipleComponent]
    public sealed class WeaponProjectileVisual : MonoBehaviour
    {
        [SerializeField, Tooltip("Tint the mesh with the weapon colour. Disable to preserve textured projectile materials; trails still use the weapon colour.")]
        private bool m_tintMeshWithWeaponColour = true;

        private Vector3 m_end;
        private float m_speed;
        private float m_expiresAt;
        internal LocalEffectPool.Item PoolItem;
        private PlayerWeaponEffects m_owner;
        private WeaponDefinition m_weapon;
        private Vector3[] m_ends, m_normals;
        private byte[] m_surfaces;
        private int m_impact;
        private TrailRenderer m_trail;
        private Renderer m_renderer;
        private MaterialPropertyBlock m_properties;

        internal void Launch(PlayerWeaponEffects owner, Vector3 start, Vector3[] ends, Vector3[] normals,
            byte[] surfaces, WeaponDefinition weapon, int index, bool visible)
        {
            m_owner = owner;
            m_weapon = weapon;
            m_ends = ends;
            m_normals = normals;
            m_surfaces = surfaces;
            m_impact = visible ? index : -1;
            Vector3 end = m_end = ends[index];
            m_speed = Mathf.Max(1f, weapon.BulletSpeed);
            m_expiresAt = Time.time + Mathf.Max(0.05f, weapon.BulletLifetime);
            transform.SetPositionAndRotation(start,
                (end - start).sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation((end - start).normalized, Vector3.up)
                    : Quaternion.identity);
            transform.localScale = weapon.BulletSize;

            var renderer = m_renderer ??= GetComponentInChildren<Renderer>(true);
            if (renderer != null && m_tintMeshWithWeaponColour)
            {
                var properties = m_properties ??= new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                properties.SetColor("_BaseColor", weapon.BulletColour);
                properties.SetColor("_Color", weapon.BulletColour);
                properties.SetColor("_EmissionColor", weapon.BulletColour * 1.5f);
                renderer.SetPropertyBlock(properties);
            }

            m_trail ??= GetComponentInChildren<TrailRenderer>(true);
            if (m_trail != null)
            {
                m_trail.Clear();
                m_trail.startWidth = weapon.TrailWidth;
                m_trail.endWidth = 0f;
                m_trail.startColor = weapon.TrailColour;
                m_trail.endColor = new Color(weapon.TrailColour.r, weapon.TrailColour.g,
                    weapon.TrailColour.b, 0f);
                m_trail.emitting = true;
            }
            gameObject.SetActive(true);
        }

        private void Update()
        {
            float distance = Vector3.Distance(transform.position, m_end);
            float step = m_speed * Time.deltaTime;
            if (distance <= step || Time.time >= m_expiresAt)
            {
                transform.position = m_end;
                Complete();
                return;
            }
            transform.position = Vector3.MoveTowards(transform.position, m_end, step);
        }

        private void Complete()
        {
            if (m_owner != null) m_owner.Finish(this, m_weapon, m_ends, m_normals, m_surfaces, m_impact);
            Cancel();
        }

        internal void Cancel()
        {
            m_owner = null;
            m_weapon = null;
            m_ends = m_normals = null;
            m_surfaces = null;
            if (m_trail != null)
            {
                m_trail.emitting = false;
                m_trail.Clear();
            }
            PoolItem.Release();
        }
    }
}
