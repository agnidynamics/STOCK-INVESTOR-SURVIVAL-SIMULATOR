using System;
using StockSim.Core.Household;
using StockSim.Core.Market;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household.Modals
{
    /// <summary>
    /// Non-dismissible Daughter &lt;55% interruption modal offering the 3 required choices (SDD v1.3 §8.3):
    /// Buy Her a Toy ($25, 0 min), Hug Her (5 min, 2h calm), or Play With Her (1 hr, +5 mood).
    /// </summary>
    public sealed class DaughterInterruptionModalView : MonoBehaviour
    {
        [Header("Content")]
        [SerializeField] private TMP_Text badgeText;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text moodText;
        [SerializeField] private TMP_Text requestText;
        [SerializeField] private TMP_Text feedbackText;

        [Header("3 Choice Buttons")]
        [SerializeField] private Button buyToyButton;
        [SerializeField] private TMP_Text buyToyLabel;
        [SerializeField] private TMP_Text buyToyHintText;

        [SerializeField] private Button hugButton;
        [SerializeField] private TMP_Text hugLabel;
        [SerializeField] private TMP_Text hugHintText;

        [SerializeField] private Button playButton;
        [SerializeField] private TMP_Text playLabel;
        [SerializeField] private TMP_Text playHintText;

        private MarketSessionController _session;
        private Action<DaughterInterruptionChoice> _onChoiceSelected;

        public bool IsOpen => gameObject.activeSelf;
        public Button BuyToyButton => buyToyButton;
        public Button HugButton => hugButton;
        public Button PlayButton => playButton;
        public TMP_Text MoodText => moodText;
        public TMP_Text FeedbackText => feedbackText;

        public void Initialize(MarketSessionController session, Action<DaughterInterruptionChoice> onChoiceSelected)
        {
            _session = session;
            _onChoiceSelected = onChoiceSelected;

            WireButton(buyToyButton, () => _onChoiceSelected?.Invoke(DaughterInterruptionChoice.BuyToy));
            WireButton(hugButton, () => _onChoiceSelected?.Invoke(DaughterInterruptionChoice.Hug));
            WireButton(playButton, () => _onChoiceSelected?.Invoke(DaughterInterruptionChoice.Play));

            Close();
        }

        public void Open(DaughterInterruptionEvent evt)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh(evt);
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void Refresh(DaughterInterruptionEvent evt = null)
        {
            if (_session == null || !_session.IsInitialized) return;
            var sim = _session.Session;
            var settings = sim.Settings;
            int mood = evt != null ? evt.DaughterMood : sim.FamilyMood.Daughter;
            string tier = FamilyAndBillsModalView.GetMoodTierLabel(mood);

            if (badgeText != null) badgeText.text = "FAMILY INTERRUPTION";
            if (titleText != null) titleText.text = "Your Daughter Needs You";
            if (moodText != null)
            {
                moodText.text = $"Daughter Mood: {mood}% ({tier})";
                moodText.color = mood < 25 ? InvestorProTheme.NegativeRed : InvestorProTheme.WarningAmber;
            }
            if (requestText != null)
            {
                requestText.text = evt != null && !string.IsNullOrEmpty(evt.RequestMessage)
                    ? $"\"{evt.RequestMessage}\""
                    : "\"Daddy, can we play? Or can you buy me a toy?\"";
            }

            // Choice 1: Buy Toy
            double toyCost = MathUtil.Round2(settings.DaughterToyCostUsd);
            bool canAffordToy = sim.Financials.AvailableCash + 1e-9d >= toyCost;
            if (buyToyButton != null) buyToyButton.interactable = canAffordToy;
            if (buyToyLabel != null) buyToyLabel.text = $"Buy Her a Toy (${toyCost:0})";
            if (buyToyHintText != null)
            {
                if (canAffordToy)
                {
                    buyToyHintText.text = $"0 min lost  |  +{settings.DaughterToyMoodBoost} Daughter mood  |  Calm {settings.DaughterToyCalmHours:0} hrs";
                    buyToyHintText.color = InvestorProTheme.PositiveGreen;
                }
                else
                {
                    buyToyHintText.text = "Not enough cash";
                    buyToyHintText.color = InvestorProTheme.NegativeRed;
                }
            }

            // Choice 2: Hug Her
            if (hugButton != null) hugButton.interactable = true;
            if (hugLabel != null) hugLabel.text = $"Hug Her ({settings.DaughterHugTimeMinutes} min)";
            if (hugHintText != null)
            {
                hugHintText.text = $"$0  |  +{settings.DaughterHugTimeMinutes} min  |  +{settings.DaughterHugMoodBoost} mood  |  Calm {settings.DaughterHugCalmHours:0} hrs";
                hugHintText.color = InvestorProTheme.AccentCyanBright;
            }

            // Choice 3: Play With Her
            if (playButton != null) playButton.interactable = true;
            if (playLabel != null) playLabel.text = $"Play With Her ({settings.DaughterPlayInterruptTimeMinutes / 60} hr)";
            if (playHintText != null)
            {
                playHintText.text = $"$0  |  +{settings.DaughterPlayInterruptTimeMinutes} min  |  +{settings.DaughterPlayInterruptMoodBoost} Daughter mood  |  Calm {settings.DaughterPlayInterruptCalmHours:0} hrs";
                playHintText.color = InvestorProTheme.PositiveGreen;
            }

            if (feedbackText != null)
            {
                feedbackText.text = "Choose how to respond to continue.";
                feedbackText.color = InvestorProTheme.TextMuted;
            }
        }

        private static void WireButton(Button btn, Action callback)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => callback?.Invoke());
        }
    }
}
