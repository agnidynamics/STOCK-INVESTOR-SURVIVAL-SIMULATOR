using StockSim.Runtime.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    public sealed class MonitorFooterView : MonoBehaviour
    {
        [SerializeField] private TMP_Text cashText;
        [SerializeField] private TMP_Text portfolioValueText;
        [SerializeField] private TMP_Text dayPnLText;
        [SerializeField] private Button exitDeskButton;

        private MarketSessionController _session;

        public void Bind(MarketSessionController session)
        {
            Unbind();
            _session = session;

            if (exitDeskButton != null)
            {
                exitDeskButton.onClick.RemoveAllListeners();
                exitDeskButton.onClick.AddListener(() => _session?.RequestExitDesk());
            }

            if (_session != null)
            {
                _session.OnPortfolioOrCashChanged += Refresh;
                _session.OnPricesUpdated += Refresh;
            }

            Refresh();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_session != null)
            {
                _session.OnPortfolioOrCashChanged -= Refresh;
                _session.OnPricesUpdated -= Refresh;
            }
        }

        public void Refresh()
        {
            if (_session == null || !_session.IsInitialized) return;

            double cash = _session.Session.Financials.AvailableCash;
            double portfolioVal = _session.GetPortfolioMarketValue();
            double dayPnlUsd = _session.GetDayPnLUsd();
            double dayPnlPct = _session.GetDayPnLPercent();

            if (cashText != null)
            {
                cashText.text = InvestorProTheme.FormatCurrency(cash);
            }
            if (portfolioValueText != null)
            {
                portfolioValueText.text = InvestorProTheme.FormatCurrency(portfolioVal);
            }
            if (dayPnLText != null)
            {
                dayPnLText.text = $"{InvestorProTheme.FormatSignedCurrency(dayPnlUsd)} ({InvestorProTheme.FormatSignedPercent(dayPnlPct)})";
                dayPnLText.color = InvestorProTheme.GetDeltaColor(dayPnlUsd);
            }
        }
    }
}
