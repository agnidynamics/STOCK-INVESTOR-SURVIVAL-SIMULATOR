using System;
using System.Collections.Generic;
using StockSim.Core.Household;
using UnityEngine;

namespace StockSim.Data
{
    /// <summary>
    /// Serializable shop entry kept strictly decoupled from 3D room/character references
    /// so items work identically in the temporary house and final 1BHK scene.
    /// </summary>
    [Serializable]
    public sealed class ShopCatalogEntry
    {
        public string itemId;
        public string displayName;
        [TextArea(2, 3)]
        public string description;
        public ShopItemCategory category;
        public double priceUsd;
        public bool isOneTime;
        public int fatherMoodBoost;
        public int wifeMoodBoost;
        public int daughterMoodBoost;
        public int dailyMoodDecayReduction;

        public ShopItemDefinition ToCore()
        {
            return new ShopItemDefinition(
                itemId,
                displayName,
                description,
                category,
                priceUsd,
                isOneTime,
                fatherMoodBoost,
                wifeMoodBoost,
                daughterMoodBoost,
                dailyMoodDecayReduction);
        }
    }

    [CreateAssetMenu(fileName = "ShopCatalogDatabase", menuName = "StockSim/Data/Shop Catalog Database")]
    public sealed class ShopCatalogDatabase : ScriptableObject
    {
        [SerializeField] private List<ShopCatalogEntry> items = new List<ShopCatalogEntry>();

        public IReadOnlyList<ShopCatalogEntry> Items => items;

        public List<ShopItemDefinition> ToCoreDefinitions()
        {
            var result = new List<ShopItemDefinition>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null)
                {
                    result.Add(items[i].ToCore());
                }
            }
            return result;
        }

        public void PopulateDemoStarterItems()
        {
            items.Clear();
            List<ShopItemDefinition> defaults = HouseholdSurvivalService.CreateDefaultStarterCatalog();
            for (int i = 0; i < defaults.Count; i++)
            {
                ShopItemDefinition d = defaults[i];
                items.Add(new ShopCatalogEntry
                {
                    itemId = d.ItemId,
                    displayName = d.DisplayName,
                    description = d.Description,
                    category = d.Category,
                    priceUsd = d.PriceUsd,
                    isOneTime = d.IsOneTime,
                    fatherMoodBoost = d.FatherMoodBoost,
                    wifeMoodBoost = d.WifeMoodBoost,
                    daughterMoodBoost = d.DaughterMoodBoost,
                    dailyMoodDecayReduction = d.DailyMoodDecayReduction
                });
            }
        }
    }
}
