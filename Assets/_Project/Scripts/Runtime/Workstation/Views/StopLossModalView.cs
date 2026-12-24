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
    /// Compact modal for setting, editing, or clearing an optional Stop Loss on an owned holding (SDD v1.4 §6.3).
    /// </summary>
    public sealed class StopLossModalView : MonoBehaviour
    {
        [Header("Content")]
        [SerializeField] private TMP_Text companySubtitleText;
        [SerializeField] private TMP_Text currentPriceText;
        [SerializeField] private TMP_Text currentStopLossText;
        [SerializeField] private TMP_InputField priceInput;
        [SerializeField] private TMP_Text validationText;

        [Header("Buttons")]
        [SerializeField] private Button setButton;
        [SerializeField] private Button clearButton;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button backdropButton;

        private MarketSessionController _session;
        private string _companyId = string.Empty;

        public bool IsOpen => gameObject.activeSelf;
        public string CompanyId => _companyId;
        public TMP_InputField PriceInput => priceInput;
        public Button SetButton => setButton;
        public Button ClearButton => clearButton;

        public void Bind(MarketSessionController session)
        {
            Unbind();
            _session = session;

            if (priceInput != null)
            {
                priceInput.contentType = TMP_InputField.ContentType.DecimalNumber;
                priceInput.onValueChanged.RemoveAllListeners();
                priceInput.onValueChanged.AddListener(_ => RefreshValidation());
            }
            if (setButton != null)
            {
                setButton.onClick.RemoveAllListeners();
                setButton.onClick.AddListener(HandleSetClicked);
            }
            if (clearButton != null)
            {
                clearButton.onClick.RemoveAllListeners();
                clearButton.onClick.AddListener(HandleClearClicked);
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

            if (_session != null)
            {
                _session.OnPricesUpdated += HandleBackgroundUpdate;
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
                _session.OnPortfolioOrCashChanged -= HandleBackgroundUpdate;
            }
        }

        public void Open(string companyId)
        {
            if (_session == null || !_session.IsInitialized || string.IsNullOrEmpty(companyId)) return;
            HoldingState holding = _session.Session.Portfolio.GetHolding(companyId);
            CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(companyId);
            if (holding == null || holding.SharesOwned <= 0 || state == null) return;

            _companyId = companyId;
            if (companySubtitleText != null)
            {
                companySubtitleText.text = $"{state.Definition.CompanyName} ({state.Definition.Ticker})  |  {holding.SharesOwned} shares";
            }

            if (priceInput != null)
            {
                string initial = holding.StopLossPrice > 0.0d
                    ? holding.StopLossPrice.ToString("0.00", CultureInfo.InvariantCulture)
                    : string.Empty;
                priceInput.SetTextWithoutNotify(initial);
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            RefreshHeaderAndStatus();
            RefreshValidation();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        private void HandleBackgroundUpdate()
        {
            if (!IsOpen) return;
            HoldingState holding = _session?.Session?.Portfolio.GetHolding(_companyId);
            if (holding == null || holding.SharesOwned <= 0)
            {
                Close();
                return;
            }
            RefreshHeaderAndStatus();
            RefreshValidation();
        }

        private void RefreshHeaderAndStatus()
        {
            if (_session == null || !_session.IsInitialized) return;
            CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(_companyId);
            HoldingState holding = _session.Session.Portfolio.GetHolding(_companyId);
            if (state == null || holding == null) return;

            if (currentPriceText != null)
            {
                currentPriceText.text = $"Current Price: {InvestorProTheme.FormatCurrency(state.CurrentPrice)}";
            }
            if (currentStopLossText != null)
            {
                currentStopLossText.text = holding.StopLossPrice > 0.0d
                    ? $"Active Stop Loss: {InvestorProTheme.FormatCurrency(holding.StopLossPrice)}"
                    : "Active Stop Loss: None";
                currentStopLossText.color = holding.StopLossPrice > 0.0d
                    ? InvestorProTheme.WarningAmber
                    : InvestorProTheme.TextMuted;
            }
            if (clearButton != null)
            {
                clearButton.interactable = holding.StopLossPrice > 0.0d;
            }
        }

        private void RefreshValidation()
        {
            if (_session == null || !_session.IsInitialized) return;
            CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(_companyId);
            if (state == null) return;

            string raw = priceInput != null ? priceInput.text.Trim() : string.Empty;
            bool valid = false;
            string message;

            if (string.IsNullOrEmpty(raw))
            {
                message = $"Enter a price from $1.00 up to ${(state.CurrentPrice - 0.01d):F2}.";
            }
            else if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                message = "Enter a valid decimal price (e.g. 95.50).";
            }
            else if (!PortfolioService.ValidateStopLossPrice(parsed, state.CurrentPrice, out string err))
            {
                message = err;
            }
            else
            {
                valid = true;
                message = parsed > 0.0d
                    ? $"Auto-sells all shares if live price <= ${MathUtil.Round2(parsed):F2}."
                    : "Will clear Stop Loss.";
            }

            if (setButton != null && setButton.interactable != valid)
            {
                setButton.interactable = valid;
            }
            if (validationText != null)
            {
                validationText.text = message;
                validationText.color = valid ? InvestorProTheme.TextMuted : InvestorProTheme.NegativeRed;
            }
        }

        private void HandleSetClicked()
        {
            if (_session == null || !_session.IsInitialized) return;
            string raw = priceInput != null ? priceInput.text.Trim() : string.Empty;
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                RefreshValidation();
                return;
            }

            StopLossResult res = _session.SetStopLoss(_companyId, parsed);
            if (res.Success)
            {
                Close();
            }
            else if (validationText != null)
            {
                validationText.text = res.Message;
                validationText.color = InvestorProTheme.NegativeRed;
            }
        }

        private void HandleClearClicked()
        {
            if (_session == null || !_session.IsInitialized) return;
            _session.ClearStopLoss(_companyId);
            Close();
        }
    }
}
