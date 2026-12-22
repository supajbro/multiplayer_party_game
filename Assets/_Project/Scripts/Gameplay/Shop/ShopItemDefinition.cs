using UnityEngine;

namespace CouchGuys.Gameplay.Shop
{
    public enum ShopItemCategory
    {
        Vehicle,
        Weapon,
        Equipment,
        PlayerUpgrade,
        Cosmetic,
        FlameCouch
    }

    /// <summary>Display and transaction data for one repeatable shop purchase.</summary>
    [CreateAssetMenu(fileName = "ShopItem", menuName = "Couch Guys/Shop/Item")]
    public sealed class ShopItemDefinition : ScriptableObject
    {
        [SerializeField] private string m_itemId = "new_item";
        [SerializeField] private string m_displayName = "New Item";
        [SerializeField, TextArea(2, 4)] private string m_description;
        [SerializeField, Min(0)] private int m_price;
        [SerializeField] private ShopItemCategory m_category;
        [SerializeField] private Sprite m_icon;
        [SerializeField] private Sprite m_slotIcon;
        [SerializeField] private ShopPurchaseBehaviour m_purchaseBehaviour;

        public string ItemId => m_itemId;
        public string DisplayName => HealingSettings != null ? HealingSettings.DisplayName : m_displayName;
        public string Description => m_description;
        public string ShopSummary => HealingSettings != null
            ? $"Restores {HealingSettings.HealingPercentage:0.#}% of max health" : m_description;
        private CouchGuys.Gameplay.Healing.HealingItemSettings HealingSettings => m_purchaseBehaviour as CouchGuys.Gameplay.Healing.HealingItemSettings;
        public int Price => HealingSettings != null ? HealingSettings.PurchasePrice : m_price;
        public ShopItemCategory Category => m_category;
        public Sprite Icon => m_icon != null ? m_icon : HealingSettings != null ? HealingSettings.Icon : null;
        public Sprite SlotIcon => m_slotIcon;
        public int InventoryId
        {
            get
            {
                if (m_purchaseBehaviour is WeaponPurchaseBehaviour weapon) return (int)weapon.WeaponType;
                if (HealingSettings == null) return -1;
                return CouchGuys.Gameplay.Healing.HealingItemCatalogue.Load()?.IdOf(HealingSettings) ?? -1;
            }
        }
        public ShopPurchaseBehaviour PurchaseBehaviour => m_purchaseBehaviour;

        private void OnValidate()
        {
            m_itemId = string.IsNullOrWhiteSpace(m_itemId) ? name : m_itemId.Trim();
            m_price = Mathf.Max(0, m_price);
        }
    }
}
