using StockSim.Core.News;
using StockSim.Runtime.Session;
using UnityEngine;

namespace StockSim.Runtime.Workstation.Views
{
    public enum InvestorProTab
    {
        Companies = 0,
        Trading = 1,
        Portfolio = 2,
        TodaysNews = 3
    }

    public sealed class InvestorProMonitorController : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private MarketSessionController sessionController;
        [SerializeField] private Canvas worldCanvas;

        [Header("Shell & Tab Views")]
        [SerializeField] private MonitorHeaderView headerView;
        [SerializeField] private MonitorFooterView footerView;
        [SerializeField] private CompaniesTabView companiesTab;
        [SerializeField] private TradingTabView tradingTab;
        [SerializeField] private PortfolioTabView portfolioTab;
        [SerializeField] private TodaysNewsTabView todaysNewsTab;

        [Header("Overlays & Modals")]
        [SerializeField] private CompanyInfoModalView companyInfoModal;
        [SerializeField] private TradeModalView tradeModal;
        [SerializeField] private BreakingNewsToastView breakingToast;

        public InvestorProTab ActiveTab { get; private set; } = InvestorProTab.Companies;
        public MarketSessionController SessionController => sessionController;
        public CompaniesTabView CompaniesTab => companiesTab;
        public TradingTabView TradingTab => tradingTab;
        public PortfolioTabView PortfolioTab => portfolioTab;
        public TodaysNewsTabView TodaysNewsTab => todaysNewsTab;
        public CompanyInfoModalView CompanyInfoModal => companyInfoModal;
        public TradeModalView TradeModal => tradeModal;
        public BreakingNewsToastView BreakingToast => breakingToast;

        private void Start()
        {
            if (worldCanvas == null) worldCanvas = GetComponent<Canvas>();
            if (worldCanvas != null && worldCanvas.worldCamera == null)
            {
                worldCanvas.worldCamera = Camera.main;
            }

            if (sessionController == null)
            {
                sessionController = FindAnyObjectByType<MarketSessionController>();
            }

            if (sessionController == null)
            {
                Debug.LogError("[InvestorProMonitorController] No MarketSessionController found in scene.");
                return;
            }

            BindAll();
        }

        private void OnDestroy()
        {
            if (sessionController != null)
            {
                sessionController.OnBreakingNewsPublished -= HandleBreakingNews;
            }
        }

        public void BindAll()
        {
            if (sessionController == null) return;

            if (headerView != null) headerView.Bind(sessionController, SwitchToTab);
            if (footerView != null) footerView.Bind(sessionController);

            if (companiesTab != null)
            {
                companiesTab.Bind(
                    sessionController,
                    OpenCompanyInfo,
                    _ => SwitchToTab(InvestorProTab.Trading));
            }

            if (tradingTab != null)
            {
                tradingTab.Bind(
                    sessionController,
                    OpenCompanyInfo,
                    OpenBuyModal,
                    OpenSellModal);
            }

            if (portfolioTab != null)
            {
                portfolioTab.Bind(
                    sessionController,
                    _ => SwitchToTab(InvestorProTab.Trading),
                    OpenSellModal,
                    () => SwitchToTab(InvestorProTab.Companies));
            }

            if (todaysNewsTab != null) todaysNewsTab.Bind(sessionController);

            if (companyInfoModal != null)
            {
                companyInfoModal.Bind(
                    sessionController,
                    _ => SwitchToTab(InvestorProTab.Trading));
            }

            if (tradeModal != null) tradeModal.Bind(sessionController);
            if (breakingToast != null) breakingToast.Initialize(() => SwitchToTab(InvestorProTab.TodaysNews));

            sessionController.OnBreakingNewsPublished -= HandleBreakingNews;
            sessionController.OnBreakingNewsPublished += HandleBreakingNews;

            SwitchToTab(InvestorProTab.Companies);
        }

        public void SwitchToTab(InvestorProTab tab)
        {
            ActiveTab = tab;

            if (companiesTab != null) companiesTab.gameObject.SetActive(tab == InvestorProTab.Companies);
            if (tradingTab != null) tradingTab.gameObject.SetActive(tab == InvestorProTab.Trading);
            if (portfolioTab != null) portfolioTab.gameObject.SetActive(tab == InvestorProTab.Portfolio);
            if (todaysNewsTab != null) todaysNewsTab.gameObject.SetActive(tab == InvestorProTab.TodaysNews);

            if (headerView != null) headerView.SetActiveTab(tab);

            if (tab == InvestorProTab.Trading && tradingTab != null)
            {
                tradingTab.RefreshAll();
            }
            if (tab == InvestorProTab.Portfolio && portfolioTab != null)
            {
                portfolioTab.RefreshAll();
            }
            if (tab == InvestorProTab.TodaysNews && todaysNewsTab != null)
            {
                todaysNewsTab.RefreshAll();
                if (breakingToast != null) breakingToast.Hide();
            }
        }

        public void OpenCompanyInfo(string companyId)
        {
            if (companyInfoModal != null)
            {
                companyInfoModal.Open(companyId);
            }
        }

        public void OpenBuyModal(string companyId)
        {
            if (tradeModal != null)
            {
                tradeModal.OpenBuy(companyId);
            }
        }

        public void OpenSellModal(string companyId)
        {
            if (tradeModal != null)
            {
                tradeModal.OpenSell(companyId);
            }
        }

        public void DismissBreakingToast()
        {
            if (breakingToast != null) breakingToast.Hide();
        }

        private void HandleBreakingNews(NewsApplicationResult result, double triggerSeconds)
        {
            if (ActiveTab == InvestorProTab.TodaysNews)
            {
                if (todaysNewsTab != null) todaysNewsTab.RefreshAll();
                return;
            }

            if (breakingToast != null)
            {
                breakingToast.Show(result, triggerSeconds);
            }
        }
    }
}
