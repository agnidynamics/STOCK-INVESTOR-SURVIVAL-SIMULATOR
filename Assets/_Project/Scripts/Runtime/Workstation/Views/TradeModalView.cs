using System;
using System.Globalization;
using StockSim.Core.Market;
using StockSim.Core.Portfolio;
using StockSim.Runtime.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    /// <summary>
    /// Non-pausing Buy / Sell transaction modal with execution price locked at open (SDD v1.2 §8.1).
    /// </summary>
    public sealed class TradeModalView : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text companySubtitleText;
        [SerializeField] private Image headerAccent;
        [SerializeField] private TMP_Text lockedPriceText;
        [SerializeField] private TMP_Text livePriceHintText;

        [Header("Quantity Controls")]
        [SerializeField] private TMP_InputField quantityInput;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private Button preset1Button;
        [SerializeField] private Button preset5Button;
        [SerializeField] private Button preset10Button;
        [SerializeField] private Button presetMaxButton;

        [Header("Optional Stop Loss (Buy Mode)")]
        [SerializeField] private GameObject stopLossRow;
        [SerializeField] private TMP_InputField stopLossInput;
        [SerializeField] private TMP_Text stopLossHintText;

        [Header("Summary & Validation")]
        [SerializeField] private TMP_Text totalLabelText;
        [SerializeField] private TMP_Text totalValueText;
        [SerializeField] private GameObject avgCostRow;
        [SerializeField] private TMP_Text avgCostValueText;
        [SerializeField] private GameObject realizedPnLRow;
        [SerializeField] private TMP_Text realizedPnLValueText;
        [SerializeField] private TMP_Text cashProjectionText;
        [SerializeField] private TMP_Text sharesProjectionText;
        [SerializeField] private TMP_Text validationText;

        [Header("Actions")]
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button backdropButton;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Image confirmButtonBg;
        [SerializeField] private TMP_Text confirmButtonLabel;

        private MarketSessionController _session;
        private string _companyId = string.Empty;
        private bool _isBuyMode;
        private double _lockedPrice;
        private int _quantity = 1;

        public bool IsOpen => gameObject.activeSelf;
        public bool IsBuyMode => _isBuyMode;
        public string CompanyId => _companyId;
        public double LockedPrice => _lockedPrice;
        public int CurrentQuantity => _quantity;
        public Button ConfirmButton => confirmButton;
        public TMP_InputField StopLossInput => stopLossInput;
        public Button Preset1Button => preset1Button;
        public Button Preset5Button => preset5Button;
        public Button Preset10Button => preset10Button;

        public void Bind(MarketSessionController session)
        {
            Unbind();
            _session = session;

            if (minusButton != null)
            {
                minusButton.onClick.RemoveAllListeners();
                minusButton.onClick.AddListener(() => SetQuantity(_quantity - 1));
            }
            if (plusButton != null)
            {
                plusButton.onClick.RemoveAllListeners();
                plusButton.onClick.AddListener(() => SetQuantity(_quantity + 1));
            }
            if (preset1Button != null)
            {
                preset1Button.onClick.RemoveAllListeners();
                preset1Button.onClick.AddListener(() => AddQuantity(1));
            }
            if (preset5Button != null)
            {
                preset5Button.onClick.RemoveAllListeners();
                preset5Button.onClick.AddListener(() => AddQuantity(5));
            }
            if (preset10Button != null)
            {
                preset10Button.onClick.RemoveAllListeners();
                preset10Button.onClick.AddListener(() => AddQuantity(10));
            }
            if (presetMaxButton != null)
            {
                presetMaxButton.onClick.RemoveAllListeners();
                presetMaxButton.onClick.AddListener(() => SetQuantity(ComputeMaxAllowedQuantity()));
            }
            if (stopLossInput != null)
            {
                stopLossInput.contentType = TMP_InputField.ContentType.DecimalNumber;
                stopLossInput.onValueChanged.RemoveAllListeners();
                stopLossInput.onValueChanged.AddListener(_ => RefreshSummaryAndValidation());
            }
            if (quantityInput != null)
            {
                quantityInput.contentType = TMP_InputField.ContentType.IntegerNumber;
                quantityInput.onValueChanged.RemoveAllListeners();
                quantityInput.onValueChanged.AddListener(HandleQuantityInputChanged);
            }
            if (cancelButton != null)
            {
                cancelButton.onClick.RemoveAllListeners();
                cancelButton.onClick.AddListener(Close);
            }
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveAllListeners();
                backdropButton.onClick.AddListener(Close);
            }
            if (confirmButton != null)
            {
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() => ConfirmOrder());
            }

            if (_session != null)
            {
                _session.OnPricesUpdated += HandleBackgroundUpdate;
                _session.OnClockUpdated += HandleBackgroundUpdate;
                _session.OnPortfolioOrCashChanged += HandleBackgroundUpdate;
            }

            Close();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_session != null)
            {
                _session.OnPricesUpdated -= HandleBackgroundUpdate;
                _session.OnClockUpdated -= HandleBackgroundUpdate;
                _session.OnPortfolioOrCashChanged -= HandleBackgroundUpdate;
            }
        }

        public void OpenBuy(string companyId)
        {
            Open(companyId, isBuyMode: true);
        }

        public void OpenSell(string companyId)
        {
            Open(companyId, isBuyMode: false);
        }

        private void Open(string companyId, bool isBuyMode)
        {
            if (_session == null || !_session.IsInitialized || string.IsNullOrEmpty(companyId)) return;
            CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(companyId);
            if (state == null) return;

            _companyId = companyId;
            _isBuyMode = isBuyMode;
            // Lock execution price at the exact instant the modal opens (SDD v1.2 §8.1).
            _lockedPrice = state.CurrentPrice;
            _quantity = 1;

            if (quantityInput != null)
            {
                quantityInput.SetTextWithoutNotify("1");
            }
            if (stopLossRow != null)
            {
                stopLossRow.SetActive(isBuyMode);
            }
            if (stopLossInput != null)
            {
                stopLossInput.SetTextWithoutNotify(string.Empty);
            }

            if (titleText != null) titleText.text = isBuyMode ? "BUY SHARES" : "SELL SHARES";
            if (headerAccent != null) headerAccent.color = isBuyMode ? InvestorProTheme.PositiveGreen : InvestorProTheme.NegativeRed;
            if (companySubtitleText != null) companySubtitleText.text = $"{state.Definition.CompanyName}  ({state.Definition.Ticker})";
            if (lockedPriceText != null) lockedPriceText.text = $"Locked Price: {InvestorProTheme.FormatCurrency(_lockedPrice)}";
            if (totalLabelText != null) totalLabelText.text = isBuyMode ? "Total Cost:" : "Total Proceeds:";
            if (confirmButtonBg != null) confirmButtonBg.color = isBuyMode ? InvestorProTheme.BuyGreenBg : InvestorProTheme.SellRedBg;
            if (confirmButtonLabel != null) confirmButtonLabel.text = isBuyMode ? "Confirm Buy" : "Confirm Sell";

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            RefreshSummaryAndValidation();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void AddQuantity(int delta)
        {
            int maxAllowed = ComputeMaxAllowedQuantity();
            int next = Math.Max(0, _quantity + delta);
            if (maxAllowed > 0)
            {
                next = Math.Min(next, maxAllowed);
            }
            SetQuantity(next);
        }

        public void SetQuantity(int qty)
        {
            _quantity = Math.Max(0, qty);
            if (quantityInput != null)
            {
                quantityInput.SetTextWithoutNotify(_quantity.ToString(CultureInfo.InvariantCulture));
            }
            RefreshSummaryAndValidation();
        }

        private bool TryParseOptionalStopLoss(out double? stopLossValue, out string error)
        {
            stopLossValue = null;
            error = null;
            if (!_isBuyMode || stopLossInput == null) return true;

            string raw = stopLossInput.text != null ? stopLossInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(raw)) return true;

            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                error = "Stop Loss must be a valid price (or leave blank).";
                return false;
            }
            if (parsed <= 0.0d)
            {
                return true;
            }
            if (!PortfolioService.ValidateStopLossPrice(parsed, _lockedPrice, out string slErr))
            {
                error = slErr;
                return false;
            }
            stopLossValue = MathUtil.Round2(parsed);
            return true;
        }

        public TradeResult ConfirmOrder()
        {
            if (_session == null || !_session.IsInitialized)
            {
                return new TradeResult(false, "Session not ready.", 0.0d, 0);
            }

            if (!TryParseOptionalStopLoss(out double? stopLossOpt, out string slError))
            {
                if (validationText != null)
                {
                    validationText.text = slError;
                    validationText.color = InvestorProTheme.NegativeRed;
                }
                return new TradeResult(false, slError, 0.0d, 0);
            }

            TradeResult result = _isBuyMode
                ? _session.ExecuteLockedBuy(_companyId, _quantity, _lockedPrice, stopLossOpt)
                : _session.ExecuteLockedSell(_companyId, _quantity, _lockedPrice);

            if (result.Success)
            {
                Close();
            }
            else if (validationText != null)
            {
                validationText.text = result.FailureReason;
                validationText.color = InvestorProTheme.NegativeRed;
            }
            return result;
        }

        private void HandleQuantityInputChanged(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                _quantity = 0;
            }
            else if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                _quantity = Math.Max(0, parsed);
            }
            RefreshSummaryAndValidation();
        }

        private void HandleBackgroundUpdate()
        {
            if (!IsOpen) return;
            RefreshSummaryAndValidation();
        }

        private int ComputeMaxAllowedQuantity()
        {
            if (_session == null || !_session.IsInitialized) return 0;
            if (_isBuyMode)
            {
                if (_lockedPrice <= 0.0d) return 0;
                return Math.Max(0, (int)Math.Floor((_session.Session.Financials.AvailableCash + 1e-9d) / _lockedPrice));
            }
            HoldingState holding = _session.Session.Portfolio.GetHolding(_companyId);
            return holding != null ? holding.SharesOwned : 0;
        }

        private void RefreshSummaryAndValidation()
        {
            if (_session == null || !_session.IsInitialized) return;

            CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(_companyId);
            if (state != null && livePriceHintText != null)
            {
                livePriceHintText.text = $"Live Market: {InvestorProTheme.FormatCurrency(state.CurrentPrice)}  (price locked while open)";
            }

            double cashNow = _session.Session.Financials.AvailableCash;
            HoldingState holding = _session.Session.Portfolio.GetHolding(_companyId);
            int sharesNow = holding != null ? holding.SharesOwned : 0;

            double totalUsd = MathUtil.Round2(_quantity * _lockedPrice);
            if (totalValueText != null) totalValueText.text = InvestorProTheme.FormatCurrency(totalUsd);

            bool showSellMetrics = !_isBuyMode && holding != null && holding.SharesOwned > 0;
            if (avgCostRow != null) avgCostRow.SetActive(showSellMetrics);
            if (realizedPnLRow != null) realizedPnLRow.SetActive(showSellMetrics);
            if (showSellMetrics)
            {
                double avgCost = holding.AveragePurchasePrice;
                double estRealizedPnL = MathUtil.Round2((_lockedPrice - avgCost) * _quantity);
                if (avgCostValueText != null)
                {
                    avgCostValueText.text = InvestorProTheme.FormatCurrency(avgCost);
                    avgCostValueText.color = InvestorProTheme.TextPrimary;
                }
                if (realizedPnLValueText != null)
                {
                    realizedPnLValueText.text = InvestorProTheme.FormatSignedCurrency(estRealizedPnL);
                    realizedPnLValueText.color = InvestorProTheme.GetDeltaColor(estRealizedPnL);
                }
            }

            double projectedCash = _isBuyMode
                ? MathUtil.Round2(cashNow - totalUsd)
                : MathUtil.Round2(cashNow + totalUsd);
            int projectedShares = _isBuyMode
                ? sharesNow + _quantity
                : sharesNow - _quantity;

            if (cashProjectionText != null)
            {
                cashProjectionText.text = $"{InvestorProTheme.FormatCurrency(cashNow)}  ->  {InvestorProTheme.FormatCurrency(projectedCash)}";
                cashProjectionText.color = projectedCash >= -1e-9d ? InvestorProTheme.TextPrimary : InvestorProTheme.NegativeRed;
            }
            if (sharesProjectionText != null)
            {
                sharesProjectionText.text = $"{sharesNow}  ->  {projectedShares}";
                sharesProjectionText.color = projectedShares >= 0 ? InvestorProTheme.TextPrimary : InvestorProTheme.NegativeRed;
            }

            bool isMarketOpen = _session.Session.Clock.IsMarketOpen;
            string error = null;

            bool slValid = TryParseOptionalStopLoss(out double? parsedSl, out string slErr);
            if (stopLossHintText != null && _isBuyMode)
            {
                if (!slValid)
                {
                    stopLossHintText.text = slErr;
                    stopLossHintText.color = InvestorProTheme.NegativeRed;
                }
                else if (parsedSl.HasValue)
                {
                    stopLossHintText.text = $"Auto-sell all shares if price <= ${parsedSl.Value:F2}";
                    stopLossHintText.color = InvestorProTheme.WarningAmber;
                }
                else
                {
                    stopLossHintText.text = $"Optional: leave blank for none (must be < ${_lockedPrice:F2})";
                    stopLossHintText.color = InvestorProTheme.TextSubtle;
                }
            }

            if (!isMarketOpen)
            {
                error = "Market is closed. Orders can only be placed Mon-Fri, 10:00 AM - 4:00 PM.";
            }
            else if (_quantity < 1)
            {
                error = "Enter a quantity of at least 1 share.";
            }
            else if (_isBuyMode && totalUsd > cashNow + 1e-9d)
            {
                error = $"Insufficient cash. Need {InvestorProTheme.FormatCurrency(totalUsd - cashNow)} more.";
            }
            else if (!_isBuyMode && _quantity > sharesNow)
            {
                error = $"Insufficient shares. You currently own {sharesNow}.";
            }
            else if (!slValid)
            {
                error = slErr;
            }

            bool valid = error == null;
            if (confirmButton != null && confirmButton.interactable != valid) confirmButton.interactable = valid;
            if (validationText != null)
            {
                validationText.text = valid ? "$0.00 commission  |  Instant execution at locked price" : error;
                validationText.color = valid ? InvestorProTheme.TextMuted : InvestorProTheme.NegativeRed;
            }
        }
    }
}
