using System;
using StockSim.Core.Market;
using StockSim.Core.Portfolio;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Graph;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    /// <summary>
    /// Tab 2 — Trading View (SDD v1.2 §7, §8, §10.3).
    /// Displays selected company header, Your Position strip, event-driven Intraday DynamicLineGraph,
    /// Company Info button, and Buy/Sell buttons (opening the price-locked modal).
    /// </summary>
    public sealed class TradingTabView : MonoBehaviour
    {
        [Header("Company Header")]
        [SerializeField] private TMP_Text companyNameText;
        [SerializeField] private TMP_Text tickerSectorText;
        [SerializeField] private Image riskBadgeImage;
        [SerializeField] private TMP_Text riskBadgeText;
        [SerializeField] private TMP_Text dividendBadgeText;
        [SerializeField] private TMP_Text livePriceText;
        [SerializeField] private TMP_Text openPriceText;
        [SerializeField] private TMP_Text dayChangeText;
        [SerializeField] private Button companyInfoButton;

        [Header("Your Position Strip")]
        [SerializeField] private GameObject positionEmptyState;
        [SerializeField] private GameObject positionActiveState;
        [SerializeField] private TMP_Text posSharesText;
        [SerializeField] private TMP_Text posAvgCostText;
        [SerializeField] private TMP_Text posMarketValueText;
        [SerializeField] private TMP_Text posUnrealizedPnLText;
        [SerializeField] private TMP_Text posStopLossText;
        [SerializeField] private Button editStopLossButton;
        [SerializeField] private TMP_Text editStopLossLabel;

        [Header("Intraday Chart")]
        [SerializeField] private TMP_Text chartRefLabel;
        [SerializeField] private DynamicLineGraph intradayGraph;

        [Header("Actions")]
        [SerializeField] private TMP_Text marketStatusHintText;
        [SerializeField] private Button buyButton;
        [SerializeField] private CanvasGroup buyCanvasGroup;
        [SerializeField] private Button sellButton;
        [SerializeField] private CanvasGroup sellCanvasGroup;

        private MarketSessionController _session;
        private Action<string> _onCompanyInfoClicked;
        private Action<string> _onBuyClicked;
        private Action<string> _onSellClicked;
        private Action<string> _onEditStopLossClicked;
        private bool _hasButtonState;
        private MarketStatus _lastMarketStatus;
        private bool _lastCanBuy;
        private bool _lastCanSell;

        public DynamicLineGraph IntradayGraph => intradayGraph;
        public Button BuyButton => buyButton;
        public Button SellButton => sellButton;
        public Button CompanyInfoButton => companyInfoButton;
        public Button EditStopLossButton => editStopLossButton;

        public void Bind(
            MarketSessionController session,
            Action<string> onCompanyInfoClicked,
            Action<string> onBuyClicked,
            Action<string> onSellClicked,
            Action<string> onEditStopLossClicked = null)
        {
            Unbind();
            _session = session;
            _onCompanyInfoClicked = onCompanyInfoClicked;
            _onBuyClicked = onBuyClicked;
            _onSellClicked = onSellClicked;
            _onEditStopLossClicked = onEditStopLossClicked;

            if (companyInfoButton != null)
            {
                companyInfoButton.onClick.RemoveAllListeners();
                companyInfoButton.onClick.AddListener(() =>
                {
                    string id = ResolveSelectedCompanyId();
                    if (!string.IsNullOrEmpty(id)) _onCompanyInfoClicked?.Invoke(id);
                });
            }
            if (buyButton != null)
            {
                buyButton.onClick.RemoveAllListeners();
                buyButton.onClick.AddListener(() =>
                {
                    string id = ResolveSelectedCompanyId();
                    if (!string.IsNullOrEmpty(id)) _onBuyClicked?.Invoke(id);
                });
            }
            if (sellButton != null)
            {
                sellButton.onClick.RemoveAllListeners();
                sellButton.onClick.AddListener(() =>
                {
                    string id = ResolveSelectedCompanyId();
                    if (!string.IsNullOrEmpty(id)) _onSellClicked?.Invoke(id);
                });
            }
            if (editStopLossButton != null)
            {
                editStopLossButton.onClick.RemoveAllListeners();
                editStopLossButton.onClick.AddListener(() =>
                {
                    string id = ResolveSelectedCompanyId();
                    if (!string.IsNullOrEmpty(id)) _onEditStopLossClicked?.Invoke(id);
                });
            }

            if (_session != null)
            {
                _session.OnCompanySelected += HandleCompanySelected;
                _session.OnPricesUpdated += RefreshAll;
                _session.OnClockUpdated += HandleClockUpdated;
                _session.OnPortfolioOrCashChanged += RefreshPositionAndButtons;
                _session.OnSessionInitialized += RefreshAll;
            }

            _hasButtonState = false;
            RefreshAll();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_session != null)
            {
                _session.OnCompanySelected -= HandleCompanySelected;
                _session.OnPricesUpdated -= RefreshAll;
                _session.OnClockUpdated -= HandleClockUpdated;
                _session.OnPortfolioOrCashChanged -= RefreshPositionAndButtons;
                _session.OnSessionInitialized -= RefreshAll;
            }
        }

        private void HandleClockUpdated()
        {
            if (_session == null || !_session.IsInitialized) return;

            MarketStatus status = _session.CurrentMarketStatus;
            bool statusChanged = !_hasButtonState || status != _lastMarketStatus;
            if (statusChanged || status == MarketStatus.MarketOpen)
            {
                RefreshAll();
            }
        }

        private void HandleCompanySelected(string companyId)
        {
            RefreshAll();
        }

        private string ResolveSelectedCompanyId()
        {
            if (_session == null || !_session.IsInitialized) return string.Empty;
            if (!string.IsNullOrEmpty(_session.SelectedCompanyId)) return _session.SelectedCompanyId;
            var sorted = _session.GetCompaniesSortedByMarketCap();
            if (sorted.Count > 0)
            {
                _session.SelectCompany(sorted[0].Definition.CompanyId);
                return sorted[0].Definition.CompanyId;
            }
            return string.Empty;
        }

        public void RefreshAll()
        {
            if (_session == null || !_session.IsInitialized) return;

            string companyId = ResolveSelectedCompanyId();
            CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(companyId);
            if (state == null) return;

            CompanyDefinition def = state.Definition;

            if (companyNameText != null) companyNameText.text = def.CompanyName;
            if (tickerSectorText != null) tickerSectorText.text = $"{def.Ticker}   |   {def.Sector.ToDisplayName()}   |   {InvestorProTheme.FormatMarketCap(def.MarketCapitalizationUsd)}";

            InvestorProTheme.GetRiskBadgeColors(def.RiskTier, out Color badgeBg, out Color badgeFg);
            if (riskBadgeImage != null) riskBadgeImage.color = badgeBg;
            if (riskBadgeText != null)
            {
                riskBadgeText.text = def.RiskTier.ToString();
                riskBadgeText.color = badgeFg;
            }

            if (dividendBadgeText != null)
            {
                bool hasDiv = def.RiskTier == RiskTier.Safe && def.MonthlyDividendPerShare > 0.0d;
                dividendBadgeText.gameObject.SetActive(hasDiv);
                if (hasDiv)
                {
                    dividendBadgeText.text = $"{InvestorProTheme.FormatCurrency(def.MonthlyDividendPerShare)} / mo div";
                }
            }

            if (livePriceText != null) livePriceText.text = InvestorProTheme.FormatCurrency(state.CurrentPrice);
            if (openPriceText != null) openPriceText.text = $"Open: {InvestorProTheme.FormatCurrency(state.OpenPrice)}";
            if (dayChangeText != null)
            {
                dayChangeText.text = $"{InvestorProTheme.FormatSignedCurrency(state.TodayChangeUsd)} ({InvestorProTheme.FormatSignedPercent(state.TodayChangePercent)})";
                dayChangeText.color = InvestorProTheme.GetDeltaColor(state.TodayChangeUsd);
            }

            if (chartRefLabel != null)
            {
                double refPx = _session.Session.Clock.IsMarketOpen || _session.Session.Clock.MarketClosedToday
                    ? state.OpenPrice
                    : state.PreviousClose;
                string refName = _session.Session.Clock.IsMarketOpen || _session.Session.Clock.MarketClosedToday
                    ? "Ref (Open)"
                    : "Prev Close";
                chartRefLabel.text = $"{refName}: {InvestorProTheme.FormatCurrency(refPx)}";
            }

            if (intradayGraph != null)
            {
                var clock = _session.Session.Clock;
                intradayGraph.SetIntradayData(
                    state,
                    clock.InGameSeconds,
                    clock.IsWeekday,
                    clock.IsMarketOpen,
                    clock.MarketClosedToday);
            }

            RefreshPositionAndButtons();
        }

        private void RefreshPositionAndButtons()
        {
            if (_session == null || !_session.IsInitialized) return;

            string companyId = ResolveSelectedCompanyId();
            CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(companyId);
            HoldingState holding = _session.Session.Portfolio.GetHolding(companyId);
            int owned = holding != null ? holding.SharesOwned : 0;

            bool hasHolding = holding != null && owned > 0 && state != null;
            if (positionEmptyState != null) positionEmptyState.SetActive(!hasHolding);
            if (positionActiveState != null) positionActiveState.SetActive(hasHolding);

            if (hasHolding)
            {
                double marketVal = MathUtil.Round2(owned * state.CurrentPrice);
                double unrealizedUsd = MathUtil.Round2(marketVal - holding.RemainingCostBasis);
                double unrealizedPct = holding.RemainingCostBasis > 0.0d
                    ? MathUtil.Round2((unrealizedUsd / holding.RemainingCostBasis) * 100.0d)
                    : 0.00d;

                if (posSharesText != null) posSharesText.text = owned.ToString();
                if (posAvgCostText != null) posAvgCostText.text = InvestorProTheme.FormatCurrency(holding.AveragePurchasePrice);
                if (posMarketValueText != null) posMarketValueText.text = InvestorProTheme.FormatCurrency(marketVal);
                if (posUnrealizedPnLText != null)
                {
                    posUnrealizedPnLText.text = $"{InvestorProTheme.FormatSignedCurrency(unrealizedUsd)} ({InvestorProTheme.FormatSignedPercent(unrealizedPct)})";
                    posUnrealizedPnLText.color = InvestorProTheme.GetDeltaColor(unrealizedUsd);
                }
                if (posStopLossText != null)
                {
                    bool hasSl = holding.StopLossPrice > 0.0d;
                    posStopLossText.text = hasSl
                        ? InvestorProTheme.FormatCurrency(holding.StopLossPrice)
                        : "None";
                    posStopLossText.color = hasSl ? InvestorProTheme.WarningAmber : InvestorProTheme.TextMuted;
                }
                if (editStopLossLabel != null)
                {
                    editStopLossLabel.text = holding.StopLossPrice > 0.0d ? "Edit SL" : "Set SL";
                }
            }

            MarketStatus status = _session.CurrentMarketStatus;
            if (!_hasButtonState || status != _lastMarketStatus)
            {
                _lastMarketStatus = status;
                if (marketStatusHintText != null)
                {
                    switch (status)
                    {
                        case MarketStatus.MarketOpen:
                            marketStatusHintText.text = "Market Open  |  Instant execution  |  $0.00 commission";
                            marketStatusHintText.color = InvestorProTheme.PositiveGreen;
                            break;
                        case MarketStatus.PreMarket:
                            marketStatusHintText.text = "Market Opens at 10:00 AM  |  Trading disabled";
                            marketStatusHintText.color = InvestorProTheme.WarningAmber;
                            break;
                        case MarketStatus.Weekend:
                            marketStatusHintText.text = "Market Closed - Weekend  |  Exit desk to Shop, Pay Loan, or Sleep";
                            marketStatusHintText.color = InvestorProTheme.WarningAmber;
                            break;
                        default:
                            marketStatusHintText.text = "Market Closed  |  Trading disabled until 10:00 AM";
                            marketStatusHintText.color = InvestorProTheme.NeutralSlate;
                            break;
                    }
                }
            }

            bool canBuy = _session.CanBuyShares;
            bool canSell = _session.CanSellShares(companyId);

            if (!_hasButtonState || canBuy != _lastCanBuy)
            {
                _lastCanBuy = canBuy;
                ApplyButtonInteractableState(buyButton, buyCanvasGroup, canBuy);
            }

            if (!_hasButtonState || canSell != _lastCanSell)
            {
                _lastCanSell = canSell;
                ApplyButtonInteractableState(sellButton, sellCanvasGroup, canSell);
            }

            _hasButtonState = true;
        }

        private static void ApplyButtonInteractableState(Button button, CanvasGroup canvasGroup, bool interactable)
        {
            if (button != null)
            {
                if (!interactable && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == button.gameObject)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }

                if (button.interactable != interactable)
                {
                    button.interactable = interactable;
                }
            }

            if (canvasGroup != null)
            {
                float targetAlpha = interactable ? 1.0f : 0.38f;
                if (!Mathf.Approximately(canvasGroup.alpha, targetAlpha))
                {
                    canvasGroup.alpha = targetAlpha;
                }
            }
        }
    }
}
