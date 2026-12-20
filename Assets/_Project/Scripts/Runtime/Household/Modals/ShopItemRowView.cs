using System;
using System.Collections.Generic;
using StockSim.Core.Household;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household.Modals
{
    public sealed class ShopItemRowView : MonoBehaviour
    {
        [SerializeField] private Image backgroundImage;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Image categoryBadgeImage;
        [SerializeField] private TMP_Text categoryBadgeText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text effectsText;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private Button buyButton;
        [SerializeField] private Image buyButtonBg;
        [SerializeField] private TMP_Text buyButtonLabel;

        public string ItemId { get; private set; }
        public Button BuyButton => buyButton;

        public void Bind(
            ShopItemDefinition item,
            bool isAlternateRow,
            bool isOwned,
            bool canAfford,
            Action<string> onBuyClicked)
        {
            if (item == null) return;
            ItemId = item.ItemId;

            if (backgroundImage != null)
            {
                backgroundImage.color = isAlternateRow ? InvestorProTheme.CardRowOdd : InvestorProTheme.CardRowEven;
            }
            if (titleText != null)
            {
                titleText.text = item.IsOneTime ? $"{item.DisplayName}  [One-Time]" : item.DisplayName;
            }
            if (descriptionText != null)
            {
                descriptionText.text = item.Description;
            }
            if (effectsText != null)
            {
                effectsText.text = BuildEffectsSummary(item);
            }
            if (priceText != null)
            {
                priceText.text = InvestorProTheme.FormatCurrency(item.PriceUsd);
            }

            ApplyCategoryBadge(item.Category);

            if (buyButton != null)
            {
                buyButton.onClick.RemoveAllListeners();
                buyButton.onClick.AddListener(() => onBuyClicked?.Invoke(ItemId));
            }

            RefreshState(isOwned, canAfford, item.PriceUsd);
        }

        public void RefreshState(bool isOwned, bool canAfford, double priceUsd)
        {
            bool interactable = !isOwned && canAfford;
            if (buyButton != null) buyButton.interactable = interactable;

            if (buyButtonBg != null)
            {
                buyButtonBg.color = isOwned
                    ? InvestorProTheme.TabActive
                    : (canAfford ? InvestorProTheme.BuyGreenBg : InvestorProTheme.CardSlateAlt);
            }
            if (buyButtonLabel != null)
            {
                buyButtonLabel.text = isOwned
                    ? "Owned"
                    : (canAfford ? "Buy" : $"Need {InvestorProTheme.FormatCurrency(priceUsd)}");
            }
            if (priceText != null)
            {
                priceText.color = isOwned
                    ? InvestorProTheme.PositiveGreen
                    : (canAfford ? InvestorProTheme.TextPrimary : InvestorProTheme.NegativeRed);
            }
        }

        private void ApplyCategoryBadge(ShopItemCategory category)
        {
            string label;
            Color bg;
            Color fg;
            switch (category)
            {
                case ShopItemCategory.GiftWife:
                    label = "Gift: Wife";
                    bg = InvestorProTheme.BadgeSteadyBg;
                    fg = InvestorProTheme.BadgeSteadyText;
                    break;
                case ShopItemCategory.GiftDaughter:
                    label = "Gift: Daughter";
                    bg = InvestorProTheme.BadgeRiskyBg;
                    fg = InvestorProTheme.BadgeRiskyText;
                    break;
                default:
                    label = "Home Upgrade";
                    bg = InvestorProTheme.BadgeSafeBg;
                    fg = InvestorProTheme.BadgeSafeText;
                    break;
            }

            if (categoryBadgeImage != null) categoryBadgeImage.color = bg;
            if (categoryBadgeText != null)
            {
                categoryBadgeText.text = label;
                categoryBadgeText.color = fg;
            }
        }

        private static string BuildEffectsSummary(ShopItemDefinition item)
        {
            var parts = new List<string>(4);
            if (item.FatherMoodBoost != 0) parts.Add($"{(item.FatherMoodBoost > 0 ? "+" : "")}{item.FatherMoodBoost}% Father");
            if (item.WifeMoodBoost != 0) parts.Add($"{(item.WifeMoodBoost > 0 ? "+" : "")}{item.WifeMoodBoost}% Wife");
            if (item.DaughterMoodBoost != 0) parts.Add($"{(item.DaughterMoodBoost > 0 ? "+" : "")}{item.DaughterMoodBoost}% Daughter");
            if (item.DailyMoodDecayReduction > 0) parts.Add($"-{item.DailyMoodDecayReduction}%/day Decay");
            return parts.Count > 0 ? string.Join("  |  ", parts) : "Household Comfort";
        }
    }
}
