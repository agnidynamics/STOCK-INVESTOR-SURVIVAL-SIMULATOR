using System;
using StockSim.Core.Household;
using StockSim.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household.Modals
{
    /// <summary>
    /// Photo card modal displayed after choosing a Weekend Outing (GDD §15.1).
    /// </summary>
    public sealed class WeekendOutingModalView : MonoBehaviour
    {
        [SerializeField] private TMP_Text badgeText;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Image photoImage;
        [SerializeField] private TMP_Text captionText;
        [SerializeField] private TMP_Text summaryText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text moodDeltasText;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button backdropButton;

        private Action _onContinue;

        public bool IsOpen => gameObject.activeSelf;
        public Button ContinueButton => continueButton;
        public TMP_Text TitleText => titleText;
        public TMP_Text MoodDeltasText => moodDeltasText;

        public void Initialize(Action onContinue)
        {
            _onContinue = onContinue;
            if (continueButton != null)
            {
                continueButton.onClick.RemoveAllListeners();
                continueButton.onClick.AddListener(() => _onContinue?.Invoke());
            }
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveAllListeners();
                backdropButton.onClick.AddListener(() => _onContinue?.Invoke());
            }
            Close();
        }

        public void Open(WeekendOutingResult result, OutingPhotoCatalog catalog)
        {
            if (result == null) return;

            WeekendOutingDefinition def = HouseholdSurvivalService.GetOutingDefinition(result.Tier);
            OutingPhotoEntry photoEntry = catalog != null ? catalog.GetEntry(result.Tier, result.SelectedPhotoIndex) : null;

            if (badgeText != null) badgeText.text = "WEEKEND MEMORY";
            if (titleText != null) titleText.text = def.DisplayName;

            if (photoImage != null)
            {
                if (photoEntry != null && photoEntry.PhotoSprite != null)
                {
                    photoImage.sprite = photoEntry.PhotoSprite;
                    photoImage.color = Color.white;
                }
                else
                {
                    photoImage.sprite = null;
                    photoImage.color = GetFallbackTint(result.Tier);
                }
            }

            if (captionText != null)
            {
                captionText.text = photoEntry != null && !string.IsNullOrEmpty(photoEntry.Caption)
                    ? photoEntry.Caption
                    : $"{def.DisplayName} (Photo #{result.SelectedPhotoIndex + 1})";
            }

            if (summaryText != null)
            {
                summaryText.text = photoEntry != null && !string.IsNullOrEmpty(photoEntry.Subtitle)
                    ? photoEntry.Subtitle
                    : def.Summary;
            }

            if (costText != null)
            {
                costText.text = $"Spent: -${result.CostUsd:N2}  |  Full Day -> Tomorrow 6:00 AM";
            }

            if (moodDeltasText != null)
            {
                moodDeltasText.text =
                    $"Father +{result.FatherDelta}   |   Wife +{result.WifeDelta}   |   Daughter +{result.DaughterDelta}";
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        private static Color GetFallbackTint(WeekendOutingTier tier)
        {
            switch (tier)
            {
                case WeekendOutingTier.ParkAndIceCream: return new Color(0.24f, 0.56f, 0.44f, 1f);
                case WeekendOutingTier.MovieAndDinner: return new Color(0.28f, 0.30f, 0.58f, 1f);
                case WeekendOutingTier.ShoppingMallAndTreat: return new Color(0.56f, 0.36f, 0.48f, 1f);
                default: return new Color(0.25f, 0.40f, 0.55f, 1f);
            }
        }
    }
}
