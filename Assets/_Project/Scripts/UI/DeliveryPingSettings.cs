using UnityEngine;

namespace CouchGuys.UI
{
    [CreateAssetMenu(menuName = "Couch Guys/UI/Delivery Pings")]
    public sealed class DeliveryPingSettings : ScriptableObject
    {
        [SerializeField] private DeliveryHouseArrow m_arrowPrefab;
        public DeliveryHouseArrow ArrowPrefab => m_arrowPrefab;
    }
}
