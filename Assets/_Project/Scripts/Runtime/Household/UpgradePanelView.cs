using SISS.UI.HUD;
using StockSim.Data;
using StockSim.Runtime.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Clean dark-navy modal displaying equipment upgrade tiers, preview image, cost, mood boost, and Purchase/Close buttons.
    /// </summary>
    public sealed class UpgradePanelView : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private PlayerInteractionCoordinator coordinator;
        [SerializeField] private PlayerHudController hudController;
        [SerializeField] private HouseholdStateBridge householdState;

        [Header("UI Elements")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text tierBadgeText;
        [SerializeField] private UnityEngine.UI.Image equipmentPreviewImage;
        [SerializeField] private TMP_Text nextTierNameText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text moodBonusText;
        [SerializeField] private TMP_Text availableCashText;
        [SerializeField] private UnityEngine.UI.Button purchaseButton;
        [SerializeField] private TMP_Text purchaseButtonLabel;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        private UpgradeableObject _currentTarget;

        private void Awake()
        {
            if (purchaseButton != null)
            {
                purchaseButton.onClick.AddListener(HandlePurchaseClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(HandleCloseClicked);
            }

            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (purchaseButton != null) purchaseButton.onClick.RemoveListener(HandlePurchaseClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
        }

        public void OpenForTarget(UpgradeableObject target)
        {
            if (target == null || target.Catalog == null)
            {
                return;
            }

            _currentTarget = target;
            coordinator?.NotifyModalOpened();
            gameObject.SetActive(true);
            RefreshView();
        }

        public void ClosePanel()
        {
            if (!gameObject.activeSelf)
            {
                return;
            }

            _currentTarget = null;
            gameObject.SetActive(false);
            coordinator?.NotifyModalClosed();
        }

        private void RefreshView()
        {
            if (_currentTarget == null || _currentTarget.Catalog == null)
            {
                return;
            }

            UpgradeItemData catalog = _currentTarget.Catalog;
            int currentIdx = _currentTarget.CurrentTierIndex;
            int totalTiers = catalog.Tiers.Count;
            bool hasNext = currentIdx + 1 < totalTiers;
            UpgradeTierEntry displayEntry = hasNext ? catalog.Tiers[currentIdx + 1] : catalog.Tiers[totalTiers - 1];

            if (titleText != null) titleText.text = $"{catalog.ItemDisplayName} Upgrade";
            if (tierBadgeText != null)
            {
                tierBadgeText.text = hasNext
                    ? $"Current: Tier {currentIdx + 1} of {totalTiers}  ->  Next: Tier {currentIdx + 2}"
                    : $"Max Level Reached (Tier {totalTiers} of {totalTiers})";
            }

            if (equipmentPreviewImage != null)
            {
                equipmentPreviewImage.sprite = displayEntry.equipmentImage;
                equipmentPreviewImage.enabled = displayEntry.equipmentImage != null;
            }

            if (nextTierNameText != null) nextTierNameText.text = displayEntry.tierName;
            if (descriptionText != null) descriptionText.text = displayEntry.description;

            int cash = householdState != null ? householdState.AvailableCash : 5000;
            if (availableCashText != null) availableCashText.text = $"Available Cash: ${cash:N0}";

            if (hasNext)
            {
                bool canAfford = cash >= displayEntry.upgradeCost;
                if (costText != null)
                {
                    costText.text = $"Upgrade Cost: ${displayEntry.upgradeCost:N0}";
                    costText.color = canAfford ? HudColorPalette.TextPrimary : HudColorPalette.LoanRed;
                }

                if (moodBonusText != null)
                {
                    moodBonusText.text = $"Family Mood Boost: +{displayEntry.moodBoostAllFamily} (All Members)";
                    moodBonusText.color = HudColorPalette.MoodHappy;
                }

                if (purchaseButton != null) purchaseButton.interactable = canAfford;
                if (purchaseButtonLabel != null)
                {
                    purchaseButtonLabel.text = canAfford
                        ? $"Upgrade (${displayEntry.upgradeCost:N0})"
                        : $"Insufficient Cash (${displayEntry.upgradeCost:N0})";
                }
            }
            else
            {
                if (costText != null)
                {
                    costText.text = "Top Tier Installed";
                    costText.color = HudColorPalette.MoodHappy;
                }

                if (moodBonusText != null)
                {
                    moodBonusText.text = "Maximum Household Comfort Active";
                    moodBonusText.color = HudColorPalette.MoodNeutral;
                }

                if (purchaseButton != null) purchaseButton.interactable = false;
                if (purchaseButtonLabel != null) purchaseButtonLabel.text = "Max Upgraded";
            }
        }

        private void HandlePurchaseClicked()
        {
            hudController?.PlayButtonClick();
            if (_currentTarget == null || !_currentTarget.CanUpgrade)
            {
                return;
            }

            UpgradeTierEntry nextTier = _currentTarget.NextTier;
            if (nextTier == null)
            {
                return;
            }

            if (householdState != null && !householdState.TrySpendCash(nextTier.upgradeCost))
            {
                RefreshView();
                return;
            }

            _currentTarget.ApplyUpgrade();
            if (householdState != null && nextTier.moodBoostAllFamily > 0)
            {
                householdState.ApplyMoodBoostAll(nextTier.moodBoostAllFamily);
                householdState.ShowSubtitle($"Upgraded to {nextTier.tierName}! Everyone loves the new TV.");
            }

            RefreshView();
        }

        private void HandleCloseClicked()
        {
            hudController?.PlayButtonClick();
            ClosePanel();
        }
    }
}
