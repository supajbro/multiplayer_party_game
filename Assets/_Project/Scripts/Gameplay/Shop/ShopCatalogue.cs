using System;
using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.Gameplay.Shop
{
    [CreateAssetMenu(fileName = "ShopCatalogue", menuName = "Couch Guys/Shop/Catalogue")]
    public sealed class ShopCatalogue : ScriptableObject
    {
        [SerializeField] private ShopItemDefinition[] m_items = Array.Empty<ShopItemDefinition>();
        [Tooltip("Loot-only definitions used for inventory icons and recycling values; unavailable for purchase.")]
        [SerializeField] private ShopItemDefinition[] m_lootItems = Array.Empty<ShopItemDefinition>();

        public IReadOnlyList<ShopItemDefinition> Items => m_items;

        public ShopItemDefinition FindInventoryItem(int inventoryId)
        {
            if (inventoryId < 0) return null;
            if (m_items != null)
                foreach (var item in m_items)
                    if (item != null && item.InventoryId == inventoryId) return item;
            if (m_lootItems != null)
                foreach (var item in m_lootItems)
                    if (item != null && item.InventoryId == inventoryId) return item;
            return null;
        }

        public ShopItemDefinition Find(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId) || m_items == null) return null;
            if (itemId == "van_light" || itemId == "truck_light") itemId = "truck"; // Existing saves/purchase requests.
            for (int index = 0; index < m_items.Length; index++)
            {
                ShopItemDefinition item = m_items[index];
                if (item != null && string.Equals(item.ItemId, itemId, StringComparison.Ordinal))
                    return item;
            }
            return null;
        }

        private void OnValidate()
        {
            HashSet<string> ids = new(StringComparer.Ordinal);
            if (m_items == null) return;
            foreach (ShopItemDefinition item in m_items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.ItemId)) continue;
                if (!ids.Add(item.ItemId))
                    Debug.LogError($"Duplicate shop item ID '{item.ItemId}' in {name}.", this);
            }
        }
    }
}
