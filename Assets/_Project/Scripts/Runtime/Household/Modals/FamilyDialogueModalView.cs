using System;
using StockSim.Core.Household;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household.Modals
{
    public sealed class FamilyDialogueModalView : MonoBehaviour
    {
        [Header("Header & Portrait")]
        [SerializeField] private TMP_Text speakerNameText;
        [SerializeField] private TMP_Text portraitInitialText;
        [SerializeField] private Image portraitBadgeImage;
        [SerializeField] private TMP_Text moodBadgeText;
        [SerializeField] private Image moodBadgeBg;
        [SerializeField] private TMP_Text loanProgressText;

        [Header("Dialogue & Feedback")]
        [SerializeField] private TMP_Text dialogueBodyText;
        [SerializeField] private TMP_Text feedbackText;

        [Header("Actions")]
        [SerializeField] private Button qualityTimeButton;
        [SerializeField] private TMP_Text qualityTimeLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropButton;

        private MarketSessionController _session;
        private FamilyRole _activeRole;
        private Action _onClose;
        private string _feedbackMessage = string.Empty;
        private bool _feedbackIsError;

        public bool IsOpen => gameObject.activeSelf;
        public Button QualityTimeButton => qualityTimeButton;
        public Button CloseButton => closeButton;

        public void Initialize(MarketSessionController session, Action onClose)
        {
            UnbindEvents();
            _session = session;
            _onClose = onClose;

            if (qualityTimeButton != null)
            {
                qualityTimeButton.onClick.RemoveAllListeners();
                qualityTimeButton.onClick.AddListener(HandleQualityTimeClicked);
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() => _onClose?.Invoke());
            }
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveAllListeners();
                backdropButton.onClick.AddListener(() => _onClose?.Invoke());
            }

            if (_session != null)
            {
                _session.OnFamilyMoodChanged += HandleLiveRefresh;
                _session.OnClockUpdated += HandleLiveRefresh;
            }

            Close();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        private void UnbindEvents()
        {
            if (_session != null)
            {
                _session.OnFamilyMoodChanged -= HandleLiveRefresh;
                _session.OnClockUpdated -= HandleLiveRefresh;
            }
        }

        public void Open(FamilyRole role)
        {
            _activeRole = role;
            _feedbackMessage = string.Empty;
            _feedbackIsError = false;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        private void HandleLiveRefresh()
        {
            if (IsOpen)
            {
                Refresh();
            }
        }

        private void HandleQualityTimeClicked()
        {
            if (_session == null || !_session.IsInitialized) return;
            FamilyMember member = _activeRole == FamilyRole.Wife ? FamilyMember.Wife : FamilyMember.Daughter;
            HouseholdActionResult res = _session.PassTimeWithFamily(member, _session.Session.Settings.FamilyTimeMinutesPerAction);
            _feedbackMessage = res.Message;
            _feedbackIsError = !res.Success;
            Refresh();
        }

        public void Refresh()
        {
            if (_session == null || !_session.IsInitialized) return;

            var sim = _session.Session;
            FamilyMember member = _activeRole == FamilyRole.Wife ? FamilyMember.Wife : FamilyMember.Daughter;
            int memberMood = sim.FamilyMood.GetMood(member);
            int combinedMood = sim.FamilyMood.CombinedMood;

            if (speakerNameText != null)
            {
                speakerNameText.text = _activeRole == FamilyRole.Wife ? "Wife" : "Daughter";
            }
            if (portraitInitialText != null)
            {
                portraitInitialText.text = _activeRole == FamilyRole.Wife ? "W" : "D";
            }
            if (portraitBadgeImage != null)
            {
                portraitBadgeImage.color = _activeRole == FamilyRole.Wife
                    ? InvestorProTheme.ChipActive
                    : new Color32(124, 62, 138, 255);
            }

            string tier = combinedMood >= 75 ? "Happy" : (combinedMood >= 35 ? "Worried" : "Critical");
            Color tierColor = combinedMood >= 75
                ? InvestorProTheme.PositiveGreen
                : (combinedMood >= 35 ? InvestorProTheme.WarningAmber : InvestorProTheme.NegativeRed);
            Color tierBg = combinedMood >= 75
                ? InvestorProTheme.BadgeSafeBg
                : (combinedMood >= 35 ? InvestorProTheme.BadgeSteadyBg : InvestorProTheme.BadgeRiskyBg);

            if (moodBadgeBg != null) moodBadgeBg.color = tierBg;
            if (moodBadgeText != null)
            {
                moodBadgeText.text = $"Mood: {memberMood}% ({tier})  |  Family Avg: {combinedMood}%";
                moodBadgeText.color = tierColor;
            }

            double startingLoan = Math.Max(1.0d, sim.Settings.StartingLoan);
            double remainingLoan = sim.Financials.OutstandingLoan;
            double repaidPct = Math.Clamp((startingLoan - remainingLoan) / startingLoan * 100.0d, 0.0d, 100.0d);
            if (loanProgressText != null)
            {
                loanProgressText.text = remainingLoan <= 0.001d
                    ? "Medical Loan: PAID OFF!"
                    : $"Medical Loan Left: {InvestorProTheme.FormatCurrency(remainingLoan)}  ({repaidPct:0}% paid off)";
            }

            if (dialogueBodyText != null)
            {
                dialogueBodyText.text = BuildDialogueLine(_activeRole, combinedMood, remainingLoan, startingLoan, sim.Financials.MissedBillCount, sim.Financials.MissedEmiCount);
            }

            HouseholdActionResult canSpend = sim.Survival.CanSpendFamilyTime(member);
            if (qualityTimeButton != null)
            {
                qualityTimeButton.interactable = canSpend.Success;
            }
            if (qualityTimeLabel != null)
            {
                int boost = sim.Settings.FamilyMoodBoostOnPassTime;
                int mins = sim.Settings.FamilyTimeMinutesPerAction;
                qualityTimeLabel.text = canSpend.Success
                    ? $"Spend Quality Time ({mins}m, +{boost}% Mood)"
                    : "Quality Time Spent Today";
            }

            if (feedbackText != null)
            {
                if (!string.IsNullOrEmpty(_feedbackMessage))
                {
                    feedbackText.text = _feedbackMessage;
                    feedbackText.color = _feedbackIsError ? InvestorProTheme.NegativeRed : InvestorProTheme.PositiveGreen;
                }
                else
                {
                    feedbackText.text = canSpend.Success
                        ? "Spending 1 hour together boosts both their mood and yours (once per day each)."
                        : "Come back tomorrow morning for more quality family time, or visit the Shop for gifts.";
                    feedbackText.color = InvestorProTheme.TextMuted;
                }
            }
        }

        private static string BuildDialogueLine(
            FamilyRole role,
            int mood,
            double remainingLoan,
            double startingLoan,
            int missedBills,
            int missedEmis)
        {
            bool loanPaid = remainingLoan <= 0.001d;
            double ratioLeft = remainingLoan / Math.Max(1.0d, startingLoan);

            if (role == FamilyRole.Wife)
            {
                if (loanPaid)
                {
                    return "\"I still can't believe it - the hospital balance is zero! You fought so hard for us every single day.\"";
                }
                if (mood < 35 || missedBills > 0 || missedEmis > 0)
                {
                    return "\"The overdue notices are piling up on the counter... Please tell me we can steady the house before things fall apart.\"";
                }
                if (mood >= 75)
                {
                    return ratioLeft < 0.5d
                        ? "\"Seeing that loan shrink below halfway gives me so much hope. Let's keep making smart, patient trades!\""
                        : "\"Morning coffee is warm, and the kids are doing well. Take your time at the terminal today - we believe in you.\"";
                }
                return ratioLeft < 0.75d
                    ? "\"It's tough balancing the bills and the EMI, though seeing the loan go down helps. Don't forget to take a breather with us.\""
                    : "\"Every 25th creeps up so fast with that 4% EMI. Let's look for steady stocks or pay down principal when we have extra cash.\"";
            }

            if (loanPaid)
            {
                return "\"Mom said the big hospital bill is all gone! Can we celebrate together tonight, Dad?\"";
            }
            if (mood < 35)
            {
                return "\"You look really tired, Dad... Everyone's been so quiet lately. Can we just sit together for a little while?\"";
            }
            if (mood >= 75)
            {
                return ratioLeft < 0.5d
                    ? "\"Look at my drawing of our family! You're always helping us out - I'm rooting for you, Dad!\""
                    : "\"Yay, Dad! Are you picking big companies on InvestorPro today? Don't forget we can hang out later!\"";
            }
            return "\"Hey Dad! I finished my homework early. Will you have a few minutes to hang out before bedtime?\"";
        }
    }
}
