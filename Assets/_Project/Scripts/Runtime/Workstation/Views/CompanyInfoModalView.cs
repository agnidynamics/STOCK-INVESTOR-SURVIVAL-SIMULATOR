using System;
using StockSim.Core.Market;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Graph;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    /// <summary>
    /// Non-pausing Company Information modal (SDD v1.2 §10.3).
    /// Displays all approved profile fields + Lifetime Daily-Closing-Price chart.
    /// </summary>
    public sealed class CompanyInfoModalView : MonoBehaviour
    {
        [Header("Profile Fields")]
        [SerializeField] private TMP_Text companyNameText;
        [SerializeField] private TMP_Text tickerSectorText;
        [SerializeField] private Image riskBadgeImage;
        [SerializeField] private TMP_Text riskBadgeText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text marketCapValueText;
        [SerializeField] private TMP_Text marketCapSizeText;
        [SerializeField] private TMP_Text dividendValueText;
        [SerializeField] private TMP_Text livePriceText;
        [SerializeField] private TMP_Text dayChangeText;
        [SerializeField] private TMP_Text trend30DValueText;
        [SerializeField] private TMP_Text range60DValueText;
        [SerializeField] private TMP_Text historicalBlurbsText;
        [SerializeField] private TMP_Text chartRefLabel;

        [Header("Lifetime Chart")]
        [SerializeField] private DynamicLineGraph lifetimeGraph;

        [Header("Actions")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button closeHeaderButton;
        [SerializeField] private Button backdropButton;
        [SerializeField] private Button tradeButton;

        private MarketSessionController _session;
        private Action<string> _onTradeClicked;

        public bool IsOpen => gameObject.activeSelf;
        public string CurrentCompanyId { get; private set; } = string.Empty;
        public DynamicLineGraph LifetimeGraph => lifetimeGraph;
        public Button CloseButton => closeButton;
        public Button TradeButton => tradeButton;

        public void Bind(MarketSessionController session, Action<string> onTradeClicked)
        {
            Unbind();
            _session = session;
            _onTradeClicked = onTradeClicked;

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }
            if (closeHeaderButton != null)
            {
                closeHeaderButton.onClick.RemoveAllListeners();
                closeHeaderButton.onClick.AddListener(Close);
            }
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveAllListeners();
                backdropButton.onClick.AddListener(Close);
            }
            if (tradeButton != null)
            {
                tradeButton.onClick.RemoveAllListeners();
                tradeButton.onClick.AddListener(() =>
                {
                    string id = CurrentCompanyId;
                    Close();
                    if (!string.IsNullOrEmpty(id))
                    {
                        _session?.SelectCompany(id);
                        _onTradeClicked?.Invoke(id);
                    }
                });
            }

            if (_session != null)
            {
                _session.OnPricesUpdated += HandleLiveUpdate;
                _session.OnClockUpdated += HandleLiveUpdate;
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
                _session.OnPricesUpdated -= HandleLiveUpdate;
                _session.OnClockUpdated -= HandleLiveUpdate;
            }
        }

        public void Open(string companyId)
        {
            if (_session == null || !_session.IsInitialized || string.IsNullOrEmpty(companyId)) return;
            CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(companyId);
            if (state == null) return;

            CurrentCompanyId = companyId;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();

            // Non-pausing rule (SDD v1.2 §10.3): never pause GameClock here!
            Refresh(state);
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        private void HandleLiveUpdate()
        {
            if (!IsOpen || _session == null || !_session.IsInitialized) return;
            CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(CurrentCompanyId);
            if (state != null) Refresh(state);
        }

        private void Refresh(CompanyRuntimeState state)
        {
            CompanyDefinition def = state.Definition;

            if (companyNameText != null) companyNameText.text = def.CompanyName;
            if (tickerSectorText != null) tickerSectorText.text = $"{def.Ticker}   |   {def.Sector.ToDisplayName()}";
            if (descriptionText != null) descriptionText.text = def.BusinessDescription;

            InvestorProTheme.GetRiskBadgeColors(def.RiskTier, out Color bg, out Color fg);
            if (riskBadgeImage != null) riskBadgeImage.color = bg;
            if (riskBadgeText != null)
            {
                riskBadgeText.text = def.RiskTier.ToString();
                riskBadgeText.color = fg;
            }

            if (marketCapValueText != null) marketCapValueText.text = InvestorProTheme.FormatMarketCap(def.MarketCapitalizationUsd);
            if (marketCapSizeText != null) marketCapSizeText.text = InvestorProTheme.FormatSizeCategory(def.SizeCategory);

            if (dividendValueText != null)
            {
                if (def.RiskTier == RiskTier.Safe && def.MonthlyDividendPerShare > 0.0d)
                {
                    dividendValueText.text = $"{InvestorProTheme.FormatCurrency(def.MonthlyDividendPerShare)} / share";
                    dividendValueText.color = InvestorProTheme.PositiveGreen;
                }
                else
                {
                    dividendValueText.text = "None";
                    dividendValueText.color = InvestorProTheme.TextSubtle;
                }
            }

            if (livePriceText != null) livePriceText.text = InvestorProTheme.FormatCurrency(state.CurrentPrice);
            if (dayChangeText != null)
            {
                dayChangeText.text = $"Today: {InvestorProTheme.FormatSignedCurrency(state.TodayChangeUsd)} ({InvestorProTheme.FormatSignedPercent(state.TodayChangePercent)})";
                dayChangeText.color = InvestorProTheme.GetDeltaColor(state.TodayChangeUsd);
            }

            if (trend30DValueText != null)
            {
                double trend30 = state.Get30DayTrendPercent();
                trend30DValueText.text = InvestorProTheme.FormatSignedPercent(trend30);
                trend30DValueText.color = InvestorProTheme.GetDeltaColor(trend30);
            }

            if (range60DValueText != null)
            {
                if (state.TryGet60DayRange(out double low60, out double high60))
                {
                    range60DValueText.text = $"{InvestorProTheme.FormatCurrency(low60)} - {InvestorProTheme.FormatCurrency(high60)}";
                }
                else
                {
                    range60DValueText.text = "-";
                }
            }

            if (historicalBlurbsText != null)
            {
                if (state.HistoricalNewsBlurbs != null && state.HistoricalNewsBlurbs.Count > 0)
                {
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < state.HistoricalNewsBlurbs.Count; i++)
                    {
                        if (i > 0) sb.AppendLine();
                        sb.Append("- ").Append(state.HistoricalNewsBlurbs[i]);
                    }
                    historicalBlurbsText.text = sb.ToString();
                }
                else
                {
                    historicalBlurbsText.text = "No major historical catalysts recorded.";
                }
            }

            if (chartRefLabel != null)
            {
                bool hasPreSim = state.DailyClosingHistory != null
                    && state.DailyClosingHistory.Count > 0
                    && state.DailyClosingHistory[0].DayNumber <= 0;
                double refPrice = hasPreSim ? state.DailyClosingHistory[0].ClosePrice : def.InitialSharePrice;
                string prefix = hasPreSim ? "Ref (60D Start)" : "Ref (Start)";
                chartRefLabel.text = $"{prefix}: {InvestorProTheme.FormatCurrency(refPrice)}";
            }

            if (lifetimeGraph != null)
            {
                lifetimeGraph.SetLifetimeData(state);
            }
        }
    }
}
