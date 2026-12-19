using StockSim.Core.Market;
using StockSim.Runtime.Session;
using TMPro;
using UnityEngine;

namespace StockSim.Runtime.Workstation.Views
{
    public sealed class PlaceholderTabView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private TMP_Text selectedCompanyText;
        [SerializeField] private bool trackSelectedCompany;

        private MarketSessionController _session;

        public void Bind(MarketSessionController session)
        {
            Unbind();
            _session = session;

            if (_session != null && trackSelectedCompany)
            {
                _session.OnCompanySelected += HandleCompanySelected;
                _session.OnPricesUpdated += RefreshSelectedCompany;
            }

            RefreshSelectedCompany();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_session != null && trackSelectedCompany)
            {
                _session.OnCompanySelected -= HandleCompanySelected;
                _session.OnPricesUpdated -= RefreshSelectedCompany;
            }
        }

        private void HandleCompanySelected(string companyId)
        {
            RefreshSelectedCompany();
        }

        public void RefreshSelectedCompany()
        {
            if (!trackSelectedCompany || selectedCompanyText == null || _session == null || !_session.IsInitialized)
            {
                return;
            }

            CompanyRuntimeState state = _session.GetSelectedCompanyState();
            if (state == null)
            {
                selectedCompanyText.text = "Selected Company: None";
                return;
            }

            CompanyDefinition def = state.Definition;
            selectedCompanyText.text =
                $"Selected Company: {def.CompanyName} ({def.Ticker})\n" +
                $"Sector: {def.Sector.ToDisplayName()}   |   Risk Tier: {def.RiskTier}   |   Live Price: {InvestorProTheme.FormatCurrency(state.CurrentPrice)} ({InvestorProTheme.FormatSignedPercent(state.TodayChangePercent)})";
        }
    }
}
