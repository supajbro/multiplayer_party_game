using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    // Local debris only. No colliders, damage or extra network objects.
    public sealed class GrillnadeSausage : MonoBehaviour
    {
        Vector3 velocity, spin, size;
        float remaining;
        public void Launch(Vector3 speed, float lifetime)
        {
            size = transform.localScale;
            velocity = speed;
            spin = Random.onUnitSphere * Random.Range(360, 800);
            remaining = lifetime;
            Destroy(gameObject, lifetime);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            remaining -= dt;
            velocity.y -= 19 * dt;
            Vector3 step = velocity * dt;
            if (Physics.Raycast(transform.position, step.normalized, out var hit, step.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point + hit.normal * .04f;
                velocity = Vector3.Reflect(velocity, hit.normal) * .46f;
                spin *= .65f;
            }
            else transform.position += step;
            transform.Rotate(spin * dt);
            transform.localScale = size * Mathf.Clamp01(remaining * 4);
        }
    }
}
