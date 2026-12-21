using System;
using System.Collections.Generic;
using StockSim.Core.Household;
using UnityEngine;

namespace StockSim.Data
{
    [Serializable]
    public sealed class OutingPhotoEntry
    {
        [SerializeField] private Sprite photoSprite;
        [SerializeField] private string caption;
        [SerializeField] private string subtitle;

        public Sprite PhotoSprite => photoSprite;
        public string Caption => caption;
        public string Subtitle => subtitle;

        public OutingPhotoEntry() { }

        public OutingPhotoEntry(Sprite photoSprite, string caption, string subtitle)
        {
            this.photoSprite = photoSprite;
            this.caption = caption ?? string.Empty;
            this.subtitle = subtitle ?? string.Empty;
        }
    }

    /// <summary>
    /// Decoupled ScriptableObject catalog holding photo cards for Weekend Outing tiers.
    /// Placeholder sprites can be swapped with final 2D artwork without code changes.
    /// </summary>
    [CreateAssetMenu(fileName = "OutingPhotoCatalog", menuName = "StockSim/Data/Outing Photo Catalog")]
    public sealed class OutingPhotoCatalog : ScriptableObject
    {
        [SerializeField] private List<OutingPhotoEntry> parkAndIceCreamPhotos = new List<OutingPhotoEntry>();
        [SerializeField] private List<OutingPhotoEntry> movieAndDinnerPhotos = new List<OutingPhotoEntry>();
        [SerializeField] private List<OutingPhotoEntry> shoppingMallPhotos = new List<OutingPhotoEntry>();

        public IReadOnlyList<OutingPhotoEntry> GetEntries(WeekendOutingTier tier)
        {
            switch (tier)
            {
                case WeekendOutingTier.ParkAndIceCream: return parkAndIceCreamPhotos;
                case WeekendOutingTier.MovieAndDinner: return movieAndDinnerPhotos;
                case WeekendOutingTier.ShoppingMallAndTreat: return shoppingMallPhotos;
                default: return parkAndIceCreamPhotos;
            }
        }

        public int GetPhotoCount(WeekendOutingTier tier)
        {
            IReadOnlyList<OutingPhotoEntry> list = GetEntries(tier);
            return (list != null && list.Count > 0) ? list.Count : 3;
        }

        public OutingPhotoEntry GetEntry(WeekendOutingTier tier, int index)
        {
            IReadOnlyList<OutingPhotoEntry> list = GetEntries(tier);
            if (list == null || list.Count == 0) return null;
            int safeIndex = Mathf.Abs(index) % list.Count;
            return list[safeIndex];
        }

        public void SetTierEntries(WeekendOutingTier tier, List<OutingPhotoEntry> entries)
        {
            List<OutingPhotoEntry> safe = entries ?? new List<OutingPhotoEntry>();
            switch (tier)
            {
                case WeekendOutingTier.ParkAndIceCream:
                    parkAndIceCreamPhotos = safe;
                    break;
                case WeekendOutingTier.MovieAndDinner:
                    movieAndDinnerPhotos = safe;
                    break;
                case WeekendOutingTier.ShoppingMallAndTreat:
                    shoppingMallPhotos = safe;
                    break;
            }
        }
    }
}
