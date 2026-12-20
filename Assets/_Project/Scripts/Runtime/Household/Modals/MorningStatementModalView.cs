using System;
using System.Globalization;
using System.Text;
using StockSim.Core.Household;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household.Modals
{
    public sealed class MorningStatementModalView : MonoBehaviour
    {
        [Header("Text Elements")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text dateSubtitleText;
        [SerializeField] private TMP_Text statementBodyText;
        [SerializeField] private TMP_Text balancesFooterText;
        [SerializeField] private GameObject alertBanner;
        [SerializeField] private TMP_Text alertBannerText;

        [Header("Actions")]
        [SerializeField] private Button continueButton;
        [SerializeField] private Button backdropButton;

        private MarketSessionController _session;
        private Action _onContinue;

        public bool IsOpen => gameObject.activeSelf;
        public Button ContinueButton => continueButton;

        public void Initialize(MarketSessionController session, Action onContinue)
        {
            _session = session;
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

        public static bool ShouldDisplayFor(SleepRolloverSummary summary)
        {
            if (summary == null) return false;
            if (summary.WasAutoSleep) return true;
            if (summary.BillEvent != null) return true;
            if (summary.EmiEvent != null) return true;
            if (summary.NewDate.Day == 1 && summary.Dividends != null && summary.Dividends.TotalPayoutUsd > 0.0d) return true;
            return false;
        }

        public void Open(SleepRolloverSummary summary)
        {
            if (summary == null) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Populate(summary);
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        private void Populate(SleepRolloverSummary summary)
        {
            string dateLabel = summary.NewDate.ToString("ddd, MMM dd, yyyy", CultureInfo.InvariantCulture);

            if (titleText != null)
            {
                titleText.text = summary.WasAutoSleep && summary.BillEvent == null && summary.EmiEvent == null
                    ? "11:00 PM CURFEW - NEXT MORNING"
                    : "MORNING HOUSEHOLD STATEMENT";
            }

            if (dateSubtitleText != null)
            {
                dateSubtitleText.text = $"{dateLabel}  |  6:00 AM  (Day {summary.NewDayNumber})";
            }

            var body = new StringBuilder();
            var alert = new StringBuilder();

            if (summary.WasAutoSleep)
            {
                body.AppendLine("It got late (11:00 PM curfew) and you headed to bed for the night.");
            }

            if (summary.Dividends != null && (summary.Dividends.TotalPayoutUsd > 0.0d || summary.NewDate.Day == 1))
            {
                if (summary.Dividends.TotalPayoutUsd > 0.0d)
                {
                    body.AppendLine($"Safe-Stock Dividends Credited (1st):  +{InvestorProTheme.FormatCurrency(summary.Dividends.TotalPayoutUsd)}");
                }
                else
                {
                    body.AppendLine("Safe-Stock Dividends (1st):  $0.00 (no Safe dividend shares held).");
                }
            }

            if (summary.BillEvent != null)
            {
                MonthlyBillEvent bill = summary.BillEvent;
                if (bill.Paid)
                {
                    body.AppendLine($"Monthly Household Bills (5th):  -{InvestorProTheme.FormatCurrency(bill.BillAmountUsd)}  [PAID]");
                }
                else
                {
                    body.AppendLine($"Monthly Household Bills (5th):  {InvestorProTheme.FormatCurrency(bill.BillAmountUsd)}  [OVERDUE]");
                    int maxMissed = _session != null && _session.IsInitialized ? _session.Session.Settings.MaxMissedBillsBeforeDefeat : 2;
                    alert.AppendLine($"MISSED BILL WARNING ({bill.ConsecutiveMissedBills}/{maxMissed} before Eviction)  |  Mood -{bill.MoodPenaltyApplied}%  |  Pay overdue bill in Home.");
                }
            }

            if (summary.EmiEvent != null)
            {
                MonthlyEmiEvent emi = summary.EmiEvent;
                if (emi.Paid)
                {
                    body.AppendLine($"Medical Loan 4% EMI (25th):  -{InvestorProTheme.FormatCurrency(emi.EmiAmountUsd)}  [PAID]");
                }
                else
                {
                    body.AppendLine($"Medical Loan 4% EMI (25th):  {InvestorProTheme.FormatCurrency(emi.EmiAmountUsd)}  [OVERDUE]");
                    int maxMissed = _session != null && _session.IsInitialized ? _session.Session.Settings.MaxMissedEmisBeforeDefeat : 2;
                    alert.AppendLine($"MISSED EMI WARNING ({emi.ConsecutiveMissedEmis}/{maxMissed} before Loan Default)  |  Mood -{emi.MoodPenaltyApplied}%  |  Pay overdue EMI in Home.");
                }
            }

            body.AppendLine($"Overnight Family Mood Decay:  -{summary.EffectiveMoodDecayApplied}% per member");

            if (statementBodyText != null)
            {
                statementBodyText.text = body.ToString().Trim();
            }

            string alertStr = alert.ToString().Trim();
            bool hasAlert = !string.IsNullOrEmpty(alertStr);
            if (alertBanner != null) alertBanner.SetActive(hasAlert);
            if (alertBannerText != null && hasAlert)
            {
                alertBannerText.text = alertStr;
            }

            if (balancesFooterText != null && _session != null && _session.IsInitialized)
            {
                var fin = _session.Session.Financials;
                var mood = _session.Session.FamilyMood;
                balancesFooterText.text =
                    $"New Cash: {InvestorProTheme.FormatCurrency(fin.AvailableCash)}    |    Loan: {InvestorProTheme.FormatCurrency(fin.OutstandingLoan)}    |    Family Mood: {mood.CombinedMood}%";
            }
        }
    }
}
