using System;
using System.Globalization;
using System.Text;
using StockSim.Core.Clock;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household.Modals
{
    public sealed class SleepModalView : MonoBehaviour
    {
        [Header("Text Elements")]
        [SerializeField] private TMP_Text promptQuestionText;
        [SerializeField] private TMP_Text transitionDatesText;
        [SerializeField] private TMP_Text moodDecayPreviewText;
        [SerializeField] private GameObject milestoneBanner;
        [SerializeField] private TMP_Text milestoneBannerText;
        [SerializeField] private GameObject warningBanner;
        [SerializeField] private TMP_Text warningBannerText;

        [Header("Actions")]
        [SerializeField] private Button confirmSleepButton;
        [SerializeField] private TMP_Text confirmSleepLabel;
        [SerializeField] private Button cancelButton;
        [SerializeField] private TMP_Text cancelLabel;
        [SerializeField] private Button backdropButton;

        private MarketSessionController _session;
        private Action _onConfirmSleep;
        private Action _onCancel;

        public bool IsOpen => gameObject.activeSelf;
        public string PromptQuestionText => promptQuestionText != null ? promptQuestionText.text : string.Empty;
        public Button ConfirmSleepButton => confirmSleepButton;
        public Button CancelButton => cancelButton;

        public void Initialize(MarketSessionController session, Action onConfirmSleep, Action onCancel)
        {
            _session = session;
            _onConfirmSleep = onConfirmSleep;
            _onCancel = onCancel;

            if (confirmSleepButton != null)
            {
                confirmSleepButton.onClick.RemoveAllListeners();
                confirmSleepButton.onClick.AddListener(() => _onConfirmSleep?.Invoke());
            }
            if (cancelButton != null)
            {
                cancelButton.onClick.RemoveAllListeners();
                cancelButton.onClick.AddListener(() => _onCancel?.Invoke());
            }
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveAllListeners();
                backdropButton.onClick.AddListener(() => _onCancel?.Invoke());
            }

            Close();
        }

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (_session == null || !_session.IsInitialized) return;

            var sim = _session.Session;
            DateTime today = sim.Clock.CurrentDate;
            DateTime tomorrow = today.AddDays(1).Date;

            if (promptQuestionText != null)
            {
                promptQuestionText.text = "Do you want to sleep till tomorrow 6am?";
            }
            if (confirmSleepLabel != null)
            {
                confirmSleepLabel.text = "Yes";
            }
            if (cancelLabel != null)
            {
                cancelLabel.text = "No";
            }

            if (transitionDatesText != null)
            {
                string todayStr = today.ToString("ddd, MMM dd", CultureInfo.InvariantCulture);
                string tomorrowStr = tomorrow.ToString("ddd, MMM dd", CultureInfo.InvariantCulture);
                transitionDatesText.text = $"{todayStr} ({_session.GetFormattedTime()})   ->   {tomorrowStr}, 6:00 AM";
            }

            int baseDecay = sim.Settings.DailyMoodDecay;
            int reduction = sim.Survival.GetTotalComfortDecayReduction();
            int netDecay = Math.Max(0, baseDecay - reduction);
            if (moodDecayPreviewText != null)
            {
                moodDecayPreviewText.text = reduction > 0
                    ? $"Overnight Family Mood Decay: -{netDecay}% per person  (Base -{baseDecay}%, Home Comfort +{reduction}%)"
                    : $"Overnight Family Mood Decay: -{netDecay}% per person";
            }

            // Tomorrow milestone amber callout (1st Dividends, 5th Bills, 25th EMI)
            var sb = new StringBuilder();
            if (tomorrow.Day == 1)
            {
                double estDiv = _session.GetEstimatedMonthlyDividends();
                sb.AppendLine($"1st of Month Tomorrow: Safe-Stock Dividends pay out (+{InvestorProTheme.FormatCurrency(estDiv)} est.).");
                if (sim.Clock.DayNumber >= 1 && !sim.SurvivalState.DemoMilestoneReached)
                {
                    sb.AppendLine("Month-1 Demo Milestone completes upon waking!");
                }
            }
            if (tomorrow.Day == 5)
            {
                sb.AppendLine($"5th of Month Tomorrow: Monthly Household Bills due (~${sim.Settings.MonthlyBillMinUsd:N0} - ${sim.Settings.MonthlyBillMaxUsd:N0}).");
            }
            if (tomorrow.Day == 25 && sim.Financials.OutstandingLoan > 0.0d)
            {
                double emiEst = Math.Round(sim.Financials.OutstandingLoan * sim.Settings.MonthlyLoanInterestRate, 2);
                sb.AppendLine($"25th of Month Tomorrow: 4% Medical Loan EMI auto-deducts ({InvestorProTheme.FormatCurrency(emiEst)}).");
            }

            string milestoneText = sb.ToString().Trim();
            bool hasMilestone = !string.IsNullOrEmpty(milestoneText);
            if (milestoneBanner != null) milestoneBanner.SetActive(hasMilestone);
            if (milestoneBannerText != null && hasMilestone)
            {
                milestoneBannerText.text = milestoneText;
            }

            if (warningBanner != null && warningBannerText != null)
            {
                if (sim.Clock.IsWeekend)
                {
                    warningBanner.SetActive(true);
                    warningBannerText.text = "Weekend: Market is closed. Sleep anytime to skip straight to tomorrow morning.";
                    warningBannerText.color = InvestorProTheme.AccentCyanBright;
                }
                else if (sim.Clock.IsMarketOpen)
                {
                    warningBanner.SetActive(true);
                    warningBannerText.text = "Heads up: The stock market is currently open! Sleeping now closes today's trading session at 4:00 PM.";
                    warningBannerText.color = InvestorProTheme.WarningAmber;
                }
                else if (sim.Clock.InGameSeconds < GameClock.MarketOpenSeconds)
                {
                    warningBanner.SetActive(true);
                    warningBannerText.text = "Market opens at 10:00 AM today. Sleeping now advances through today's closing bell to tomorrow morning.";
                    warningBannerText.color = InvestorProTheme.WarningAmber;
                }
                else
                {
                    warningBanner.SetActive(false);
                }
            }
        }
    }
}
