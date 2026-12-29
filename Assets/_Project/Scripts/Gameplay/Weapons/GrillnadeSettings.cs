using UnityEngine;
using CouchGuys.ProceduralGeneration;

namespace CouchGuys.Gameplay.Weapons
{
    [CreateAssetMenu(menuName = "Couch Guys/Weapons/Grillnade")]
    public sealed class GrillnadeSettings : ScriptableObject
    {
        public static GrillnadeSettings Load() => Resources.Load<GrillnadeSettings>("Weapons/Grillnade");
        [Header("Hold fire, then release")]
        [Min(.1f)] public float ChargeSeconds = 1.5f;
        [Min(.5f)] public float MinimumRange = 2;
        [Min(1)] public float MaximumRange = 24;
        [Range(15,70)] public float Angle = 38;
        [Min(1)] public float Gravity = 22;
        [Min(.01f)] public float BodyRadius = .124f;
        [Min(0)] public float SecondsAfterLanding = .65f;
        [Header("Blast (linear damage falloff)")]
        [Min(.1f)] public float Radius = 6;
        [Min(0)] public float Damage = 125;
        [Min(0)] public float Push = 14, Lift = 9;
        [Min(0)] public float CouchPush = 13, CouchLift = 10, CouchSpin = 6;
        [Header("Cosmetic sausages")]
        [Range(0,40)] public int Count = 12;
        [Min(0)] public float SausageSpeed = 10;
        [Min(.1f)] public float SausageLifetime = 2;
        [Header("Assets")]
        public Sprite Icon;
        public GameObject Held, Pickup;
        public RocketProjectile Projectile;
        public GoldenCouchAimView Aim;
        public GrillnadeSausage Sausage;
        public Vector3 GripOffset = new Vector3(0,0,.14f);

        public Vector3 Velocity(Vector3 heading, float charge, float height)
        {
            float distance = Mathf.Lerp(MinimumRange, Mathf.Max(MinimumRange, MaximumRange), charge);
            float slope = Mathf.Tan(Angle * Mathf.Deg2Rad);
            float t = Mathf.Sqrt(2 * (Mathf.Max(0, height - BodyRadius) + distance * slope) / Gravity);
            return (heading + Vector3.up * slope) * (distance / t);
        }

        public void Scatter(Vector3 center)
        {
            if (!Sausage) return;
            for (int i = 0; i < Count; i++)
            {
                Vector3 radial = Quaternion.Euler(0, 360f * i / Count, 0) * Vector3.forward;
                var item = Instantiate(Sausage, center + Vector3.up * .2f, Random.rotation);
                item.Launch((radial + Vector3.up * Random.Range(.4f, 1.9f)).normalized *
                    Random.Range(.65f, 1.3f) * SausageSpeed, SausageLifetime);
            }
        }
    }
}
