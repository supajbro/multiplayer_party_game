using UnityEngine;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.ProceduralGeneration;

namespace CouchGuys.Water
{
    [RequireComponent(typeof(DeliveryDestination))]
    public sealed class IslandDelivery : MonoBehaviour
    {
        public DeliveryTier Tier;
        public Transform Shore;
        [Min(0)] public float CarryMetres;

        public DeliveryDestination Measure(Vector3 origin)
        {
            var destination = GetComponent<DeliveryDestination>();
            Vector3 drop = destination.DropPosition.position;
            float crossing = Vector3.Distance(origin, Shore.position);
            bool easy = Tier == DeliveryTier.Easy, hard = Tier == DeliveryTier.Hard;
            // Open-water estimates. There is no road graph or truck access here.
            destination.SetRouteMetrics(new DeliveryRouteMetrics(true, default, crossing,
                Vector3.Distance(origin, drop), drop.y - Shore.position.y, 0, 0, 0,
                CarryMetres, drop.y - Shore.position.y, easy ? 15 : hard ? 100 : 60,
                easy ? DeliveryDifficultyZone.Easy : hard ? DeliveryDifficultyZone.Final : DeliveryDifficultyZone.Medium,
                easy ? SuburbZone.Easy : hard ? SuburbZone.Outer : SuburbZone.Medium, drop.y, false));
            return destination;
        }
    }
}
