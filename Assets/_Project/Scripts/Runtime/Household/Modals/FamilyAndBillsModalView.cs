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
    public enum FamilyAndBillsTab
    {
        Family = 0,
        LoanAndBills = 1
    }

    /// <summary>
    /// 2-tab Family & Bills [H] modal replacing legacy HomeModalView (SDD v1.3 §8.1).
    /// Tab 1: Family (mood bars, Spend Time with Wife, Play with Daughter, Evening Family Time, Weekend Outings).
    /// Tab 2: Loan & Bills (Medical Loan repayment, overdue Bill/EMI payoff, upcoming due dates, comfort decay).
    /// </summary>
    public sealed class FamilyAndBillsModalView : MonoBehaviour
    {
        [Header("Tab Controls")]
        [SerializeField] private Button familyTabButton;
        [SerializeField] private Image familyTabBg;
        [SerializeField] private TMP_Text familyTabLabel;
        [SerializeField] private Button loanTabButton;
        [SerializeField] private Image loanTabBg;
        [SerializeField] private TMP_Text loanTabLabel;
        [SerializeField] private GameObject familyTabPanel;
        [SerializeField] private GameObject loanTabPanel;

        [Header("Tab 1: Individual Family Moods")]
        [SerializeField] private TMP_Text combinedMoodBadgeText;
        [SerializeField] private Image fatherMoodFill;
        [SerializeField] private TMP_Text fatherMoodText;
        [SerializeField] private Image wifeMoodFill;
        [SerializeField] private TMP_Text wifeMoodText;
        [SerializeField] private Image daughterMoodFill;
        [SerializeField] private TMP_Text daughterMoodText;

        [Header("Tab 1: Daily Family Actions")]
        [SerializeField] private Button wifeTimeButton;
        [SerializeField] private TMP_Text wifeTimeTitleText;
        [SerializeField] private TMP_Text wifeTimeDescText;
        [SerializeField] private TMP_Text wifeTimeStatusText;

        [SerializeField] private Button daughterTimeButton;
        [SerializeField] private TMP_Text daughterTimeTitleText;
        [SerializeField] private TMP_Text daughterTimeDescText;
        [SerializeField] private TMP_Text daughterTimeStatusText;

        [SerializeField] private Button eveningFamilyButton;
        [SerializeField] private TMP_Text eveningFamilyTitleText;
        [SerializeField] private TMP_Text eveningFamilyDescText;
        [SerializeField] private TMP_Text eveningFamilyStatusText;

        [Header("Tab 1: Weekend Outings")]
        [SerializeField] private GameObject weekendOutingsLockedHint;
        [SerializeField] private Button outingParkButton;
        [SerializeField] private TMP_Text outingParkStatusText;
        [SerializeField] private Button outingMovieButton;
        [SerializeField] private TMP_Text outingMovieStatusText;
        [SerializeField] private Button outingMallButton;
        [SerializeField] private TMP_Text outingMallStatusText;
        [SerializeField] private TMP_Text familyFeedbackText;

        [Header("Tab 2: Medical Loan Section")]
        [SerializeField] private TMP_Text loanPrincipalText;
        [SerializeField] private TMP_Text emiRateAndDueText;
        [SerializeField] private GameObject overdueEmiBanner;
        [SerializeField] private TMP_Text overdueEmiText;
        [SerializeField] private Button payOverdueEmiButton;

        [Header("Tab 2: Repay Principal Controls")]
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

        [Header("Tab 2: Upcoming Bills & Dividends")]
        [SerializeField] private TMP_Text nextBillDueText;
        [SerializeField] private TMP_Text estDividendsText;
        [SerializeField] private GameObject overdueBillBanner;
        [SerializeField] private TMP_Text overdueBillText;
        [SerializeField] private Button payOverdueBillButton;
        [SerializeField] private TMP_Text moodDecaySummaryText;

        [Header("Footer / Close")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropButton;

        private MarketSessionController _session;
        private Action _onClose;
        private Action _onSpendTimeWithWife;
        private Action _onPlayWithDaughter;
        private Action _onBookEveningFamilyTime;
        private Action<WeekendOutingTier> _onTakeWeekendOuting;

        private FamilyAndBillsTab _activeTab = FamilyAndBillsTab.Family;
        private double _selectedRepayAmount = 100.0d;
        private string _lastFeedback = string.Empty;
        private bool _lastFeedbackError;
        private string _lastFamilyFeedback = string.Empty;
        private bool _lastFamilyFeedbackError;

        public bool IsOpen => gameObject.activeSelf;
        public FamilyAndBillsTab ActiveTab => _activeTab;
        public Button FamilyTabButton => familyTabButton;
        public Button LoanTabButton => loanTabButton;
        public Button WifeTimeButton => wifeTimeButton;
        public Button DaughterTimeButton => daughterTimeButton;
        public Button EveningFamilyButton => eveningFamilyButton;
        public Button OutingParkButton => outingParkButton;
        public Button OutingMovieButton => outingMovieButton;
        public Button OutingMallButton => outingMallButton;
        public Button ConfirmPaymentButton => confirmPaymentButton;
        public Button Preset500Button => preset500Button;
        public Button CloseButton => closeButton;
        public double SelectedRepayAmount => _selectedRepayAmount;

        public void Initialize(
            MarketSessionController session,
            Action onClose,
            Action onSpendTimeWithWife,
            Action onPlayWithDaughter,
            Action onBookEveningFamilyTime,
            Action<WeekendOutingTier> onTakeWeekendOuting)
        {
            UnbindEvents();
            _session = session;
            _onClose = onClose;
            _onSpendTimeWithWife = onSpendTimeWithWife;
            _onPlayWithDaughter = onPlayWithDaughter;
            _onBookEveningFamilyTime = onBookEveningFamilyTime;
            _onTakeWeekendOuting = onTakeWeekendOuting;

            WireButton(familyTabButton, () => SwitchTab(FamilyAndBillsTab.Family));
            WireButton(loanTabButton, () => SwitchTab(FamilyAndBillsTab.LoanAndBills));

            WireButton(wifeTimeButton, () => _onSpendTimeWithWife?.Invoke());
            WireButton(daughterTimeButton, () => _onPlayWithDaughter?.Invoke());
            WireButton(eveningFamilyButton, () => _onBookEveningFamilyTime?.Invoke());
            WireButton(outingParkButton, () => _onTakeWeekendOuting?.Invoke(WeekendOutingTier.ParkAndIceCream));
            WireButton(outingMovieButton, () => _onTakeWeekendOuting?.Invoke(WeekendOutingTier.MovieAndDinner));
            WireButton(outingMallButton, () => _onTakeWeekendOuting?.Invoke(WeekendOutingTier.ShoppingMallAndTreat));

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

        public void Open(FamilyAndBillsTab initialTab = FamilyAndBillsTab.Family)
        {
            _lastFeedback = string.Empty;
            _lastFeedbackError = false;
            _lastFamilyFeedback = string.Empty;
            _lastFamilyFeedbackError = false;

            _selectedRepayAmount = Math.Min(500.0d, ComputeMaxRepayment());
            if (_selectedRepayAmount <= 0.0d && _session != null && _session.IsInitialized)
            {
                _selectedRepayAmount = Math.Min(100.0d, _session.Session.Financials.OutstandingLoan);
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            SwitchTab(initialTab);
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void SwitchTab(FamilyAndBillsTab tab)
        {
            _activeTab = tab;
            bool isFamily = tab == FamilyAndBillsTab.Family;

            if (familyTabPanel != null) familyTabPanel.SetActive(isFamily);
            if (loanTabPanel != null) loanTabPanel.SetActive(!isFamily);

            if (familyTabBg != null) familyTabBg.color = isFamily ? InvestorProTheme.AccentCyan : InvestorProTheme.CardSlateAlt;
            if (familyTabLabel != null) familyTabLabel.color = isFamily ? InvestorProTheme.TextPrimary : InvestorProTheme.TextMuted;
            if (loanTabBg != null) loanTabBg.color = !isFamily ? InvestorProTheme.AccentCyan : InvestorProTheme.CardSlateAlt;
            if (loanTabLabel != null) loanTabLabel.color = !isFamily ? InvestorProTheme.TextPrimary : InvestorProTheme.TextMuted;

            Refresh();
        }

        public void SetFamilyFeedback(string message, bool isError)
        {
            _lastFamilyFeedback = message ?? string.Empty;
            _lastFamilyFeedbackError = isError;
            if (IsOpen) Refresh();
        }

        public void SetRepayAmount(double amount)
        {
            double clamped = MathUtil.Round2(Math.Max(0.0d, amount));
            if (_session != null && _session.IsInitialized)
            {
                clamped = Math.Min(clamped, _session.Session.Financials.OutstandingLoan);
            }
            _selectedRepayAmount = clamped;
            Refresh();
        }

        public void Refresh()
        {
            if (_session == null || !_session.IsInitialized) return;
            RefreshFamilyTab();
            RefreshLoanAndBillsTab();
        }

        private void RefreshFamilyTab()
        {
            var sim = _session.Session;
            var mood = sim.FamilyMood;
            var survival = sim.Survival;
            double nowSec = sim.Clock.InGameSeconds;
            bool isWeekend = sim.Clock.IsWeekend;
            bool isWeekday = sim.Clock.IsWeekday;

            if (combinedMoodBadgeText != null)
            {
                int c = mood.CombinedMood;
                combinedMoodBadgeText.text = $"Combined: {c}% ({GetMoodTierLabel(c)})";
                combinedMoodBadgeText.color = GetMoodColor(c);
            }

            UpdateMoodRow(fatherMoodFill, fatherMoodText, "Father", mood.Father);
            UpdateMoodRow(wifeMoodFill, wifeMoodText, "Wife", mood.Wife);
            UpdateMoodRow(daughterMoodFill, daughterMoodText, "Daughter", mood.Daughter);

            // Action 1: Spend Time with Wife
            HouseholdActionResult wifeCheck = survival.CanSpendTimeWithWife(nowSec);
            if (wifeTimeButton != null) wifeTimeButton.interactable = wifeCheck.Success;
            if (wifeTimeTitleText != null) wifeTimeTitleText.text = "Spend Time with Wife";
            if (wifeTimeDescText != null)
            {
                wifeTimeDescText.text = $"$0  |  Skips 2 hrs  |  +{sim.Settings.SpendTimeWithWifeMoodBoost} Wife, +{sim.Settings.SpendTimeWithWifeFatherBoost} Father";
            }
            if (wifeTimeStatusText != null)
            {
                wifeTimeStatusText.text = wifeCheck.Success ? "Available" : wifeCheck.Message;
                wifeTimeStatusText.color = wifeCheck.Success ? InvestorProTheme.PositiveGreen : InvestorProTheme.WarningAmber;
            }

            // Action 2: Play with Daughter
            HouseholdActionResult daughterCheck = survival.CanPlayWithDaughter(nowSec);
            int dMins = survival.GetPlayWithDaughterDurationMinutes(nowSec);
            string dDur = dMins >= 120 ? "2 hrs" : "1 hr";
            if (daughterTimeButton != null) daughterTimeButton.interactable = daughterCheck.Success;
            if (daughterTimeTitleText != null) daughterTimeTitleText.text = "Play with Daughter";
            if (daughterTimeDescText != null)
            {
                daughterTimeDescText.text = $"$0  |  Skips {dDur}  |  +{sim.Settings.PlayWithDaughterMoodBoost} Daughter, +{sim.Settings.PlayWithDaughterFatherBoost} Father";
            }
            if (daughterTimeStatusText != null)
            {
                daughterTimeStatusText.text = daughterCheck.Success ? "Available" : daughterCheck.Message;
                daughterTimeStatusText.color = daughterCheck.Success ? InvestorProTheme.PositiveGreen : InvestorProTheme.WarningAmber;
            }

            // Action 3: Evening Family Time (5:00 PM - 11:00 PM, cutoff 4:30 PM)
            HouseholdActionResult eveningCheck = survival.CanBookEveningFamilyTime(isWeekday, nowSec);
            if (eveningFamilyButton != null) eveningFamilyButton.interactable = eveningCheck.Success;
            if (eveningFamilyTitleText != null) eveningFamilyTitleText.text = "Evening Family Time (5:00 PM - 11:00 PM)";
            if (eveningFamilyDescText != null)
            {
                eveningFamilyDescText.text = "$0  |  +{1}-{2} mood to Father, Wife & Daughter  |  Book before 4:30 PM"
                    .Replace("{1}", sim.Settings.EveningFamilyTimeMinBoost.ToString(CultureInfo.InvariantCulture))
                    .Replace("{2}", sim.Settings.EveningFamilyTimeMaxBoost.ToString(CultureInfo.InvariantCulture));
            }
            if (eveningFamilyStatusText != null)
            {
                eveningFamilyStatusText.text = eveningCheck.Success ? "Available until 4:30 PM" : eveningCheck.Message;
                eveningFamilyStatusText.color = eveningCheck.Success
                    ? InvestorProTheme.AccentCyanBright
                    : (sim.SurvivalState.EveningFamilyTimeBooked ? InvestorProTheme.PositiveGreen : InvestorProTheme.WarningAmber);
            }

            // Weekend Outings
            if (weekendOutingsLockedHint != null)
            {
                weekendOutingsLockedHint.SetActive(!isWeekend);
            }
            RefreshOutingButton(WeekendOutingTier.ParkAndIceCream, isWeekend, outingParkButton, outingParkStatusText);
            RefreshOutingButton(WeekendOutingTier.MovieAndDinner, isWeekend, outingMovieButton, outingMovieStatusText);
            RefreshOutingButton(WeekendOutingTier.ShoppingMallAndTreat, isWeekend, outingMallButton, outingMallStatusText);

            if (familyFeedbackText != null)
            {
                if (!string.IsNullOrEmpty(_lastFamilyFeedback))
                {
                    familyFeedbackText.text = _lastFamilyFeedback;
                    familyFeedbackText.color = _lastFamilyFeedbackError ? InvestorProTheme.NegativeRed : InvestorProTheme.PositiveGreen;
                }
                else
                {
                    familyFeedbackText.text = "Tip: After 4:00 PM, Wife (2 hrs) and Daughter (2 hrs) share 1 Evening Quality-Time Slot.";
                    familyFeedbackText.color = InvestorProTheme.TextMuted;
                }
            }
        }

        private void RefreshOutingButton(WeekendOutingTier tier, bool isWeekend, Button btn, TMP_Text statusTxt)
        {
            WeekendOutingResult check = _session.Session.Survival.CanTakeWeekendOuting(tier, isWeekend);
            if (btn != null) btn.interactable = check.Success;
            if (statusTxt != null)
            {
                if (!isWeekend)
                {
                    statusTxt.text = "Sat/Sun Only";
                    statusTxt.color = InvestorProTheme.TextSubtle;
                }
                else if (check.Success)
                {
                    statusTxt.text = "Go Out (Full Day)";
                    statusTxt.color = InvestorProTheme.PositiveGreen;
                }
                else
                {
                    statusTxt.text = "Not Enough Cash";
                    statusTxt.color = InvestorProTheme.NegativeRed;
                }
            }
        }

        private void RefreshLoanAndBillsTab()
        {
            var sim = _session.Session;
            var fin = sim.Financials;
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

            if (repayAmountValueText != null) repayAmountValueText.text = InvestorProTheme.FormatCurrency(_selectedRepayAmount);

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

            if (moodDecaySummaryText != null)
            {
                int baseDecay = sim.Settings.DailyMoodDecay;
                int reduction = sim.Survival.GetTotalComfortDecayReduction();
                int net = Math.Max(0, baseDecay - reduction);
                int upgradesOwned = sim.Survival.GetOwnedUpgradesCount();
                moodDecaySummaryText.text =
                    $"Daily Mood Decay: -{net}%/day (Base -{baseDecay}%, Home Upgrades -{reduction}% from {upgradesOwned} owned)";
            }
        }

        private static void UpdateMoodRow(Image fillImg, TMP_Text labelTxt, string roleName, int moodVal)
        {
            int clamped = Mathf.Clamp(moodVal, 0, 100);
            Color col = GetMoodColor(clamped);
            if (fillImg != null)
            {
                fillImg.fillAmount = clamped / 100f;
                fillImg.color = col;
            }
            if (labelTxt != null)
            {
                labelTxt.text = $"{roleName}: {clamped}% ({GetMoodTierLabel(clamped)})";
                labelTxt.color = col;
            }
        }

        private void HandleConfirmPayment()
        {
            if (_session == null || !_session.IsInitialized) return;
            HouseholdActionResult result = _session.RepayLoanPrincipal(_selectedRepayAmount);
            _lastFeedback = result.Message;
            _lastFeedbackError = !result.Success;
            if (result.Success) _selectedRepayAmount = Math.Min(_selectedRepayAmount, ComputeMaxRepayment());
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
            if (IsOpen) Refresh();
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

        public static string GetMoodTierLabel(int mood)
        {
            if (mood >= 75) return "Happy";
            if (mood >= 50) return "Neutral";
            if (mood >= 25) return "Bored";
            return "Sad";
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
