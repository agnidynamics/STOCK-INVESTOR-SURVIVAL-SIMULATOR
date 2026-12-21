using System;
using System.Collections.Generic;
using System.Globalization;
using StockSim.Core.Clock;
using StockSim.Core.Household;
using StockSim.Core.News;
using StockSim.Core.Persistence;
using StockSim.Core.Portfolio;

namespace StockSim.Core.Market
{
    public sealed class MarketSimulationSession
    {
        private readonly MarketBalanceSettings _settings;
        private readonly IRandomSource _rng;
        private readonly SeededRandomSource _seededRng;
        private bool _hasStarted;
        private DividendPayoutSummary _pendingMorningDividends;

        public GameClock Clock { get; }
        public NewsScheduler NewsScheduler { get; }
        public MarketPricingEngine PricingEngine { get; }
        public PortfolioService Portfolio { get; }
        public DividendService DividendService { get; }
        public HouseholdFinancialState Financials { get; }
        public FamilyMoodState FamilyMood { get; }
        public HouseholdSurvivalState SurvivalState { get; }
        public HouseholdSurvivalService Survival { get; }
        public SleepRolloverSummary LastSleepSummary { get; private set; }

        public MarketBalanceSettings Settings => _settings;

        public event Action<NewsApplicationResult> OnMorningNewsPublished;
        public event Action<NewsApplicationResult> OnBreakingNewsPublished;
        public event Action<DividendPayoutSummary> OnDividendsPaid;
        public event Action OnMarketOpened;
        public event Action OnMarketClosed;
        public event Action<DateTime, int, bool> OnDayRolledOver;

        public MarketSimulationSession(
            MarketBalanceSettings settings,
            IReadOnlyList<CompanyDefinition> companies,
            IReadOnlyList<NewsEntryData> morningNews,
            IReadOnlyList<NewsEntryData> breakingNews,
            IRandomSource rng = null,
            DateTime? startDate = null,
            bool startInitialDay = true,
            IReadOnlyList<ShopItemDefinition> shopCatalog = null,
            IReadOnlyList<CompanyCatalystTemplate> catalystTemplates = null)
        {
            _settings = settings ?? MarketBalanceSettings.CreateDefault();
            _rng = rng ?? new SeededRandomSource();
            _seededRng = _rng as SeededRandomSource;

            Clock = new GameClock(_settings, startDate);
            NewsScheduler = new NewsScheduler(_settings, _rng, morningNews, breakingNews, catalystTemplates, companies);
            PricingEngine = new MarketPricingEngine(_settings, _rng);
            PricingEngine.Initialize(companies);

            Portfolio = new PortfolioService();
            DividendService = new DividendService();
            Financials = new HouseholdFinancialState(_settings.StartingCash, _settings.StartingLoan, 0, 0);
            FamilyMood = new FamilyMoodState(_settings.StartingFamilyMood);
            SurvivalState = new HouseholdSurvivalState();
            Survival = new HouseholdSurvivalService(_settings, Financials, FamilyMood, SurvivalState, _rng, shopCatalog);

            SubscribeClockEvents();

            if (startInitialDay)
            {
                Start();
            }
        }

        /// <summary>
        /// Pre-simulates 60 trading days of history deterministically before Day 1 6:00 AM,
        /// then starts the session on Day 1 cleanly.
        /// </summary>
        public void InitializeNewRun(ulong seed)
        {
            HistoricalMarketPreSimulator.PreSimulate(PricingEngine.Companies, _settings, Clock.CurrentDate, seed);
            Start();
        }

        public void Start()
        {
            if (_hasStarted) return;
            _hasStarted = true;
            Clock.StartInitialDay();
        }

        public void AdvanceRealTime(double realDeltaSeconds)
        {
            double? pendingTrigger = NewsScheduler.GetPendingBreakingTriggerSeconds();
            Clock.AdvanceRealTime(realDeltaSeconds, pendingTrigger);
        }

        public void AdvanceClockBySeconds(double inGameSeconds, bool allowAutoRollover = true)
        {
            if (Clock.IsPaused || inGameSeconds <= 0.0d)
            {
                return;
            }

            double? pendingTrigger = NewsScheduler.GetPendingBreakingTriggerSeconds();
            Clock.AdvanceInGameSeconds(inGameSeconds, pendingTrigger, allowAutoRollover, emitPricingTicks: false);
        }

        public bool StepMarketPricingPulse()
        {
            if (Clock.IsPaused || !Clock.IsMarketOpen)
            {
                return false;
            }

            PricingEngine.StepPricingTick(Clock.InGameSeconds, Clock.SpeedMultiplier);
            return true;
        }

        public bool SkipToMarketOpen()
        {
            return Clock.SkipToMarketOpen();
        }

        public bool PassTimeWithFamily()
        {
            return Clock.PassTimeWithFamily();
        }

        public SleepRolloverSummary SleepToNextMorning()
        {
            double? pendingTrigger = NewsScheduler.GetPendingBreakingTriggerSeconds();
            Clock.SleepToNextMorning(pendingTrigger);
            return LastSleepSummary;
        }

        public HouseholdActionResult PassTimeWithFamily(FamilyMember target, int minutes = 60)
        {
            HouseholdActionResult canDo = Survival.CanSpendFamilyTime(target);
            if (!canDo.Success)
            {
                return canDo;
            }

            double inGameDelta = Math.Max(0, minutes) * 60.0d;
            double? pendingTrigger = NewsScheduler.GetPendingBreakingTriggerSeconds();
            if (inGameDelta > 0.0d)
            {
                // Cap at 11:00 PM curfew without triggering unrequested rollover.
                double maxAdvance = Math.Max(0.0d, GameClock.DayEndSeconds - Clock.InGameSeconds);
                Clock.AdvanceInGameSeconds(Math.Min(inGameDelta, maxAdvance), pendingTrigger, allowAutoRollover: false);
            }

            return Survival.RecordFamilyTime(target);
        }

        public HouseholdActionResult PurchaseShopItem(string itemId)
        {
            return Survival.PurchaseShopItem(itemId);
        }

        public HouseholdActionResult RepayLoanPrincipal(double amount)
        {
            double portfolioValue = Portfolio.CalculateTotalMarketValue(PricingEngine.CompaniesById);
            return Survival.RepayLoanPrincipal(amount, Clock.CurrentDate, Clock.DayNumber, portfolioValue);
        }

        public HouseholdActionResult PayOverdueBill()
        {
            return Survival.PayOverdueBill();
        }

        public HouseholdActionResult PayOverdueEmi()
        {
            return Survival.PayOverdueEmi();
        }

        public RunSummarySnapshot GetRunSummary()
        {
            double portfolioValue = Portfolio.CalculateTotalMarketValue(PricingEngine.CompaniesById);
            return Survival.BuildRunSummary(Clock.CurrentDate, Clock.DayNumber, portfolioValue);
        }

        public TradeResult BuyShares(string companyId, int quantity)
        {
            CompanyRuntimeState state = PricingEngine.GetCompany(companyId);
            if (state == null)
            {
                return new TradeResult(false, "Unknown company.", 0.0d, 0);
            }

            double cash = Financials.AvailableCash;
            TradeResult result = Portfolio.TryBuy(
                companyId,
                quantity,
                state.CurrentPrice,
                Clock.IsMarketOpen,
                ref cash,
                PricingEngine.CompaniesById);
            if (result.Success)
            {
                Financials.AvailableCash = cash;
            }
            return result;
        }

        public TradeResult SellShares(string companyId, int quantity)
        {
            CompanyRuntimeState state = PricingEngine.GetCompany(companyId);
            if (state == null)
            {
                return new TradeResult(false, "Unknown company.", 0.0d, 0);
            }

            double cash = Financials.AvailableCash;
            TradeResult result = Portfolio.TrySell(
                companyId,
                quantity,
                state.CurrentPrice,
                Clock.IsMarketOpen,
                ref cash);
            if (result.Success)
            {
                Financials.AvailableCash = cash;
            }
            return result;
        }

        public string ExportSaveJson(bool prettyPrint = true)
        {
            ClockSnapshot clockSnap = Clock.CreateSnapshot();
            NewsSchedulerSnapshot newsSnap = NewsScheduler.CreateSnapshot();

            var dto = new SaveDataDto
            {
                SchemaVersion = 3,
                AvailableCash = Financials.AvailableCash,
                OutstandingLoan = Financials.OutstandingLoan,
                OverdueBillAmount = Financials.OverdueBillAmount,
                OverdueEmiAmount = Financials.OverdueEmiAmount,
                TotalDividendsEarnedUsd = Financials.TotalDividendsEarnedUsd,
                TotalBillsPaidUsd = Financials.TotalBillsPaidUsd,
                TotalEmiPaidUsd = Financials.TotalEmiPaidUsd,
                TotalLoanPrincipalRepaidUsd = Financials.TotalLoanPrincipalRepaidUsd,
                MissedEmiCount = Financials.MissedEmiCount,
                MissedBillCount = Financials.MissedBillCount,
                FamilyMood = new FamilyMoodDto
                {
                    Father = FamilyMood.Father,
                    Wife = FamilyMood.Wife,
                    Daughter = FamilyMood.Daughter
                },
                PurchasedItemIds = new List<string>(SurvivalState.PurchasedItemIds),
                DailyFamilyTimeUses = new DailyFamilyTimeUsesDto
                {
                    Father = SurvivalState.FatherUsesToday,
                    Wife = SurvivalState.WifeUsesToday,
                    Daughter = SurvivalState.DaughterUsesToday
                },
                RunOutcomeState = (int)SurvivalState.RunOutcome,
                DefeatReason = (int)SurvivalState.DefeatReason,
                DemoMilestoneReached = SurvivalState.DemoMilestoneReached,
                RngState = _seededRng != null ? _seededRng.State.ToString(CultureInfo.InvariantCulture) : "0",
                Clock = new ClockSaveDto
                {
                    CurrentDateIso = clockSnap.CurrentDateIso,
                    DayNumber = clockSnap.DayNumber,
                    InGameSeconds = clockSnap.InGameSeconds,
                    SpeedMultiplier = clockSnap.SpeedMultiplier,
                    IsPaused = clockSnap.IsPaused,
                    MarketOpenedToday = clockSnap.MarketOpenedToday,
                    MarketClosedToday = clockSnap.MarketClosedToday,
                    NextPricingTickSeconds = clockSnap.NextPricingTickSeconds,
                    LastRecordedHour = clockSnap.LastRecordedHour
                },
                News = new NewsSchedulerSaveDto
                {
                    MorningPoolIds = newsSnap.MorningPoolIds,
                    BreakingPoolIds = newsSnap.BreakingPoolIds,
                    MorningCatalystPoolIds = newsSnap.MorningCatalystPoolIds,
                    BreakingCatalystPoolIds = newsSnap.BreakingCatalystPoolIds,
                    CurrentBreakingNewsProbability = newsSnap.CurrentBreakingNewsProbability,
                    BreakingNewsCountThisWeek = newsSnap.BreakingNewsCountThisWeek,
                    CurrentMorningNewsId = newsSnap.CurrentMorningNewsId,
                    HasScheduledBreakingToday = newsSnap.HasScheduledBreakingToday,
                    ScheduledBreakingNewsId = newsSnap.ScheduledBreakingNewsId,
                    ScheduledBreakingTriggerSeconds = newsSnap.ScheduledBreakingTriggerSeconds,
                    BreakingTriggeredToday = newsSnap.BreakingTriggeredToday,
                    TodayDisplayedNewsIds = newsSnap.TodayDisplayedNewsIds,
                    LastCatalystCompanyId = newsSnap.LastCatalystCompanyId,
                    CurrentMorningCatalyst = ToDynamicSaveDto(newsSnap.CurrentMorningDynamicEntry),
                    ScheduledBreakingCatalyst = ToDynamicSaveDto(newsSnap.ScheduledBreakingDynamicEntry)
                }
            };

            for (int i = 0; i < PricingEngine.Companies.Count; i++)
            {
                CompanyRuntimeState c = PricingEngine.Companies[i];
                var cDto = new CompanySaveDto
                {
                    CompanyId = c.Definition.CompanyId,
                    PreviousClose = c.PreviousClose,
                    OpenPrice = c.OpenPrice,
                    CurrentPrice = c.CurrentPrice,
                    TargetPrice = c.TargetPrice,
                    AffectedByMorningNews = c.AffectedByMorningNews,
                    MorningFadeOccurred = c.MorningFadeOccurred,
                    HasNewsImpactToday = c.HasNewsImpactToday,
                    AccumulatedNewsTargetImpact = c.AccumulatedNewsTargetImpact,
                    HasCatalystOverrideToday = c.HasCatalystOverrideToday,
                    ActiveCatalystClamp = c.ActiveCatalystClamp,
                    PendingFollowThroughImpact = c.PendingFollowThroughImpact,
                    ChartArchetype = (int)c.ChartArchetype,
                    HistoricalNewsBlurbs = new List<string>(c.HistoricalNewsBlurbs)
                };

                for (int j = 0; j < c.TodayHourlyPoints.Count; j++)
                {
                    cDto.TodayHourlyPoints.Add(new HourlyPointSaveDto
                    {
                        Hour = c.TodayHourlyPoints[j].Hour,
                        Price = c.TodayHourlyPoints[j].Price
                    });
                }

                for (int j = 0; j < c.TodayIntradayPoints.Count; j++)
                {
                    cDto.TodayIntradayPoints.Add(new IntradayPointSaveDto
                    {
                        InGameSeconds = c.TodayIntradayPoints[j].InGameSeconds,
                        Price = c.TodayIntradayPoints[j].Price
                    });
                }

                for (int j = 0; j < c.DailyClosingHistory.Count; j++)
                {
                    cDto.DailyClosingHistory.Add(new DailyCloseSaveDto
                    {
                        DayNumber = c.DailyClosingHistory[j].DayNumber,
                        DateIso = c.DailyClosingHistory[j].DateIso,
                        ClosePrice = c.DailyClosingHistory[j].ClosePrice
                    });
                }

                dto.Companies.Add(cDto);
            }

            foreach (HoldingState h in Portfolio.Holdings)
            {
                dto.Holdings.Add(new HoldingSaveDto
                {
                    CompanyId = h.CompanyId,
                    SharesOwned = h.SharesOwned,
                    AveragePurchasePrice = h.AveragePurchasePrice,
                    RemainingCostBasis = h.RemainingCostBasis
                });
            }

            return SaveLoadSerializer.Serialize(dto, prettyPrint);
        }

        public void LoadFromSaveJson(string json)
        {
            SaveDataDto dto = SaveLoadSerializer.Deserialize(json);

            Financials.AvailableCash = dto.AvailableCash;
            Financials.OutstandingLoan = dto.OutstandingLoan;
            Financials.OverdueBillAmount = dto.OverdueBillAmount;
            Financials.OverdueEmiAmount = dto.OverdueEmiAmount;
            Financials.TotalDividendsEarnedUsd = dto.TotalDividendsEarnedUsd;
            Financials.TotalBillsPaidUsd = dto.TotalBillsPaidUsd;
            Financials.TotalEmiPaidUsd = dto.TotalEmiPaidUsd;
            Financials.TotalLoanPrincipalRepaidUsd = dto.TotalLoanPrincipalRepaidUsd;
            Financials.MissedEmiCount = dto.MissedEmiCount;
            Financials.MissedBillCount = dto.MissedBillCount;

            if (dto.FamilyMood != null)
            {
                FamilyMood.Father = dto.FamilyMood.Father;
                FamilyMood.Wife = dto.FamilyMood.Wife;
                FamilyMood.Daughter = dto.FamilyMood.Daughter;
            }

            SurvivalState.ReplacePurchasedItems(dto.PurchasedItemIds);
            if (dto.DailyFamilyTimeUses != null)
            {
                SurvivalState.FatherUsesToday = dto.DailyFamilyTimeUses.Father;
                SurvivalState.WifeUsesToday = dto.DailyFamilyTimeUses.Wife;
                SurvivalState.DaughterUsesToday = dto.DailyFamilyTimeUses.Daughter;
            }
            else
            {
                SurvivalState.ResetDailyCounters();
            }

            SurvivalState.RunOutcome = Enum.IsDefined(typeof(RunOutcomeState), dto.RunOutcomeState)
                ? (RunOutcomeState)dto.RunOutcomeState
                : RunOutcomeState.Active;
            SurvivalState.DefeatReason = Enum.IsDefined(typeof(DefeatReason), dto.DefeatReason)
                ? (DefeatReason)dto.DefeatReason
                : DefeatReason.None;
            SurvivalState.DemoMilestoneReached = dto.DemoMilestoneReached;

            if (_seededRng != null && ulong.TryParse(dto.RngState, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong parsedState) && parsedState != 0UL)
            {
                _seededRng.State = parsedState;
            }

            // Force SpeedMultiplier back to 1.0x on load (SDD v1.2).
            Clock.RestoreSnapshot(new ClockSnapshot
            {
                CurrentDateIso = dto.Clock.CurrentDateIso,
                DayNumber = dto.Clock.DayNumber,
                InGameSeconds = dto.Clock.InGameSeconds,
                SpeedMultiplier = dto.Clock.SpeedMultiplier,
                IsPaused = dto.Clock.IsPaused,
                MarketOpenedToday = dto.Clock.MarketOpenedToday,
                MarketClosedToday = dto.Clock.MarketClosedToday,
                NextPricingTickSeconds = dto.Clock.NextPricingTickSeconds,
                LastRecordedHour = dto.Clock.LastRecordedHour
            }, resetSpeedTo1x: true);

            NewsScheduler.RestoreSnapshot(new NewsSchedulerSnapshot
            {
                MorningPoolIds = dto.News.MorningPoolIds,
                BreakingPoolIds = dto.News.BreakingPoolIds,
                MorningCatalystPoolIds = dto.News.MorningCatalystPoolIds,
                BreakingCatalystPoolIds = dto.News.BreakingCatalystPoolIds,
                CurrentBreakingNewsProbability = dto.News.CurrentBreakingNewsProbability,
                BreakingNewsCountThisWeek = dto.News.BreakingNewsCountThisWeek,
                CurrentMorningNewsId = dto.News.CurrentMorningNewsId,
                HasScheduledBreakingToday = dto.News.HasScheduledBreakingToday,
                ScheduledBreakingNewsId = dto.News.ScheduledBreakingNewsId,
                ScheduledBreakingTriggerSeconds = dto.News.ScheduledBreakingTriggerSeconds,
                BreakingTriggeredToday = dto.News.BreakingTriggeredToday,
                TodayDisplayedNewsIds = dto.News.TodayDisplayedNewsIds,
                LastCatalystCompanyId = dto.News.LastCatalystCompanyId,
                CurrentMorningDynamicEntry = FromDynamicSaveDto(dto.News.CurrentMorningCatalyst),
                ScheduledBreakingDynamicEntry = FromDynamicSaveDto(dto.News.ScheduledBreakingCatalyst)
            });

            if (dto.Companies != null)
            {
                for (int i = 0; i < dto.Companies.Count; i++)
                {
                    CompanySaveDto cDto = dto.Companies[i];
                    CompanyRuntimeState state = PricingEngine.GetCompany(cDto.CompanyId);
                    if (state == null) continue;

                    state.PreviousClose = cDto.PreviousClose;
                    state.OpenPrice = cDto.OpenPrice;
                    state.CurrentPrice = cDto.CurrentPrice;
                    state.TargetPrice = cDto.TargetPrice;
                    state.AffectedByMorningNews = cDto.AffectedByMorningNews;
                    state.MorningFadeOccurred = cDto.MorningFadeOccurred;
                    state.HasNewsImpactToday = cDto.HasNewsImpactToday;
                    state.AccumulatedNewsTargetImpact = cDto.AccumulatedNewsTargetImpact;
                    state.HasCatalystOverrideToday = cDto.HasCatalystOverrideToday;
                    state.ActiveCatalystClamp = cDto.ActiveCatalystClamp;
                    state.PendingFollowThroughImpact = cDto.PendingFollowThroughImpact;
                    state.ChartArchetype = Enum.IsDefined(typeof(ChartArchetype), cDto.ChartArchetype)
                        ? (ChartArchetype)cDto.ChartArchetype
                        : ChartArchetype.SteadyBlueChip;
                    state.HistoricalNewsBlurbs = cDto.HistoricalNewsBlurbs != null
                        ? new List<string>(cDto.HistoricalNewsBlurbs)
                        : new List<string>();

                    state.TodayHourlyPoints.Clear();
                    if (cDto.TodayHourlyPoints != null)
                    {
                        for (int j = 0; j < cDto.TodayHourlyPoints.Count; j++)
                        {
                            state.TodayHourlyPoints.Add(new HourlyPricePoint(
                                cDto.TodayHourlyPoints[j].Hour,
                                cDto.TodayHourlyPoints[j].Price));
                        }
                    }

                    state.TodayIntradayPoints.Clear();
                    if (cDto.TodayIntradayPoints != null)
                    {
                        for (int j = 0; j < cDto.TodayIntradayPoints.Count; j++)
                        {
                            state.TodayIntradayPoints.Add(new IntradayPricePoint(
                                cDto.TodayIntradayPoints[j].InGameSeconds,
                                cDto.TodayIntradayPoints[j].Price));
                        }
                    }

                    state.DailyClosingHistory.Clear();
                    if (cDto.DailyClosingHistory != null)
                    {
                        for (int j = 0; j < cDto.DailyClosingHistory.Count; j++)
                        {
                            state.DailyClosingHistory.Add(new DailyClosingPrice(
                                cDto.DailyClosingHistory[j].DayNumber,
                                cDto.DailyClosingHistory[j].DateIso,
                                cDto.DailyClosingHistory[j].ClosePrice));
                        }
                    }
                }
            }

            var loadedHoldings = new List<HoldingState>();
            if (dto.Holdings != null)
            {
                for (int i = 0; i < dto.Holdings.Count; i++)
                {
                    HoldingSaveDto h = dto.Holdings[i];
                    loadedHoldings.Add(new HoldingState(h.CompanyId, h.SharesOwned, h.AveragePurchasePrice, h.RemainingCostBasis));
                }
            }
            Portfolio.ReplaceHoldings(loadedHoldings);
            _hasStarted = true;
        }

        private void SubscribeClockEvents()
        {
            Clock.OnFirstOfMonth += HandleFirstOfMonth;
            Clock.OnDayStarted += HandleDayStarted;
            Clock.OnMarketOpen += HandleMarketOpen;
            Clock.OnTimeProgressed += HandleTimeProgressed;
            Clock.OnPricingTick += HandlePricingTick;
            Clock.OnHourReached += HandleHourReached;
            Clock.OnMarketClose += HandleMarketClose;
            Clock.OnFamilyTimePassed += HandleFamilyTimePassed;
        }

        private void HandleFirstOfMonth(DateTime date, int dayNumber)
        {
            double cash = Financials.AvailableCash;
            DividendPayoutSummary summary = DividendService.ProcessMonthlyDividends(
                date,
                Portfolio.Holdings,
                PricingEngine.CompaniesById,
                ref cash);
            Financials.AvailableCash = cash;
            _pendingMorningDividends = summary;
            OnDividendsPaid?.Invoke(summary);
        }

        private void HandleDayStarted(DateTime date, int dayNumber, bool isWeekday)
        {
            if (dayNumber > 1)
            {
                double portfolioValue = Portfolio.CalculateTotalMarketValue(PricingEngine.CompaniesById);
                LastSleepSummary = Survival.ProcessNewMorning(
                    date,
                    dayNumber,
                    Clock.LastRolloverWasAutoSleep,
                    _pendingMorningDividends,
                    portfolioValue);
                _pendingMorningDividends = null;
            }

            if (isWeekday)
            {
                NewsEntryData morning = NewsScheduler.OnNewDay(date, true, dayNumber);
                bool promotePreviousClose = dayNumber > 1;
                NewsApplicationResult result = PricingEngine.PrepareTradingDay(morning, promotePreviousClose);
                OnMorningNewsPublished?.Invoke(result);
            }
            else
            {
                NewsScheduler.OnNewDay(date, false, dayNumber);
            }

            OnDayRolledOver?.Invoke(date, dayNumber, isWeekday);
        }

        private void HandleMarketOpen()
        {
            PricingEngine.OnMarketOpen();
            OnMarketOpened?.Invoke();
        }

        private void HandleTimeProgressed(double inGameSeconds)
        {
            if (!Clock.IsWeekday) return;
            NewsEntryData breaking = NewsScheduler.TryTriggerScheduledBreakingNews(inGameSeconds);
            if (breaking != null)
            {
                NewsApplicationResult result = PricingEngine.ApplyBreakingNews(breaking);
                OnBreakingNewsPublished?.Invoke(result);
            }
        }

        private void HandlePricingTick(double inGameSeconds)
        {
            PricingEngine.StepPricingTick(inGameSeconds);
        }

        private void HandleHourReached(int hour)
        {
            PricingEngine.RecordHourlyPoint(hour);
        }

        private void HandleMarketClose()
        {
            string dateIso = Clock.CurrentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            PricingEngine.OnMarketClose(Clock.DayNumber, dateIso);
            PricingEngine.RecordHourlyPoint(16);
            OnMarketClosed?.Invoke();
        }

        private void HandleFamilyTimePassed()
        {
            FamilyMood.ApplyBoost(_settings.FamilyMoodBoostOnPassTime);
        }

        private static DynamicNewsSaveDto ToDynamicSaveDto(NewsEntryData entry)
        {
            if (entry == null || !entry.IsCompanyCatalyst) return null;
            return new DynamicNewsSaveDto
            {
                NewsId = entry.NewsId,
                Headline = entry.Headline,
                Body = entry.Body,
                NewsType = (int)entry.NewsType,
                CatalystType = (int)entry.CatalystType,
                TargetCompanyId = entry.TargetCompanyId,
                TargetCompanyName = entry.TargetCompanyName,
                TargetTicker = entry.TargetTicker,
                TargetSector = (int)entry.TargetSector,
                DealValueUsd = entry.DealValueUsd,
                IsPositiveCatalyst = entry.IsPositiveCatalyst,
                IsExtremeCatalyst = entry.IsExtremeCatalyst
            };
        }

        private static NewsEntryData FromDynamicSaveDto(DynamicNewsSaveDto d)
        {
            if (d == null || string.IsNullOrEmpty(d.NewsId)) return null;
            return new NewsEntryData(
                d.NewsId,
                d.Headline,
                d.Body,
                Enum.IsDefined(typeof(NewsType), d.NewsType) ? (NewsType)d.NewsType : NewsType.Morning,
                null,
                null,
                isCompanyCatalyst: true,
                catalystType: Enum.IsDefined(typeof(CatalystType), d.CatalystType) ? (CatalystType)d.CatalystType : CatalystType.MajorDeal,
                targetCompanyId: d.TargetCompanyId,
                targetCompanyName: d.TargetCompanyName,
                targetTicker: d.TargetTicker,
                targetSector: Enum.IsDefined(typeof(MarketSector), d.TargetSector) ? (MarketSector)d.TargetSector : MarketSector.Technology,
                dealValueUsd: d.DealValueUsd,
                isPositiveCatalyst: d.IsPositiveCatalyst,
                isExtremeCatalyst: d.IsExtremeCatalyst);
        }
    }
}
