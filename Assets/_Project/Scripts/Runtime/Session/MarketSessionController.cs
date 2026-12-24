using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using StockSim.Core.Clock;
using StockSim.Core.Household;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Core.Portfolio;
using StockSim.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StockSim.Runtime.Session
{
    public enum MarketStatus
    {
        PreMarket = 0,
        MarketOpen = 1,
        MarketClosed = 2,
        Weekend = 3
    }

    /// <summary>
    /// Thin MonoBehaviour bridge owning market pricing, trading, portfolio, news, and household state.
    /// Delegates simulation time progression cleanly to SimulationClockController, while stepping stock
    /// prices strictly on a dedicated 1 Hz Awaitable loop (zero Update() / FixedUpdate() polling).
    /// </summary>
    public sealed class MarketSessionController : MonoBehaviour
    {
        [Header("Data Assets (Read-Only Sources)")]
        [SerializeField] private CompanyDatabase companyDatabase;
        [SerializeField] private NewsDatabase newsDatabase;
        [SerializeField] private MarketBalanceConfig balanceConfig;
        [SerializeField] private ShopCatalogDatabase shopCatalogDatabase;

        [Header("Decoupled Clock Controller")]
        [SerializeField] private SimulationClockController clockController;

        [Header("Session Settings")]
        [SerializeField] private bool autoInitializeOnAwake = true;
        [SerializeField] private bool autoPersistSaveFile = true;
        [SerializeField] private int startYear = 2025;
        [SerializeField] private int startMonth = 6;
        [SerializeField] private int startDay = 2;
        [SerializeField] private ulong randomSeed = 7UL;

        public const string SaveFileName = "stocksim_save.json";
        public static string DefaultSaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        private MarketSimulationSession _session;
        private CancellationTokenSource _pricingLoopCts;

        public MarketSimulationSession Session => _session;
        public SimulationClockController ClockController => EnsureClockController();
        public long SimulationPulseCount { get; private set; }
        public long PricingPulseCount => SimulationPulseCount;
        public bool IsInitialized => _session != null;
        public string SelectedCompanyId { get; private set; } = string.Empty;
        public NewsApplicationResult CurrentMorningNews { get; private set; }
        public List<NewsApplicationResult> CurrentMorningNewsItems { get; private set; } = new List<NewsApplicationResult>();
        public NewsApplicationResult CurrentBreakingNews { get; private set; }
        public List<(NewsApplicationResult Result, double TriggerSeconds)> CurrentBreakingNewsItems { get; private set; } = new List<(NewsApplicationResult, double)>();
        public double CurrentBreakingNewsTriggerSeconds { get; private set; } = -1.0d;

        public MarketStatus CurrentMarketStatus
        {
            get
            {
                if (_session == null) return MarketStatus.PreMarket;
                return ClockController.CurrentMarketStatus;
            }
        }

        public bool IsMarketOpen => CurrentMarketStatus == MarketStatus.MarketOpen;
        public bool AreAfterHoursActionsAvailable => ClockController.AreAfterHoursActionsAvailable;
        public bool CanBuyShares => IsMarketOpen;
        public bool IsMonthlyLoanPaymentDue => _session != null && _session.SurvivalState.IsMonthlyLoanPaymentDue;
        public double PendingLoanMinimumEmi => _session != null ? _session.SurvivalState.PendingLoanMinimumEmi : 0.0d;

        public bool CanSellShares(string companyId)
        {
            if (!IsMarketOpen || _session == null || string.IsNullOrEmpty(companyId)) return false;
            HoldingState holding = _session.Portfolio.GetHolding(companyId);
            return holding != null && holding.SharesOwned > 0;
        }

        public event Action OnSessionInitialized;
        public event Action OnClockUpdated;
        public event Action OnPricesUpdated;
        public event Action<int> OnHourlyUpdated;
        public event Action<NewsApplicationResult> OnMorningNewsPublished;
        public event Action<IReadOnlyList<NewsApplicationResult>> OnMorningNewsFeedPublished;
        public event Action<NewsApplicationResult, double> OnBreakingNewsPublished;
        public event Action<StopLossExecutionEvent> OnStopLossTriggered;
        public event Action<ActiveSpikeAndFadeTip> OnWifeTipTriggered;
        public event Action<int> OnEveningFamilyTimeCompleted;
        public event Action<WeekendOutingResult> OnWeekendOutingCompleted;
        public event Action<DaughterInterruptionEvent> OnDaughterInterruptionTriggered;
        public event Action<DaughterInterruptionResolutionResult> OnDaughterInterruptionResolved;
        public event Action OnPortfolioOrCashChanged;
        public event Action<double, bool> OnSpeedOrPauseChanged;
        public event Action<string> OnCompanySelected;
        public event Action OnExitDeskRequested;
        public event Action<MonthlyBillEvent> OnBillProcessed;
        public event Action<MonthlyEmiEvent> OnEmiProcessed;
        public event Action<MonthlyLoanPaymentDueEvent> OnMonthlyLoanPaymentDue;
        public event Action<MonthlyLoanPaymentResult> OnMonthlyLoanPaymentResolved;
        public event Action<SleepRolloverSummary> OnSleepRolloverCompleted;
        public event Action<RunSummarySnapshot> OnDemoMilestoneReached;
        public event Action<RunSummarySnapshot> OnRunOutcomeChanged;
        public event Action<ShopItemDefinition> OnShopItemPurchased;
        public event Action<FamilyMember, int> OnFamilyTimeCompleted;
        public event Action OnFamilyMoodChanged;

        private void Awake()
        {
            if (autoInitializeOnAwake)
            {
                InitializeSession();
            }
        }

        private void OnEnable()
        {
            SubscribeClockControllerEvents();
            if (_session != null && !_session.Clock.IsPaused && _pricingLoopCts == null)
            {
                RestartPricingLoop();
            }
        }

        private void OnDisable()
        {
            StopPricingLoop();
            UnsubscribeClockControllerEvents();
        }

        private void OnDestroy()
        {
            StopPricingLoop();
            UnsubscribeClockControllerEvents();
            UnsubscribeSessionEvents();
        }

        private SimulationClockController EnsureClockController()
        {
            if (clockController == null)
            {
                clockController = GetComponent<SimulationClockController>() ?? FindAnyObjectByType<SimulationClockController>();
                if (clockController == null)
                {
                    clockController = gameObject.AddComponent<SimulationClockController>();
                }
            }
            return clockController;
        }

        private void SubscribeClockControllerEvents()
        {
            SimulationClockController cc = EnsureClockController();
            if (cc == null) return;
            cc.OnClockUpdated -= ForwardClockUpdated;
            cc.OnClockUpdated += ForwardClockUpdated;
            cc.OnSpeedOrPauseChanged -= ForwardSpeedOrPauseChanged;
            cc.OnSpeedOrPauseChanged += ForwardSpeedOrPauseChanged;
        }

        private void UnsubscribeClockControllerEvents()
        {
            if (clockController == null) return;
            clockController.OnClockUpdated -= ForwardClockUpdated;
            clockController.OnSpeedOrPauseChanged -= ForwardSpeedOrPauseChanged;
        }

        private void ForwardClockUpdated()
        {
            OnClockUpdated?.Invoke();
        }

        private void ForwardSpeedOrPauseChanged(double speed, bool isPaused)
        {
            OnSpeedOrPauseChanged?.Invoke(speed, isPaused);
        }

        public void InitializeSession(bool forceNewRun = false)
        {
            StopPricingLoop();
            if (_session != null)
            {
                UnsubscribeSessionEvents();
            }

            if (companyDatabase == null || newsDatabase == null || balanceConfig == null)
            {
                Debug.LogError("[MarketSessionController] Missing CompanyDatabase, NewsDatabase, or MarketBalanceConfig reference.");
                return;
            }

            ulong seed = randomSeed != 0UL ? randomSeed : (ulong)DateTime.UtcNow.Ticks;
            var startDate = new DateTime(
                Mathf.Clamp(startYear, 2000, 2100),
                Mathf.Clamp(startMonth, 1, 12),
                Mathf.Clamp(startDay, 1, DateTime.DaysInMonth(Mathf.Clamp(startYear, 2000, 2100), Mathf.Clamp(startMonth, 1, 12))));

            CurrentMorningNews = null;
            CurrentMorningNewsItems.Clear();
            CurrentBreakingNews = null;
            CurrentBreakingNewsItems.Clear();
            CurrentBreakingNewsTriggerSeconds = -1.0d;

            _session = new MarketSimulationSession(
                balanceConfig.ToCoreSettings(),
                companyDatabase.ToCoreDefinitions(),
                newsDatabase.ToCoreMorningEntries(),
                newsDatabase.ToCoreBreakingEntries(),
                new SeededRandomSource(seed),
                startDate,
                startInitialDay: false,
                shopCatalog: shopCatalogDatabase != null ? shopCatalogDatabase.ToCoreDefinitions() : null,
                catalystTemplates: newsDatabase.ToCoreCatalystTemplates(),
                macroNews: newsDatabase.ToCoreMacroEntries());

            SubscribeSessionEvents();

            bool loadedFromDisk = !forceNewRun && ShouldPersistDiskSave() && TryLoadFromDiskInternal();
            if (!loadedFromDisk)
            {
                _session.InitializeNewRun(seed);
                if (ShouldPersistDiskSave())
                {
                    SaveToDisk();
                }
            }

            if (_session.PricingEngine.Companies.Count > 0 && string.IsNullOrEmpty(SelectedCompanyId))
            {
                CompanyRuntimeState topCompany = GetCompaniesSortedByMarketCap()[0];
                SelectedCompanyId = topCompany.Definition.CompanyId;
            }
            else if (_session.PricingEngine.Companies.Count > 0 && _session.PricingEngine.GetCompany(SelectedCompanyId) == null)
            {
                CompanyRuntimeState topCompany = GetCompaniesSortedByMarketCap()[0];
                SelectedCompanyId = topCompany.Definition.CompanyId;
            }

            SimulationPulseCount = 0;

            SubscribeClockControllerEvents();
            EnsureClockController().BindSession(_session);

            OnSessionInitialized?.Invoke();
            OnPricesUpdated?.Invoke();
            OnPortfolioOrCashChanged?.Invoke();
            OnFamilyMoodChanged?.Invoke();

            RestartPricingLoop();
        }

        private bool ShouldPersistDiskSave()
        {
            if (!autoPersistSaveFile) return false;
            string sceneName = SceneManager.GetActiveScene().name ?? string.Empty;
            return sceneName.IndexOf("Sandbox", StringComparison.OrdinalIgnoreCase) < 0;
        }

        public bool SaveToDisk()
        {
            if (_session == null) return false;
            try
            {
                string path = DefaultSaveFilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = _session.ExportSaveJson(prettyPrint: true);
                File.WriteAllText(path, json);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MarketSessionController] Failed to write save file: {ex.Message}");
                return false;
            }
        }

        public bool TryLoadFromDisk()
        {
            if (_session == null) return false;
            if (!TryLoadFromDiskInternal()) return false;

            ClockController.NotifyExternalClockRestored();
            OnMorningNewsPublished?.Invoke(CurrentMorningNews);
            OnPricesUpdated?.Invoke();
            OnPortfolioOrCashChanged?.Invoke();
            OnFamilyMoodChanged?.Invoke();
            RestartPricingLoop();
            return true;
        }

        private bool TryLoadFromDiskInternal()
        {
            try
            {
                string path = DefaultSaveFilePath;
                if (!File.Exists(path)) return false;
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return false;
                _session.LoadFromSaveJson(json);
                SyncNewsCacheAfterLoad();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MarketSessionController] Failed to load save file from disk (starting fresh): {ex.Message}");
                return false;
            }
        }

        public void ApplyDebugCashAndLoan(double newCash, double newLoan)
        {
            if (_session == null) return;
            _session.Financials.AvailableCash = Math.Max(0.0d, MathUtil.Round2(newCash));
            _session.Financials.OutstandingLoan = Math.Max(0.0d, MathUtil.Round2(newLoan));
            OnPortfolioOrCashChanged?.Invoke();
            OnFamilyMoodChanged?.Invoke();
        }

        private void StopPricingLoop()
        {
            if (_pricingLoopCts != null)
            {
                _pricingLoopCts.Cancel();
                _pricingLoopCts.Dispose();
                _pricingLoopCts = null;
            }
        }

        private void RestartPricingLoop()
        {
            StopPricingLoop();
            if (!isActiveAndEnabled || _session == null || _session.Clock.IsPaused)
            {
                return;
            }

            _pricingLoopCts = new CancellationTokenSource();
            RunPricingLoopAsync(_pricingLoopCts.Token);
        }

        private async void RunPricingLoopAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested && this != null && isActiveAndEnabled)
                {
                    await Awaitable.WaitForSecondsAsync(1.0f, token);
                    if (token.IsCancellationRequested || this == null || !isActiveAndEnabled || _session == null || _session.Clock.IsPaused)
                    {
                        break;
                    }

                    ExecuteOneSecondPricingPulse();
                }
            }
            catch (OperationCanceledException)
            {
                // Clean cancellation during pause, skip, sleep, reset, disable, or destroy.
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        private void ExecuteOneSecondPricingPulse()
        {
            if (_session == null || _session.Clock.IsPaused) return;

            if (_session.StepMarketPricingPulse())
            {
                SimulationPulseCount++;
                OnPricesUpdated?.Invoke();
                OnPortfolioOrCashChanged?.Invoke();
            }
        }

        public void TogglePause()
        {
            if (_session == null) return;
            ClockController.TogglePause();
            if (_session.Clock.IsPaused)
            {
                StopPricingLoop();
            }
            else
            {
                RestartPricingLoop();
            }
        }

        public void SetSpeed(int speed)
        {
            if (_session == null) return;
            ClockController.SetSpeed(speed);
            if (!_session.Clock.IsPaused && _pricingLoopCts == null)
            {
                RestartPricingLoop();
            }
        }

        public bool SkipToMarketOpen()
        {
            if (_session == null) return false;
            bool ok = ClockController.SkipToMarketOpen();
            if (ok)
            {
                OnPricesUpdated?.Invoke();
                RestartPricingLoop();
            }
            return ok;
        }

        public void SelectCompany(string companyId)
        {
            if (string.IsNullOrEmpty(companyId)) return;
            if (_session != null && _session.PricingEngine.GetCompany(companyId) == null) return;

            SelectedCompanyId = companyId;
            OnCompanySelected?.Invoke(SelectedCompanyId);
        }

        public void RequestExitDesk()
        {
            OnExitDeskRequested?.Invoke();
        }

        public SleepRolloverSummary SleepToNextMorning()
        {
            if (_session == null) return null;
            SleepRolloverSummary summary = ClockController.SleepToNextMorning();
            OnPricesUpdated?.Invoke();
            OnPortfolioOrCashChanged?.Invoke();
            OnFamilyMoodChanged?.Invoke();
            RestartPricingLoop();
            return summary;
        }

        public HouseholdActionResult PassTimeWithFamily(FamilyMember target, int minutes = 60)
        {
            if (_session == null)
            {
                return new HouseholdActionResult(false, "Session not initialized.");
            }

            HouseholdActionResult result = ClockController.PassTimeWithFamily(target, minutes);
            OnPricesUpdated?.Invoke();
            if (result.Success)
            {
                OnFamilyMoodChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public HouseholdActionResult PurchaseShopItem(string itemId)
        {
            if (_session == null)
            {
                return new HouseholdActionResult(false, "Session not initialized.");
            }

            HouseholdActionResult result = _session.PurchaseShopItem(itemId);
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                OnFamilyMoodChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public HouseholdActionResult RepayLoanPrincipal(double amount)
        {
            if (_session == null)
            {
                return new HouseholdActionResult(false, "Session not initialized.");
            }

            HouseholdActionResult result = _session.RepayLoanPrincipal(amount);
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public HouseholdActionResult PayOverdueBill()
        {
            if (_session == null)
            {
                return new HouseholdActionResult(false, "Session not initialized.");
            }

            HouseholdActionResult result = _session.PayOverdueBill();
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public HouseholdActionResult PayOverdueEmi()
        {
            if (_session == null)
            {
                return new HouseholdActionResult(false, "Session not initialized.");
            }

            HouseholdActionResult result = _session.PayOverdueEmi();
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public MonthlyLoanPaymentResult ConfirmMonthlyLoanPayment(double paymentAmount)
        {
            if (_session == null)
            {
                return new MonthlyLoanPaymentResult(false, false, "Session not initialized.");
            }

            MonthlyLoanPaymentResult result = _session.ConfirmMonthlyLoanPayment(paymentAmount);
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                OnFamilyMoodChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public MonthlyLoanPaymentResult DeferMonthlyLoanPayment()
        {
            if (_session == null)
            {
                return new MonthlyLoanPaymentResult(false, true, "Session not initialized.");
            }

            MonthlyLoanPaymentResult result = _session.DeferMonthlyLoanPayment();
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                OnFamilyMoodChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public HouseholdActionResult SpendTimeWithWife()
        {
            if (_session == null) return new HouseholdActionResult(false, "Session not initialized.");
            HouseholdActionResult result = ClockController.SpendTimeWithWife();
            OnPricesUpdated?.Invoke();
            if (result.Success)
            {
                OnFamilyMoodChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
                RestartPricingLoop();
            }
            return result;
        }

        public HouseholdActionResult PlayWithDaughter()
        {
            if (_session == null) return new HouseholdActionResult(false, "Session not initialized.");
            HouseholdActionResult result = ClockController.PlayWithDaughter();
            OnPricesUpdated?.Invoke();
            if (result.Success)
            {
                OnFamilyMoodChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
                RestartPricingLoop();
            }
            return result;
        }

        public HouseholdActionResult BookEveningFamilyTime(out bool rolledOverImmediately)
        {
            rolledOverImmediately = false;
            if (_session == null) return new HouseholdActionResult(false, "Session not initialized.");
            HouseholdActionResult result = ClockController.BookEveningFamilyTime(out rolledOverImmediately);
            OnPricesUpdated?.Invoke();
            if (result.Success)
            {
                OnFamilyMoodChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
                RestartPricingLoop();
            }
            return result;
        }

        public WeekendOutingResult TakeWeekendOuting(WeekendOutingTier tier, int photoPoolCount = 3, bool rolloverImmediately = true)
        {
            if (_session == null) return new WeekendOutingResult(false, "Session not initialized.", tier);
            WeekendOutingResult result = ClockController.TakeWeekendOuting(tier, photoPoolCount, rolloverImmediately);
            OnPricesUpdated?.Invoke();
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                OnFamilyMoodChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
                RestartPricingLoop();
            }
            return result;
        }

        public DaughterInterruptionEvent TriggerDaughterInterruptionCheckNow()
        {
            if (_session == null) return null;
            return _session.TriggerDaughterInterruptionCheckNow();
        }

        public DaughterInterruptionResolutionResult ResolveDaughterInterruption(DaughterInterruptionChoice choice)
        {
            if (_session == null) return new DaughterInterruptionResolutionResult(false, "Session not initialized.", choice);
            DaughterInterruptionResolutionResult result = ClockController.ResolveDaughterInterruption(choice);
            OnPricesUpdated?.Invoke();
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                OnFamilyMoodChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
                RestartPricingLoop();
            }
            return result;
        }

        public IReadOnlyList<ShopItemDefinition> GetShopCatalog()
        {
            return _session != null ? _session.Survival.Catalog : Array.Empty<ShopItemDefinition>();
        }

        public RunSummarySnapshot GetRunSummary()
        {
            return _session?.GetRunSummary();
        }

        public string ExportSaveJson(bool prettyPrint = true)
        {
            return _session != null ? _session.ExportSaveJson(prettyPrint) : string.Empty;
        }

        public void LoadFromSaveJson(string json)
        {
            if (_session == null || string.IsNullOrEmpty(json)) return;
            _session.LoadFromSaveJson(json);
            SyncNewsCacheAfterLoad();
            ClockController.NotifyExternalClockRestored();
            OnMorningNewsFeedPublished?.Invoke(CurrentMorningNewsItems);
            OnMorningNewsPublished?.Invoke(CurrentMorningNews);
            OnPricesUpdated?.Invoke();
            OnPortfolioOrCashChanged?.Invoke();
            OnFamilyMoodChanged?.Invoke();
            RestartPricingLoop();
        }

        private void SyncNewsCacheAfterLoad()
        {
            if (_session == null) return;
            CurrentMorningNewsItems.Clear();
            IReadOnlyList<NewsEntryData> morningEntries = _session.NewsScheduler.GetCurrentMorningNewsEntries();
            for (int i = 0; i < morningEntries.Count; i++)
            {
                CurrentMorningNewsItems.Add(new NewsApplicationResult(morningEntries[i], new List<SectorNewsOutcome>()));
            }
            CurrentMorningNews = CurrentMorningNewsItems.Count > 0 ? CurrentMorningNewsItems[0] : null;

            CurrentBreakingNewsItems.Clear();
            var breakingEntries = _session.NewsScheduler.GetTriggeredBreakingNewsEntries();
            for (int i = 0; i < breakingEntries.Count; i++)
            {
                CurrentBreakingNewsItems.Add((new NewsApplicationResult(breakingEntries[i].Entry, new List<SectorNewsOutcome>()), breakingEntries[i].TriggerSeconds));
            }

            if (CurrentBreakingNewsItems.Count > 0)
            {
                var last = CurrentBreakingNewsItems[CurrentBreakingNewsItems.Count - 1];
                CurrentBreakingNews = last.Result;
                CurrentBreakingNewsTriggerSeconds = last.TriggerSeconds;
            }
            else
            {
                CurrentBreakingNews = null;
                CurrentBreakingNewsTriggerSeconds = -1.0d;
            }
        }

        public CompanyRuntimeState GetSelectedCompanyState()
        {
            if (_session == null || string.IsNullOrEmpty(SelectedCompanyId)) return null;
            return _session.PricingEngine.GetCompany(SelectedCompanyId);
        }

        public IReadOnlyList<CompanyRuntimeState> GetCompaniesSortedByMarketCap()
        {
            if (_session == null) return Array.Empty<CompanyRuntimeState>();
            return _session.PricingEngine.Companies
                .OrderByDescending(c => c.Definition.MarketCapitalizationUsd)
                .ThenBy(c => c.Definition.CompanyName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public TradeResult ExecuteLockedBuy(string companyId, int quantity, double lockedPrice, double? optionalStopLossPrice = null)
        {
            if (_session == null)
            {
                return new TradeResult(false, "Session not initialized.", 0.0d, 0);
            }

            double cash = _session.Financials.AvailableCash;
            TradeResult result = _session.Portfolio.TryBuy(
                companyId,
                quantity,
                lockedPrice,
                _session.Clock.IsMarketOpen,
                ref cash,
                _session.PricingEngine.CompaniesById,
                optionalStopLossPrice);

            if (result.Success)
            {
                _session.Financials.AvailableCash = cash;
                OnPortfolioOrCashChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public StopLossResult SetStopLoss(string companyId, double stopLossPrice)
        {
            if (_session == null) return new StopLossResult(false, "Session not initialized.", 0.0d);
            StopLossResult result = _session.SetStopLoss(companyId, stopLossPrice);
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public StopLossResult ClearStopLoss(string companyId)
        {
            if (_session == null) return new StopLossResult(false, "Session not initialized.", 0.0d);
            StopLossResult result = _session.ClearStopLoss(companyId);
            if (result.Success)
            {
                OnPortfolioOrCashChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public TradeResult ExecuteLockedSell(string companyId, int quantity, double lockedPrice)
        {
            if (_session == null)
            {
                return new TradeResult(false, "Session not initialized.", 0.0d, 0);
            }

            double cash = _session.Financials.AvailableCash;
            TradeResult result = _session.Portfolio.TrySell(
                companyId,
                quantity,
                lockedPrice,
                _session.Clock.IsMarketOpen,
                ref cash);

            if (result.Success)
            {
                _session.Financials.AvailableCash = cash;
                OnPortfolioOrCashChanged?.Invoke();
                if (ShouldPersistDiskSave()) SaveToDisk();
            }
            return result;
        }

        public double GetPortfolioMarketValue()
        {
            if (_session == null) return 0.00d;
            return _session.Portfolio.CalculateTotalMarketValue(_session.PricingEngine.CompaniesById);
        }

        public double GetTotalInvestedCostBasis()
        {
            if (_session == null) return 0.00d;
            double total = 0.0d;
            foreach (HoldingState h in _session.Portfolio.Holdings)
            {
                total += h.RemainingCostBasis;
            }
            return MathUtil.Round2(total);
        }

        public double GetTotalUnrealizedPnLUsd()
        {
            if (_session == null) return 0.00d;
            return MathUtil.Round2(GetPortfolioMarketValue() - GetTotalInvestedCostBasis());
        }

        public double GetTotalUnrealizedPnLPercent()
        {
            double invested = GetTotalInvestedCostBasis();
            if (invested <= 0.0d) return 0.00d;
            return MathUtil.Round2((GetTotalUnrealizedPnLUsd() / invested) * 100.0d);
        }

        public double GetEstimatedMonthlyDividends()
        {
            if (_session == null) return 0.00d;
            double total = 0.0d;
            foreach (HoldingState h in _session.Portfolio.Holdings)
            {
                CompanyRuntimeState state = _session.PricingEngine.GetCompany(h.CompanyId);
                if (state == null) continue;
                if (state.Definition.RiskTier == RiskTier.Safe && state.Definition.MonthlyDividendPerShare > 0.0d)
                {
                    total += MathUtil.Round2(h.SharesOwned * state.Definition.MonthlyDividendPerShare);
                }
            }
            return MathUtil.Round2(total);
        }

        public double GetDayPnLUsd()
        {
            if (_session == null) return 0.00d;
            double pnl = 0.0d;
            foreach (HoldingState h in _session.Portfolio.Holdings)
            {
                CompanyRuntimeState state = _session.PricingEngine.GetCompany(h.CompanyId);
                if (state == null) continue;
                pnl += (state.CurrentPrice - state.PreviousClose) * h.SharesOwned;
            }
            return MathUtil.Round2(pnl);
        }

        public double GetDayPnLPercent()
        {
            if (_session == null) return 0.00d;
            double prevTotal = 0.0d;
            double pnl = 0.0d;
            foreach (HoldingState h in _session.Portfolio.Holdings)
            {
                CompanyRuntimeState state = _session.PricingEngine.GetCompany(h.CompanyId);
                if (state == null) continue;
                prevTotal += state.PreviousClose * h.SharesOwned;
                pnl += (state.CurrentPrice - state.PreviousClose) * h.SharesOwned;
            }
            if (prevTotal <= 0.0d) return 0.00d;
            return MathUtil.Round2((pnl / prevTotal) * 100.0d);
        }

        public string GetFormattedDate()
        {
            return clockController != null
                ? clockController.GetFormattedDate()
                : (_session == null ? "Mon, 02 Jun 2025" : _session.Clock.CurrentDate.ToString("ddd, dd MMM yyyy", CultureInfo.InvariantCulture));
        }

        public string GetFormattedTime()
        {
            return clockController != null
                ? clockController.GetFormattedTime()
                : (_session == null ? "6:00 AM" : FormatInGameTime(_session.Clock.InGameSeconds));
        }

        public static string FormatInGameTime(double inGameSeconds)
        {
            return SimulationClockController.FormatInGameTime(inGameSeconds);
        }

        private void SubscribeSessionEvents()
        {
            if (_session == null) return;
            _session.OnMorningNewsPublished += HandleMorningNews;
            _session.OnMorningNewsFeedPublished += HandleMorningNewsFeed;
            _session.OnBreakingNewsPublished += HandleBreakingNews;
            _session.OnStopLossTriggered += HandleStopLossTriggered;
            _session.OnWifeTipTriggered += HandleWifeTipTriggered;
            _session.OnEveningFamilyTimeCompleted += HandleEveningFamilyTimeCompleted;
            _session.OnWeekendOutingCompleted += HandleWeekendOutingCompleted;
            _session.OnDaughterInterruptionTriggered += HandleDaughterInterruptionTriggered;
            _session.OnDaughterInterruptionResolved += HandleDaughterInterruptionResolved;
            _session.OnMarketOpened += HandleMarketOpened;
            _session.OnMarketClosed += HandleMarketClosed;
            _session.OnDayRolledOver += HandleDayRolledOver;
            _session.OnDividendsPaid += HandleDividendsPaid;
            _session.Clock.OnPricingTick += HandlePricingTick;
            _session.Clock.OnHourReached += HandleHourReached;
            _session.Survival.OnBillProcessed += HandleBillProcessed;
            _session.Survival.OnEmiProcessed += HandleEmiProcessed;
            _session.Survival.OnMonthlyLoanPaymentDue += HandleMonthlyLoanPaymentDue;
            _session.Survival.OnMonthlyLoanPaymentResolved += HandleMonthlyLoanPaymentResolved;
            _session.Survival.OnSleepRolloverCompleted += HandleSleepRolloverCompleted;
            _session.Survival.OnDemoMilestoneReached += HandleDemoMilestoneReached;
            _session.Survival.OnRunOutcomeChanged += HandleRunOutcomeChanged;
            _session.Survival.OnShopItemPurchased += HandleShopItemPurchased;
            _session.Survival.OnFamilyTimeCompleted += HandleFamilyTimeCompleted;
        }

        private void UnsubscribeSessionEvents()
        {
            if (_session == null) return;
            _session.OnMorningNewsPublished -= HandleMorningNews;
            _session.OnMorningNewsFeedPublished -= HandleMorningNewsFeed;
            _session.OnBreakingNewsPublished -= HandleBreakingNews;
            _session.OnStopLossTriggered -= HandleStopLossTriggered;
            _session.OnWifeTipTriggered -= HandleWifeTipTriggered;
            _session.OnEveningFamilyTimeCompleted -= HandleEveningFamilyTimeCompleted;
            _session.OnWeekendOutingCompleted -= HandleWeekendOutingCompleted;
            _session.OnDaughterInterruptionTriggered -= HandleDaughterInterruptionTriggered;
            _session.OnDaughterInterruptionResolved -= HandleDaughterInterruptionResolved;
            _session.OnMarketOpened -= HandleMarketOpened;
            _session.OnMarketClosed -= HandleMarketClosed;
            _session.OnDayRolledOver -= HandleDayRolledOver;
            _session.OnDividendsPaid -= HandleDividendsPaid;
            _session.Clock.OnPricingTick -= HandlePricingTick;
            _session.Clock.OnHourReached -= HandleHourReached;
            _session.Survival.OnBillProcessed -= HandleBillProcessed;
            _session.Survival.OnEmiProcessed -= HandleEmiProcessed;
            _session.Survival.OnMonthlyLoanPaymentDue -= HandleMonthlyLoanPaymentDue;
            _session.Survival.OnMonthlyLoanPaymentResolved -= HandleMonthlyLoanPaymentResolved;
            _session.Survival.OnSleepRolloverCompleted -= HandleSleepRolloverCompleted;
            _session.Survival.OnDemoMilestoneReached -= HandleDemoMilestoneReached;
            _session.Survival.OnRunOutcomeChanged -= HandleRunOutcomeChanged;
            _session.Survival.OnShopItemPurchased -= HandleShopItemPurchased;
            _session.Survival.OnFamilyTimeCompleted -= HandleFamilyTimeCompleted;
        }

        private void HandleMorningNews(NewsApplicationResult result)
        {
            CurrentMorningNews = result;
            CurrentBreakingNews = null;
            CurrentBreakingNewsItems.Clear();
            CurrentBreakingNewsTriggerSeconds = -1.0d;
            OnMorningNewsPublished?.Invoke(result);
        }

        private void HandleMorningNewsFeed(IReadOnlyList<NewsApplicationResult> items)
        {
            CurrentMorningNewsItems.Clear();
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i]?.Entry != null) CurrentMorningNewsItems.Add(items[i]);
                }
            }
            CurrentMorningNews = CurrentMorningNewsItems.Count > 0 ? CurrentMorningNewsItems[0] : null;
            CurrentBreakingNews = null;
            CurrentBreakingNewsItems.Clear();
            CurrentBreakingNewsTriggerSeconds = -1.0d;
            OnMorningNewsFeedPublished?.Invoke(CurrentMorningNewsItems);
        }

        private void HandleBreakingNews(NewsApplicationResult result)
        {
            CurrentBreakingNews = result;
            CurrentBreakingNewsTriggerSeconds = _session != null ? _session.Clock.InGameSeconds : -1.0d;
            CurrentBreakingNewsItems.Add((result, CurrentBreakingNewsTriggerSeconds));
            OnBreakingNewsPublished?.Invoke(result, CurrentBreakingNewsTriggerSeconds);
            OnPricesUpdated?.Invoke();
        }

        private void HandleStopLossTriggered(StopLossExecutionEvent evt)
        {
            OnStopLossTriggered?.Invoke(evt);
            OnPortfolioOrCashChanged?.Invoke();
            if (ShouldPersistDiskSave()) SaveToDisk();
        }

        private void HandleWifeTipTriggered(ActiveSpikeAndFadeTip tip)
        {
            OnWifeTipTriggered?.Invoke(tip);
            OnPricesUpdated?.Invoke();
        }

        private void HandleEveningFamilyTimeCompleted(int boost)
        {
            OnEveningFamilyTimeCompleted?.Invoke(boost);
            OnFamilyMoodChanged?.Invoke();
        }

        private void HandleWeekendOutingCompleted(WeekendOutingResult result)
        {
            OnWeekendOutingCompleted?.Invoke(result);
            OnPortfolioOrCashChanged?.Invoke();
            OnFamilyMoodChanged?.Invoke();
        }

        private void HandleDaughterInterruptionTriggered(DaughterInterruptionEvent evt)
        {
            OnDaughterInterruptionTriggered?.Invoke(evt);
        }

        private void HandleDaughterInterruptionResolved(DaughterInterruptionResolutionResult result)
        {
            OnDaughterInterruptionResolved?.Invoke(result);
            OnPortfolioOrCashChanged?.Invoke();
            OnFamilyMoodChanged?.Invoke();
        }

        private void HandleMarketOpened()
        {
            ClockController.SyncBroadcastCacheAndNotify();
            OnPricesUpdated?.Invoke();
        }

        private void HandleMarketClosed()
        {
            ClockController.SyncBroadcastCacheAndNotify();
            OnPricesUpdated?.Invoke();
            OnPortfolioOrCashChanged?.Invoke();
        }

        private void HandleDayRolledOver(DateTime date, int dayNumber, bool isWeekday)
        {
            if (!isWeekday)
            {
                CurrentBreakingNews = null;
                CurrentBreakingNewsTriggerSeconds = -1.0d;
            }
            ClockController.SyncBroadcastCacheAndNotify();
            OnPricesUpdated?.Invoke();
        }

        private void HandleDividendsPaid(DividendPayoutSummary summary)
        {
            OnPortfolioOrCashChanged?.Invoke();
        }

        private void HandlePricingTick(double inGameSeconds)
        {
            OnPricesUpdated?.Invoke();
            OnPortfolioOrCashChanged?.Invoke();
        }

        private void HandleHourReached(int hour)
        {
            OnHourlyUpdated?.Invoke(hour);
        }

        private void HandleBillProcessed(MonthlyBillEvent evt)
        {
            OnBillProcessed?.Invoke(evt);
            OnPortfolioOrCashChanged?.Invoke();
            if (evt != null && evt.MoodPenaltyApplied > 0)
            {
                OnFamilyMoodChanged?.Invoke();
            }
        }

        private void HandleEmiProcessed(MonthlyEmiEvent evt)
        {
            OnEmiProcessed?.Invoke(evt);
            OnPortfolioOrCashChanged?.Invoke();
            if (evt != null && evt.MoodPenaltyApplied > 0)
            {
                OnFamilyMoodChanged?.Invoke();
            }
        }

        private void HandleMonthlyLoanPaymentDue(MonthlyLoanPaymentDueEvent evt)
        {
            OnMonthlyLoanPaymentDue?.Invoke(evt);
        }

        private void HandleMonthlyLoanPaymentResolved(MonthlyLoanPaymentResult result)
        {
            OnMonthlyLoanPaymentResolved?.Invoke(result);
            OnPortfolioOrCashChanged?.Invoke();
            OnFamilyMoodChanged?.Invoke();
        }

        private void HandleSleepRolloverCompleted(SleepRolloverSummary summary)
        {
            OnSleepRolloverCompleted?.Invoke(summary);
            ClockController.SyncBroadcastCacheAndNotify();
            OnPortfolioOrCashChanged?.Invoke();
            OnFamilyMoodChanged?.Invoke();
            if (ShouldPersistDiskSave()) SaveToDisk();
        }

        private void HandleDemoMilestoneReached(RunSummarySnapshot summary)
        {
            OnDemoMilestoneReached?.Invoke(summary);
        }

        private void HandleRunOutcomeChanged(RunSummarySnapshot summary)
        {
            OnRunOutcomeChanged?.Invoke(summary);
        }

        private void HandleShopItemPurchased(ShopItemDefinition item)
        {
            OnShopItemPurchased?.Invoke(item);
        }

        private void HandleFamilyTimeCompleted(FamilyMember target, int boost)
        {
            OnFamilyTimeCompleted?.Invoke(target, boost);
        }
    }
}
