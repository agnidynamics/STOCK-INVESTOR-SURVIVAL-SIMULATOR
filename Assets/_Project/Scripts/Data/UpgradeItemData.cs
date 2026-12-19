using System;
using System.Collections.Generic;
using UnityEngine;

namespace StockSim.Data
{
    [Serializable]
    public sealed class UpgradeTierEntry
    {
        public string tierName;
        [TextArea(2, 4)]
        public string description;
        public int upgradeCost;
        public int moodBoostAllFamily;
        public Sprite equipmentImage;
    }

    [CreateAssetMenu(fileName = "UpgradeItemCatalog", menuName = "StockSim/Household/Upgrade Item Catalog")]
    public sealed class UpgradeItemData : ScriptableObject
    {
        [SerializeField] private string itemId;
        [SerializeField] private string itemDisplayName;
        [SerializeField] private List<UpgradeTierEntry> tiers = new List<UpgradeTierEntry>();

        public string ItemId => itemId;
        public string ItemDisplayName => itemDisplayName;
        public IReadOnlyList<UpgradeTierEntry> Tiers => tiers;

        public void Configure(string id, string displayName, List<UpgradeTierEntry> entries)
        {
            itemId = id;
            itemDisplayName = displayName;
            tiers = entries ?? new List<UpgradeTierEntry>();
        }
    }
}
