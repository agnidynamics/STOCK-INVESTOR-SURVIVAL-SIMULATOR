using System;
using System.Collections.Generic;
using StockSim.Core.Portfolio;
using StockSim.Runtime.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    /// <summary>
    /// Tab 3 — Portfolio View (SDD v1.2 §9).
    /// Displays top KPI strip, live-updating A-Z holdings table, and clean empty state.
    /// Event-driven ONLY (zero per-frame Update loop).
    /// </summary>
    public sealed class PortfolioTabView : MonoBehaviour
    {
        [Header("Top KPI Strip")]
        [SerializeField] private TMP_Text cashKpiText;
        [SerializeField] private TMP_Text investedKpiText;
        [SerializeField] private TMP_Text portfolioValueKpiText;
        [SerializeField] private TMP_Text unrealizedPnLKpiText;
        [SerializeField] private TMP_Text estDividendsKpiText;

        [Header("Holdings List")]
        [SerializeField] private GameObject tableContainer;
        [SerializeField] private Transform rowsContainer;
        [SerializeField] private HoldingRowView rowTemplate;

        [Header("Empty State")]
        [SerializeField] private GameObject emptyStatePanel;
        [SerializeField] private Button browseCompaniesButton;

        private readonly List<HoldingRowView> _rows = new List<HoldingRowView>();
        private MarketSessionController _session;
        private Action<string> _onTradeClicked;
        private Action<string> _onSellClicked;
        private Action _onBrowseCompaniesClicked;

        public int HoldingRowCount => _rows.Count;

        public void Bind(
            MarketSessionController session,
            Action<string> onTradeClicked,
            Action<string> onSellClicked,
            Action onBrowseCompaniesClicked)
        {
            Unbind();
            _session = session;
            _onTradeClicked = onTradeClicked;
            _onSellClicked = onSellClicked;
            _onBrowseCompaniesClicked = onBrowseCompaniesClicked;

            if (browseCompaniesButton != null)
            {
                browseCompaniesButton.onClick.RemoveAllListeners();
                browseCompaniesButton.onClick.AddListener(() => _onBrowseCompaniesClicked?.Invoke());
            }

            if (_session != null)
            {
                _session.OnPortfolioOrCashChanged += RefreshAll;
                _session.OnPricesUpdated += RefreshAll;
                _session.OnClockUpdated += RefreshAll;
                _session.OnSessionInitialized += RefreshAll;
            }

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
                _session.OnPortfolioOrCashChanged -= RefreshAll;
                _session.OnPricesUpdated -= RefreshAll;
                _session.OnClockUpdated -= RefreshAll;
                _session.OnSessionInitialized -= RefreshAll;
            }
        }

        public void RefreshAll()
        {
            if (_session == null || !_session.IsInitialized) return;

            double cash = _session.Session.Financials.AvailableCash;
            double invested = _session.GetTotalInvestedCostBasis();
            double portfolioVal = _session.GetPortfolioMarketValue();
            double unrealizedUsd = _session.GetTotalUnrealizedPnLUsd();
            double unrealizedPct = _session.GetTotalUnrealizedPnLPercent();
            double estDividends = _session.GetEstimatedMonthlyDividends();

            if (cashKpiText != null) cashKpiText.text = InvestorProTheme.FormatCurrency(cash);
            if (investedKpiText != null) investedKpiText.text = InvestorProTheme.FormatCurrency(invested);
            if (portfolioValueKpiText != null) portfolioValueKpiText.text = InvestorProTheme.FormatCurrency(portfolioVal);
            if (unrealizedPnLKpiText != null)
            {
                unrealizedPnLKpiText.text = $"{InvestorProTheme.FormatSignedCurrency(unrealizedUsd)} ({InvestorProTheme.FormatSignedPercent(unrealizedPct)})";
                unrealizedPnLKpiText.color = InvestorProTheme.GetDeltaColor(unrealizedUsd);
            }
            if (estDividendsKpiText != null)
            {
                estDividendsKpiText.text = $"{InvestorProTheme.FormatCurrency(estDividends)}/mo";
                estDividendsKpiText.color = estDividends > 0.0d ? InvestorProTheme.PositiveGreen : InvestorProTheme.TextSubtle;
            }

            List<HoldingValuation> valuations = _session.Session.Portfolio.GetValuationsSortedByCompanyName(
                _session.Session.PricingEngine.CompaniesById);

            bool hasHoldings = valuations.Count > 0;
            if (emptyStatePanel != null) emptyStatePanel.SetActive(!hasHoldings);
            if (tableContainer != null) tableContainer.SetActive(hasHoldings);

            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i] != null) Destroy(_rows[i].gameObject);
            }
            _rows.Clear();

            if (!hasHoldings || rowTemplate == null || rowsContainer == null)
            {
                return;
            }

            rowTemplate.gameObject.SetActive(false);
            bool isMarketOpen = _session.Session.Clock.IsMarketOpen;

            for (int i = 0; i < valuations.Count; i++)
            {
                HoldingValuation v = valuations[i];
                HoldingRowView row = Instantiate(rowTemplate, rowsContainer);
                row.name = $"Holding_{v.Ticker}";
                row.gameObject.SetActive(true);
                row.Bind(v, (i % 2) == 1, isMarketOpen, HandleTradeClicked, HandleSellClicked);
                _rows.Add(row);
            }
        }

        private void HandleTradeClicked(string companyId)
        {
            _session?.SelectCompany(companyId);
            _onTradeClicked?.Invoke(companyId);
        }

        private void HandleSellClicked(string companyId)
        {
            _onSellClicked?.Invoke(companyId);
        }
    }
}
