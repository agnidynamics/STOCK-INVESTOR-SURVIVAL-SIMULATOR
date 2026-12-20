using System;
using System.Globalization;
using StockSim.Core.Household;
using StockSim.Core.Market;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household.Modals
{
    public sealed class HomeModalView : MonoBehaviour
    {
        [Header("Medical Loan Section")]
        [SerializeField] private TMP_Text loanPrincipalText;
        [SerializeField] private TMP_Text emiRateAndDueText;
        [SerializeField] private GameObject overdueEmiBanner;
        [SerializeField] private TMP_Text overdueEmiText;
        [SerializeField] private Button payOverdueEmiButton;

        [Header("Repay Principal Controls")]
        [SerializeField] private TMP_Text repayAmountValueText;
        [SerializeField] private TMP_Text repayCashPreviewText;
        [SerializeField] private TMP_Text repayLoanPreviewText;
        [SerializeField] private TMP_Text feedbackText;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private Button preset100Button;
        [SerializeField] private Button preset500Button;
        [SerializeField] private Button preset1000Button;
        [SerializeField] private Button presetMaxButton;
        [SerializeField] private Button confirmPaymentButton;

        [Header("Upcoming Bills & Dividends")]
        [SerializeField] private TMP_Text nextBillDueText;
        [SerializeField] private TMP_Text estDividendsText;
        [SerializeField] private GameObject overdueBillBanner;
        [SerializeField] private TMP_Text overdueBillText;
        [SerializeField] private Button payOverdueBillButton;

        [Header("Family Status")]
        [SerializeField] private TMP_Text combinedMoodText;
        [SerializeField] private TMP_Text memberMoodsText;
        [SerializeField] private TMP_Text moodDecaySummaryText;

        [Header("Footer / Close")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropButton;

        private MarketSessionController _session;
        private Action _onClose;
        private double _selectedRepayAmount = 100.0d;
        private string _lastFeedback = string.Empty;
        private bool _lastFeedbackError;

        public bool IsOpen => gameObject.activeSelf;
        public Button ConfirmPaymentButton => confirmPaymentButton;
        public Button Preset500Button => preset500Button;
        public Button CloseButton => closeButton;
        public double SelectedRepayAmount => _selectedRepayAmount;

        public void Initialize(MarketSessionController session, Action onClose)
        {
            UnbindEvents();
            _session = session;
            _onClose = onClose;

            WireButton(minusButton, () => SetRepayAmount(_selectedRepayAmount - 50.0d));
            WireButton(plusButton, () => SetRepayAmount(_selectedRepayAmount + 50.0d));
            WireButton(preset100Button, () => SetRepayAmount(100.0d));
            WireButton(preset500Button, () => SetRepayAmount(500.0d));
            WireButton(preset1000Button, () => SetRepayAmount(1000.0d));
            WireButton(presetMaxButton, () => SetRepayAmount(ComputeMaxRepayment()));
            WireButton(confirmPaymentButton, HandleConfirmPayment);
            WireButton(payOverdueEmiButton, HandlePayOverdueEmi);
            WireButton(payOverdueBillButton, HandlePayOverdueBill);
            WireButton(closeButton, () => _onClose?.Invoke());
            WireButton(backdropButton, () => _onClose?.Invoke());

            if (_session != null)
            {
                _session.OnPortfolioOrCashChanged += HandleLiveChanged;
                _session.OnFamilyMoodChanged += HandleLiveChanged;
                _session.OnClockUpdated += HandleLiveChanged;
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
                _session.OnPortfolioOrCashChanged -= HandleLiveChanged;
                _session.OnFamilyMoodChanged -= HandleLiveChanged;
                _session.OnClockUpdated -= HandleLiveChanged;
            }
        }

        public void Open()
        {
            _lastFeedback = string.Empty;
            _lastFeedbackError = false;
            _selectedRepayAmount = Math.Min(500.0d, ComputeMaxRepayment());
            if (_selectedRepayAmount <= 0.0d)
            {
                _selectedRepayAmount = Math.Min(100.0d, _session != null && _session.IsInitialized ? _session.Session.Financials.OutstandingLoan : 0.0d);
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void SetRepayAmount(double amount)
        {
            double maxAllowed = ComputeMaxRepayment();
            double clamped = MathUtil.Round2(Math.Max(0.0d, amount));
            if (_session != null && _session.IsInitialized)
            {
                clamped = Math.Min(clamped, _session.Session.Financials.OutstandingLoan);
            }
            if (maxAllowed > 0.0d && clamped > maxAllowed)
            {
                // Keep user selection up to remaining loan so validation explains cash shortfall if needed
            }
            _selectedRepayAmount = clamped;
            Refresh();
        }

        public void Refresh()
        {
            if (_session == null || !_session.IsInitialized) return;

            var sim = _session.Session;
            var fin = sim.Financials;
            var mood = sim.FamilyMood;
            DateTime today = sim.Clock.CurrentDate;

            if (loanPrincipalText != null)
            {
                loanPrincipalText.text = InvestorProTheme.FormatCurrency(fin.OutstandingLoan);
                loanPrincipalText.color = fin.OutstandingLoan > 0.0d ? InvestorProTheme.NegativeRed : InvestorProTheme.PositiveGreen;
            }

            if (emiRateAndDueText != null)
            {
                if (fin.OutstandingLoan > 0.0d)
                {
                    DateTime next25 = GetNextMonthlyOccurrence(today, 25);
                    double estEmi = MathUtil.Round2(fin.OutstandingLoan * sim.Settings.MonthlyLoanInterestRate);
                    emiRateAndDueText.text =
                        $"Rate: {sim.Settings.MonthlyLoanInterestRate * 100.0d:0}%/mo  |  Next EMI ({next25.ToString("MMM dd", CultureInfo.InvariantCulture)}): {InvestorProTheme.FormatCurrency(estEmi)}";
                }
                else
                {
                    emiRateAndDueText.text = "Loan Paid Off - $0.00 EMI";
                }
            }

            // Overdue EMI banner
            bool hasOverdueEmi = fin.OverdueEmiAmount > 0.0d;
            if (overdueEmiBanner != null) overdueEmiBanner.SetActive(hasOverdueEmi);
            if (overdueEmiText != null && hasOverdueEmi)
            {
                overdueEmiText.text = $"OVERDUE EMI: {InvestorProTheme.FormatCurrency(fin.OverdueEmiAmount)} (Missed: {fin.MissedEmiCount}/{sim.Settings.MaxMissedEmisBeforeDefeat})";
            }
            if (payOverdueEmiButton != null)
            {
                payOverdueEmiButton.interactable = hasOverdueEmi && fin.AvailableCash + 1e-9d >= fin.OverdueEmiAmount;
            }

            // Repayment preview
            if (repayAmountValueText != null)
            {
                repayAmountValueText.text = InvestorProTheme.FormatCurrency(_selectedRepayAmount);
            }

            double projectedCash = MathUtil.Round2(fin.AvailableCash - _selectedRepayAmount);
            double projectedLoan = MathUtil.Round2(Math.Max(0.0d, fin.OutstandingLoan - _selectedRepayAmount));

            if (repayCashPreviewText != null)
            {
                repayCashPreviewText.text = $"Cash: {InvestorProTheme.FormatCurrency(fin.AvailableCash)}  ->  {InvestorProTheme.FormatCurrency(projectedCash)}";
                repayCashPreviewText.color = projectedCash >= -1e-9d ? InvestorProTheme.TextPrimary : InvestorProTheme.NegativeRed;
            }

            if (repayLoanPreviewText != null)
            {
                repayLoanPreviewText.text = $"Loan: {InvestorProTheme.FormatCurrency(fin.OutstandingLoan)}  ->  {InvestorProTheme.FormatCurrency(projectedLoan)}";
                repayLoanPreviewText.color = projectedLoan <= 0.001d ? InvestorProTheme.PositiveGreen : InvestorProTheme.AccentCyanBright;
            }

            bool canConfirm = fin.OutstandingLoan > 0.0d
                && _selectedRepayAmount > 0.0d
                && _selectedRepayAmount <= fin.AvailableCash + 1e-9d
                && _selectedRepayAmount <= fin.OutstandingLoan + 1e-9d;

            if (confirmPaymentButton != null) confirmPaymentButton.interactable = canConfirm;

            if (feedbackText != null)
            {
                if (!string.IsNullOrEmpty(_lastFeedback))
                {
                    feedbackText.text = _lastFeedback;
                    feedbackText.color = _lastFeedbackError ? InvestorProTheme.NegativeRed : InvestorProTheme.PositiveGreen;
                }
                else if (fin.OutstandingLoan <= 0.0d)
                {
                    feedbackText.text = "Medical loan has been completely repaid!";
                    feedbackText.color = InvestorProTheme.PositiveGreen;
                }
                else if (_selectedRepayAmount > fin.AvailableCash + 1e-9d)
                {
                    feedbackText.text = $"Insufficient cash to pay {InvestorProTheme.FormatCurrency(_selectedRepayAmount)}.";
                    feedbackText.color = InvestorProTheme.NegativeRed;
                }
                else
                {
                    feedbackText.text = "Extra principal payments reduce future 4% EMI charges and move you closer to debt-free victory.";
                    feedbackText.color = InvestorProTheme.TextMuted;
                }
            }

            // Upcoming Bills & Dividends
            if (nextBillDueText != null)
            {
                DateTime next5 = GetNextMonthlyOccurrence(today, 5);
                nextBillDueText.text =
                    $"Next Bill ({next5.ToString("MMM dd", CultureInfo.InvariantCulture)}): ~${sim.Settings.MonthlyBillMinUsd:N0} - ${sim.Settings.MonthlyBillMaxUsd:N0}";
            }

            if (estDividendsText != null)
            {
                DateTime next1 = GetNextMonthlyOccurrence(today, 1);
                double estDiv = _session.GetEstimatedMonthlyDividends();
                estDividendsText.text =
                    $"Est. Dividends ({next1.ToString("MMM dd", CultureInfo.InvariantCulture)}): +{InvestorProTheme.FormatCurrency(estDiv)}/mo";
                estDividendsText.color = estDiv > 0.0d ? InvestorProTheme.PositiveGreen : InvestorProTheme.TextMuted;
            }

            bool hasOverdueBill = fin.OverdueBillAmount > 0.0d;
            if (overdueBillBanner != null) overdueBillBanner.SetActive(hasOverdueBill);
            if (overdueBillText != null && hasOverdueBill)
            {
                overdueBillText.text = $"OVERDUE BILL: {InvestorProTheme.FormatCurrency(fin.OverdueBillAmount)} (Missed: {fin.MissedBillCount}/{sim.Settings.MaxMissedBillsBeforeDefeat})";
            }
            if (payOverdueBillButton != null)
            {
                payOverdueBillButton.interactable = hasOverdueBill && fin.AvailableCash + 1e-9d >= fin.OverdueBillAmount;
            }

            // Family Status
            if (combinedMoodText != null)
            {
                int combined = mood.CombinedMood;
                string tier = GetMoodTierLabel(combined);
                combinedMoodText.text = $"Family Mood: {combined}% ({tier})";
                combinedMoodText.color = GetMoodColor(combined);
            }

            if (memberMoodsText != null)
            {
                memberMoodsText.text = $"Father: {mood.Father}%   |   Wife: {mood.Wife}%   |   Daughter: {mood.Daughter}%";
            }

            if (moodDecaySummaryText != null)
            {
                int baseDecay = sim.Settings.DailyMoodDecay;
                int reduction = sim.Survival.GetTotalComfortDecayReduction();
                int net = Math.Max(0, baseDecay - reduction);
                int upgradesOwned = sim.Survival.GetOwnedUpgradesCount();
                moodDecaySummaryText.text =
                    $"Daily Decay: -{net}%/day (Base -{baseDecay}%, Home Upgrades -{reduction}% from {upgradesOwned} owned)";
            }
        }

        private void HandleConfirmPayment()
        {
            if (_session == null || !_session.IsInitialized) return;
            HouseholdActionResult result = _session.RepayLoanPrincipal(_selectedRepayAmount);
            _lastFeedback = result.Message;
            _lastFeedbackError = !result.Success;
            if (result.Success)
            {
                _selectedRepayAmount = Math.Min(_selectedRepayAmount, ComputeMaxRepayment());
            }
            Refresh();
        }

        private void HandlePayOverdueEmi()
        {
            if (_session == null || !_session.IsInitialized) return;
            HouseholdActionResult result = _session.PayOverdueEmi();
            _lastFeedback = result.Message;
            _lastFeedbackError = !result.Success;
            Refresh();
        }

        private void HandlePayOverdueBill()
        {
            if (_session == null || !_session.IsInitialized) return;
            HouseholdActionResult result = _session.PayOverdueBill();
            _lastFeedback = result.Message;
            _lastFeedbackError = !result.Success;
            Refresh();
        }

        private void HandleLiveChanged()
        {
            if (IsOpen)
            {
                Refresh();
            }
        }

        private double ComputeMaxRepayment()
        {
            if (_session == null || !_session.IsInitialized) return 0.0d;
            var fin = _session.Session.Financials;
            return MathUtil.Round2(Math.Max(0.0d, Math.Min(fin.AvailableCash, fin.OutstandingLoan)));
        }

        private static DateTime GetNextMonthlyOccurrence(DateTime fromDate, int dayOfMonth)
        {
            DateTime candidate = new DateTime(fromDate.Year, fromDate.Month, Math.Min(dayOfMonth, DateTime.DaysInMonth(fromDate.Year, fromDate.Month)));
            if (candidate < fromDate.Date)
            {
                DateTime nextMonth = fromDate.AddMonths(1);
                candidate = new DateTime(nextMonth.Year, nextMonth.Month, Math.Min(dayOfMonth, DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month)));
            }
            return candidate;
        }

        private static string GetMoodTierLabel(int mood)
        {
            if (mood >= 75) return "Happy";
            if (mood >= 50) return "Stable";
            if (mood >= 25) return "Stressed";
            return "Critical";
        }

        private static Color GetMoodColor(int mood)
        {
            if (mood >= 75) return InvestorProTheme.PositiveGreen;
            if (mood >= 50) return InvestorProTheme.AccentCyanBright;
            if (mood >= 25) return InvestorProTheme.WarningAmber;
            return InvestorProTheme.NegativeRed;
        }

        private static void WireButton(Button btn, Action callback)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => callback?.Invoke());
        }
    }
}
