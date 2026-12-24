using System;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Core.Portfolio;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Cursor;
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
        [SerializeField] private MonitorCursorController cursorController;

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
        [SerializeField] private StopLossModalView stopLossModal;
        [SerializeField] private BreakingNewsToastView breakingToast;
        [SerializeField] private StopLossToastView stopLossToast;

        public InvestorProTab ActiveTab { get; private set; } = InvestorProTab.Companies;
        public MarketSessionController SessionController => sessionController;
        public MonitorCursorController CursorController => cursorController;
        public CompaniesTabView CompaniesTab => companiesTab;
        public TradingTabView TradingTab => tradingTab;
        public PortfolioTabView PortfolioTab => portfolioTab;
        public TodaysNewsTabView TodaysNewsTab => todaysNewsTab;
        public CompanyInfoModalView CompanyInfoModal => companyInfoModal;
        public TradeModalView TradeModal => tradeModal;
        public StopLossModalView StopLossModal => stopLossModal;
        public BreakingNewsToastView BreakingToast => breakingToast;
        public StopLossToastView StopLossToast => stopLossToast;

        public bool HasOpenModal =>
            (stopLossModal != null && stopLossModal.IsOpen) ||
            (tradeModal != null && tradeModal.IsOpen) ||
            (companyInfoModal != null && companyInfoModal.IsOpen);

        public event Action OnExitDeskRequested;

        private void Start()
        {
            if (worldCanvas == null) worldCanvas = GetComponent<Canvas>();
            if (worldCanvas != null && worldCanvas.worldCamera == null)
            {
                worldCanvas.worldCamera = Camera.main;
            }
            if (cursorController == null)
            {
                cursorController = GetComponent<MonitorCursorController>();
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
                sessionController.OnStopLossTriggered -= HandleStopLossTriggered;
                sessionController.OnExitDeskRequested -= HandleExitDeskRequested;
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
                    OpenSellModal,
                    OpenStopLossModal);
            }

            if (portfolioTab != null)
            {
                portfolioTab.Bind(
                    sessionController,
                    _ => SwitchToTab(InvestorProTab.Trading),
                    OpenSellModal,
                    () => SwitchToTab(InvestorProTab.Companies),
                    OpenStopLossModal);
            }

            if (todaysNewsTab != null)
            {
                todaysNewsTab.Bind(sessionController, OpenStockInTrading, FilterSectorInCompanies);
            }

            if (companyInfoModal != null)
            {
                companyInfoModal.Bind(
                    sessionController,
                    _ => SwitchToTab(InvestorProTab.Trading));
            }

            if (tradeModal != null) tradeModal.Bind(sessionController);
            if (stopLossModal != null) stopLossModal.Bind(sessionController);
            if (breakingToast != null) breakingToast.Initialize(() => SwitchToTab(InvestorProTab.TodaysNews));
            if (stopLossToast != null) stopLossToast.Initialize();

            sessionController.OnBreakingNewsPublished -= HandleBreakingNews;
            sessionController.OnBreakingNewsPublished += HandleBreakingNews;
            sessionController.OnStopLossTriggered -= HandleStopLossTriggered;
            sessionController.OnStopLossTriggered += HandleStopLossTriggered;
            sessionController.OnExitDeskRequested -= HandleExitDeskRequested;
            sessionController.OnExitDeskRequested += HandleExitDeskRequested;

            SwitchToTab(InvestorProTab.Companies);
        }

        public void SetTradingModeActive(bool active, Camera activeCamera = null)
        {
            if (cursorController == null)
            {
                cursorController = GetComponent<MonitorCursorController>();
            }

            if (active)
            {
                Camera cam = activeCamera != null ? activeCamera : Camera.main;
                if (worldCanvas != null && cam != null)
                {
                    worldCanvas.worldCamera = cam;
                }
                cursorController?.Activate(cam);
            }
            else
            {
                cursorController?.Deactivate();
                // SDD v1.4 §6.2: always reset clock speed back to 1x on exiting Trading Mode.
                sessionController?.ClockController?.ResetSpeedTo1x();
            }
        }

        public bool TryCloseTopModal()
        {
            if (stopLossModal != null && stopLossModal.IsOpen)
            {
                stopLossModal.Close();
                return true;
            }

            if (tradeModal != null && tradeModal.IsOpen)
            {
                tradeModal.Close();
                return true;
            }

            if (companyInfoModal != null && companyInfoModal.IsOpen)
            {
                companyInfoModal.Close();
                return true;
            }

            return false;
        }

        /// <summary>
        /// Safely aborts Trading Mode (SDD v1.3 §6.2): cancels any open unconfirmed TradeModal,
        /// StopLossModal, or CompanyInfoModal with zero cash/holding mutation, clears TMP_InputField
        /// focus, disables the virtual cursor, and resets clock speed to 1x.
        /// </summary>
        public void ForceExitTradingMode(string reason)
        {
            if (stopLossModal != null && stopLossModal.IsOpen)
            {
                stopLossModal.Close();
            }

            if (tradeModal != null && tradeModal.IsOpen)
            {
                tradeModal.Close();
            }

            if (companyInfoModal != null && companyInfoModal.IsOpen)
            {
                companyInfoModal.Close();
            }

            cursorController?.ClearTextInputFocus();
            SetTradingModeActive(false);
        }

        private void HandleExitDeskRequested()
        {
            OnExitDeskRequested?.Invoke();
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

        public void OpenStockInTrading(string companyId)
        {
            if (sessionController == null || string.IsNullOrEmpty(companyId)) return;
            sessionController.SelectCompany(companyId);
            SwitchToTab(InvestorProTab.Trading);
            DismissBreakingToast();
        }

        public void FilterSectorInCompanies(MarketSector sector)
        {
            SwitchToTab(InvestorProTab.Companies);
            companiesTab?.SetSectorFilter(sector);
        }

        public void OpenStopLossModal(string companyId)
        {
            if (stopLossModal != null)
            {
                stopLossModal.Open(companyId);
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

        private void HandleStopLossTriggered(StopLossExecutionEvent evt)
        {
            if (stopLossToast != null)
            {
                stopLossToast.Show(evt);
            }
        }
    }
}
