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
    /// <summary>
    /// Non-dismissible interactive 25th-of-month loan payment modal (SDD v1.4 §8.2).
    /// Lets the player pay minimum 4% EMI interest, add extra principal, pay off in full,
    /// or defer/miss the payment (capitalizing unpaid interest and adding a strike toward 4/4 default).
    /// Strictly ASCII on InvestorPro_Sans_SDF.asset.
    /// </summary>
    public sealed class MonthlyLoanPaymentModalView : MonoBehaviour
    {
        [Header("Header & Balances")]
        [SerializeField] private TMP_Text badgeText;
        [SerializeField] private TMP_Text dateSubtitleText;
        [SerializeField] private TMP_Text currentCashText;
        [SerializeField] private TMP_Text outstandingLoanText;
        [SerializeField] private TMP_Text minEmiDueText;
        [SerializeField] private TMP_Text missedStrikesText;

        [Header("Payment Controls")]
        [SerializeField] private TMP_Text paymentAmountValueText;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private Button minEmiButton;
        [SerializeField] private Button add100Button;
        [SerializeField] private Button add500Button;
        [SerializeField] private Button add1000Button;
        [SerializeField] private Button payFullLoanButton;

        [Header("Live Preview Strip")]
        [SerializeField] private TMP_Text previewTotalText;
        [SerializeField] private TMP_Text previewBreakdownText;
        [SerializeField] private TMP_Text previewCashAfterText;
        [SerializeField] private TMP_Text previewLoanAfterText;

        [Header("Warnings & Actions")]
        [SerializeField] private TMP_Text confirmHintText;
        [SerializeField] private TMP_Text deferWarningText;
        [SerializeField] private Button confirmPaymentButton;
        [SerializeField] private Button deferPaymentButton;

        private MarketSessionController _session;
        private Action<double> _onConfirmPayment;
        private Action _onDeferPayment;
        private double _selectedPaymentAmount;
        private double _minEmiDue;
        private double _outstandingLoan;
        private double _availableCash;
        private int _missedEmis;
        private int _maxMissedEmis = 4;

        public bool IsOpen => gameObject.activeSelf;
        public double SelectedPaymentAmount => _selectedPaymentAmount;
        public double MinEmiDue => _minEmiDue;
        public Button MinusButton => minusButton;
        public Button PlusButton => plusButton;
        public Button MinEmiButton => minEmiButton;
        public Button Add100Button => add100Button;
        public Button Add500Button => add500Button;
        public Button Add1000Button => add1000Button;
        public Button PayFullLoanButton => payFullLoanButton;
        public Button ConfirmPaymentButton => confirmPaymentButton;
        public Button DeferPaymentButton => deferPaymentButton;
        public TMP_Text PreviewTotalText => previewTotalText;
        public TMP_Text PreviewBreakdownText => previewBreakdownText;
        public TMP_Text PreviewCashAfterText => previewCashAfterText;
        public TMP_Text PreviewLoanAfterText => previewLoanAfterText;
        public TMP_Text ConfirmHintText => confirmHintText;
        public TMP_Text DeferWarningText => deferWarningText;

        public void Initialize(
            MarketSessionController session,
            Action<double> onConfirmPayment,
            Action onDeferPayment)
        {
            _session = session;
            _onConfirmPayment = onConfirmPayment;
            _onDeferPayment = onDeferPayment;

            WireButton(minusButton, () => SetPaymentAmount(_selectedPaymentAmount - 50.0d));
            WireButton(plusButton, () => SetPaymentAmount(_selectedPaymentAmount + 50.0d));
            WireButton(minEmiButton, () => SetPaymentAmount(_minEmiDue));
            WireButton(add100Button, () => SetPaymentAmount(_selectedPaymentAmount + 100.0d));
            WireButton(add500Button, () => SetPaymentAmount(_selectedPaymentAmount + 500.0d));
            WireButton(add1000Button, () => SetPaymentAmount(_selectedPaymentAmount + 1000.0d));
            WireButton(payFullLoanButton, () => SetPaymentAmount(MathUtil.Round2(_outstandingLoan + _minEmiDue)));
            WireButton(confirmPaymentButton, () => _onConfirmPayment?.Invoke(_selectedPaymentAmount));
            WireButton(deferPaymentButton, () => _onDeferPayment?.Invoke());

            Close();
        }

        public void Open(MonthlyLoanPaymentDueEvent evt)
        {
            SyncStateFromSession(evt);
            _selectedPaymentAmount = _minEmiDue;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void SetPaymentAmount(double amount)
        {
            SyncStateFromSession(null);
            double maxPayoff = MathUtil.Round2(_outstandingLoan + _minEmiDue);
            double maxAllowed = Math.Max(_minEmiDue, MathUtil.Round2(Math.Min(_availableCash, maxPayoff)));
            double clamped = MathUtil.Round2(MathUtil.Clamp(amount, _minEmiDue, maxAllowed));
            _selectedPaymentAmount = clamped;
            Refresh();
        }

        public void Refresh()
        {
            SyncStateFromSession(null);

            double maxPayoff = MathUtil.Round2(_outstandingLoan + _minEmiDue);
            bool canAffordMin = _availableCash + 1e-9d >= _minEmiDue;

            if (canAffordMin)
            {
                double maxAllowed = Math.Max(_minEmiDue, MathUtil.Round2(Math.Min(_availableCash, maxPayoff)));
                _selectedPaymentAmount = MathUtil.Round2(MathUtil.Clamp(_selectedPaymentAmount, _minEmiDue, maxAllowed));
            }
            else
            {
                _selectedPaymentAmount = _minEmiDue;
            }

            if (dateSubtitleText != null && _session != null && _session.IsInitialized)
            {
                DateTime date = _session.Session.Clock.CurrentDate;
                dateSubtitleText.text = $"{date.ToString("ddd, MMM dd, yyyy", CultureInfo.InvariantCulture)}  |  6:00 AM  (Day {_session.Session.Clock.DaysSurvived})";
            }

            if (currentCashText != null)
            {
                currentCashText.text = InvestorProTheme.FormatCurrency(_availableCash);
                currentCashText.color = canAffordMin ? InvestorProTheme.PositiveGreen : InvestorProTheme.NegativeRed;
            }

            if (outstandingLoanText != null)
            {
                outstandingLoanText.text = InvestorProTheme.FormatCurrency(_outstandingLoan);
            }

            if (minEmiDueText != null)
            {
                minEmiDueText.text = InvestorProTheme.FormatCurrency(_minEmiDue);
            }

            if (missedStrikesText != null)
            {
                missedStrikesText.text = $"{_missedEmis} / {_maxMissedEmis}";
                missedStrikesText.color = _missedEmis >= _maxMissedEmis - 1
                    ? InvestorProTheme.NegativeRed
                    : (_missedEmis > 0 ? InvestorProTheme.WarningAmber : InvestorProTheme.TextPrimary);
            }

            if (paymentAmountValueText != null)
            {
                paymentAmountValueText.text = InvestorProTheme.FormatCurrency(_selectedPaymentAmount);
            }

            double interestCovered = MathUtil.Round2(Math.Min(_selectedPaymentAmount, _minEmiDue));
            double extraPrincipal = MathUtil.Round2(Math.Min(_outstandingLoan, Math.Max(0.0d, _selectedPaymentAmount - interestCovered)));
            double cashAfter = MathUtil.Round2(_availableCash - _selectedPaymentAmount);
            double loanAfter = MathUtil.Round2(Math.Max(0.0d, _outstandingLoan - extraPrincipal));

            if (previewTotalText != null)
            {
                previewTotalText.text = $"Payment Total: {InvestorProTheme.FormatCurrency(_selectedPaymentAmount)}";
            }
            if (previewBreakdownText != null)
            {
                previewBreakdownText.text =
                    $"Interest Covered: {InvestorProTheme.FormatCurrency(interestCovered)}  +  Extra Principal: {InvestorProTheme.FormatCurrency(extraPrincipal)}";
            }
            if (previewCashAfterText != null)
            {
                previewCashAfterText.text = $"Cash After Payment: {InvestorProTheme.FormatCurrency(cashAfter)}";
                previewCashAfterText.color = cashAfter >= -1e-9d ? InvestorProTheme.TextPrimary : InvestorProTheme.NegativeRed;
            }
            if (previewLoanAfterText != null)
            {
                previewLoanAfterText.text = $"Remaining Loan After: {InvestorProTheme.FormatCurrency(loanAfter)}";
                previewLoanAfterText.color = loanAfter <= 0.001d ? InvestorProTheme.PositiveGreen : InvestorProTheme.AccentCyanBright;
            }

            bool canAdjust = canAffordMin && _availableCash > _minEmiDue + 0.009d;
            if (minusButton != null) minusButton.interactable = canAffordMin && _selectedPaymentAmount > _minEmiDue + 0.009d;
            if (plusButton != null) plusButton.interactable = canAdjust && _selectedPaymentAmount + 0.009d < Math.Min(_availableCash, maxPayoff);
            if (minEmiButton != null) minEmiButton.interactable = canAffordMin;
            if (add100Button != null) add100Button.interactable = canAdjust && _selectedPaymentAmount + 0.009d < Math.Min(_availableCash, maxPayoff);
            if (add500Button != null) add500Button.interactable = canAdjust && _selectedPaymentAmount + 0.009d < Math.Min(_availableCash, maxPayoff);
            if (add1000Button != null) add1000Button.interactable = canAdjust && _selectedPaymentAmount + 0.009d < Math.Min(_availableCash, maxPayoff);
            if (payFullLoanButton != null) payFullLoanButton.interactable = _availableCash + 1e-9d >= maxPayoff;

            bool canConfirm = canAffordMin && _selectedPaymentAmount <= _availableCash + 1e-9d;
            if (confirmPaymentButton != null) confirmPaymentButton.interactable = canConfirm;
            if (confirmHintText != null)
            {
                if (!canAffordMin)
                {
                    confirmHintText.text = "Not enough cash for Minimum EMI";
                    confirmHintText.color = InvestorProTheme.NegativeRed;
                }
                else if (loanAfter <= 0.001d)
                {
                    confirmHintText.text = "Pays off entire medical loan for Debt-Free Victory!";
                    confirmHintText.color = InvestorProTheme.PositiveGreen;
                }
                else
                {
                    confirmHintText.text = "Clears this month's EMI and resets missed strikes to 0.";
                    confirmHintText.color = InvestorProTheme.PositiveGreen;
                }
            }

            int nextStrike = _missedEmis + 1;
            if (deferPaymentButton != null) deferPaymentButton.interactable = true;
            if (deferWarningText != null)
            {
                deferWarningText.text = nextStrike >= _maxMissedEmis
                    ? $"FINAL STRIKE: Adds {InvestorProTheme.FormatCurrency(_minEmiDue)} unpaid interest & triggers Loan Default ({nextStrike}/{_maxMissedEmis})."
                    : $"Adds {InvestorProTheme.FormatCurrency(_minEmiDue)} unpaid interest to loan & counts as Missed EMI {nextStrike}/{_maxMissedEmis}.";
            }
        }

        private void SyncStateFromSession(MonthlyLoanPaymentDueEvent evt)
        {
            if (_session != null && _session.IsInitialized)
            {
                var fin = _session.Session.Financials;
                _availableCash = fin.AvailableCash;
                _outstandingLoan = fin.OutstandingLoan;
                _missedEmis = fin.MissedEmiCount;
                _maxMissedEmis = _session.Session.Settings.MaxMissedEmisBeforeDefeat;
                _minEmiDue = _session.Session.SurvivalState.PendingLoanMinimumEmi > 0.0d
                    ? _session.Session.SurvivalState.PendingLoanMinimumEmi
                    : (evt != null ? evt.MinimumEmiDueUsd : MathUtil.Round2(_outstandingLoan * _session.Session.Settings.MonthlyLoanInterestRate));
            }
            else if (evt != null)
            {
                _outstandingLoan = evt.OutstandingLoanUsd;
                _minEmiDue = evt.MinimumEmiDueUsd;
                _missedEmis = evt.ConsecutiveMissedEmis;
                _maxMissedEmis = evt.MaxMissedEmisBeforeDefeat;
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
