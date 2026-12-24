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
        private bool _skipNextMorningMoodDecay;
        private DividendPayoutSummary _pendingMorningDividends;

        public GameClock Clock { get; }
        public NewsScheduler NewsScheduler { get; }
        public WifeTipScheduler WifeTips { get; }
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
        public event Action<IReadOnlyList<NewsApplicationResult>> OnMorningNewsFeedPublished;
        public event Action<NewsApplicationResult> OnBreakingNewsPublished;
        public event Action<StopLossExecutionEvent> OnStopLossTriggered;
        public event Action<ActiveSpikeAndFadeTip> OnWifeTipTriggered;
        public event Action<int> OnEveningFamilyTimeCompleted;
        public event Action<WeekendOutingResult> OnWeekendOutingCompleted;
        public event Action<DaughterInterruptionEvent> OnDaughterInterruptionTriggered;
        public event Action<DaughterInterruptionResolutionResult> OnDaughterInterruptionResolved;
        public event Action<MonthlyLoanPaymentDueEvent> OnMonthlyLoanPaymentDue;
        public event Action<MonthlyLoanPaymentResult> OnMonthlyLoanPaymentResolved;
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
            IReadOnlyList<CompanyCatalystTemplate> catalystTemplates = null,
            IReadOnlyList<NewsEntryData> macroNews = null)
        {
            _settings = settings ?? MarketBalanceSettings.CreateDefault();
            _rng = rng ?? new SeededRandomSource();
            _seededRng = _rng as SeededRandomSource;

            Clock = new GameClock(_settings, startDate);
            NewsScheduler = new NewsScheduler(_settings, _rng, morningNews, breakingNews, catalystTemplates, companies, macroNews);
            ulong tipSeed = _seededRng != null ? _seededRng.State : 7UL;
            WifeTips = new WifeTipScheduler(_settings, tipSeed);
            PricingEngine = new MarketPricingEngine(_settings, _rng);
            PricingEngine.Initialize(companies);

            Portfolio = new PortfolioService();
            DividendService = new DividendService();
            Financials = new HouseholdFinancialState(_settings.StartingCash, _settings.StartingLoan, 0, 0);
            FamilyMood = new FamilyMoodState(_settings.StartingFamilyMood);
            SurvivalState = new HouseholdSurvivalState();
            Survival = new HouseholdSurvivalService(_settings, Financials, FamilyMood, SurvivalState, _rng, shopCatalog);
            Survival.OnMonthlyLoanPaymentDue += e => OnMonthlyLoanPaymentDue?.Invoke(e);
            Survival.OnMonthlyLoanPaymentResolved += r => OnMonthlyLoanPaymentResolved?.Invoke(r);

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
            double? pendingTrigger = GetNextPendingEventTriggerSeconds();
            Clock.AdvanceRealTime(realDeltaSeconds, pendingTrigger);
        }

        public void AdvanceClockBySeconds(double inGameSeconds, bool allowAutoRollover = true)
        {
            if (Clock.IsPaused || inGameSeconds <= 0.0d)
            {
                return;
            }

            double? pendingTrigger = GetNextPendingEventTriggerSeconds();
            Clock.AdvanceInGameSeconds(inGameSeconds, pendingTrigger, allowAutoRollover, emitPricingTicks: false);
        }

        private double? GetNextPendingEventTriggerSeconds()
        {
            double? earliest = NewsScheduler.GetPendingBreakingTriggerSeconds();
            double? tip = WifeTips.GetPendingTipTriggerSeconds();
            if (tip.HasValue && (!earliest.HasValue || tip.Value < earliest.Value))
            {
                earliest = tip;
            }
            if (Clock.IsWeekday && SurvivalState.EveningFamilyTimeBooked && !SurvivalState.EveningFamilyTimeCompletedToday)
            {
                double eveningSec = _settings.EveningFamilyTimeStartSeconds;
                if (eveningSec >= Clock.InGameSeconds - 1e-7d && (!earliest.HasValue || eveningSec < earliest.Value))
                {
                    earliest = eveningSec;
                }
            }
            return earliest;
        }

        public bool StepMarketPricingPulse()
        {
            if (Clock.IsPaused || !Clock.IsMarketOpen)
            {
                return false;
            }

            PricingEngine.StepPricingTick(Clock.InGameSeconds, Clock.SpeedMultiplier);
            EvaluateActiveStopLosses();
            return true;
        }

        public List<StopLossExecutionEvent> EvaluateActiveStopLosses()
        {
            double cash = Financials.AvailableCash;
            List<StopLossExecutionEvent> events = Portfolio.EvaluateStopLosses(
                PricingEngine.CompaniesById,
                Clock.IsMarketOpen,
                ref cash);
            if (events.Count > 0)
            {
                Financials.AvailableCash = cash;
                for (int i = 0; i < events.Count; i++)
                {
                    OnStopLossTriggered?.Invoke(events[i]);
                }
            }
            return events;
        }

        public StopLossResult SetStopLoss(string companyId, double stopLossPrice)
        {
            CompanyRuntimeState state = PricingEngine.GetCompany(companyId);
            if (state == null)
            {
                return new StopLossResult(false, "Unknown company.", 0.0d);
            }
            return Portfolio.SetStopLoss(companyId, stopLossPrice, state.CurrentPrice);
        }

        public StopLossResult ClearStopLoss(string companyId)
        {
            return Portfolio.ClearStopLoss(companyId);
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
            double? pendingTrigger = GetNextPendingEventTriggerSeconds();
            Clock.SleepToNextMorning(pendingTrigger);
            return LastSleepSummary;
        }

        public HouseholdActionResult SpendTimeWithWife()
        {
            HouseholdActionResult canDo = Survival.CanSpendTimeWithWife(Clock.InGameSeconds);
            if (!canDo.Success) return canDo;

            double startSec = Clock.InGameSeconds;
            int minutes = Survival.GetQualityTimeDurationMinutes(Clock.IsWeekday, startSec);
            double deltaSec = Math.Max(0, minutes) * 60.0d;
            double maxAdvance = Math.Max(0.0d, GameClock.DayEndSeconds - Clock.InGameSeconds);
            if (deltaSec > 0.0d && maxAdvance > 0.0d)
            {
                Clock.AdvanceInGameSeconds(Math.Min(deltaSec, maxAdvance), GetNextPendingEventTriggerSeconds(), allowAutoRollover: false);
            }
            return Survival.RecordSpendTimeWithWife(Clock.IsWeekday, startSec);
        }

        public HouseholdActionResult PlayWithDaughter()
        {
            HouseholdActionResult canDo = Survival.CanPlayWithDaughter(Clock.InGameSeconds);
            if (!canDo.Success) return canDo;

            double startSec = Clock.InGameSeconds;
            int minutes = Survival.GetQualityTimeDurationMinutes(Clock.IsWeekday, startSec);
            double deltaSec = Math.Max(0, minutes) * 60.0d;
            double maxAdvance = Math.Max(0.0d, GameClock.DayEndSeconds - Clock.InGameSeconds);
            if (deltaSec > 0.0d && maxAdvance > 0.0d)
            {
                Clock.AdvanceInGameSeconds(Math.Min(deltaSec, maxAdvance), GetNextPendingEventTriggerSeconds(), allowAutoRollover: false);
            }
            return Survival.RecordPlayWithDaughter(Clock.IsWeekday, startSec);
        }

        public HouseholdActionResult BookEveningFamilyTime(out bool rolledOverImmediately)
        {
            rolledOverImmediately = false;
            HouseholdActionResult result = Survival.BookEveningFamilyTime(Clock.IsWeekday, Clock.InGameSeconds);
            if (!result.Success) return result;

            // If booked between 4:00 PM and 4:29 PM, immediately execute the 5 PM - 11 PM evening block & sleep cleanly to next 6 AM.
            if (Clock.InGameSeconds >= GameClock.MarketCloseSeconds - 1e-7d)
            {
                int boost = Survival.ExecuteBookedEveningFamilyTime();
                OnEveningFamilyTimeCompleted?.Invoke(boost);
                SleepToNextMorning();
                rolledOverImmediately = true;
                return new HouseholdActionResult(true, $"Enjoyed Evening Family Time (+{boost} mood to Father, Wife & Daughter).");
            }
            return result;
        }

        public WeekendOutingResult TakeWeekendOuting(WeekendOutingTier tier, int photoPoolCount = 3, bool rolloverImmediately = true)
        {
            WeekendOutingResult result = Survival.ExecuteWeekendOuting(tier, Clock.IsWeekend, photoPoolCount);
            if (!result.Success) return result;

            if (rolloverImmediately)
            {
                _skipNextMorningMoodDecay = true;
                SleepRolloverSummary summary = SleepToNextMorning();
                result.RolloverSummary = summary;
            }
            OnWeekendOutingCompleted?.Invoke(result);
            return result;
        }

        public DaughterInterruptionEvent TriggerDaughterInterruptionCheckNow()
        {
            DaughterInterruptionEvent evt = Survival.TryEvaluateDaughterInterruption(
                Clock.DayNumber,
                Clock.InGameSeconds,
                Clock.IsWeekday);
            if (evt != null)
            {
                OnDaughterInterruptionTriggered?.Invoke(evt);
            }
            return evt;
        }

        public DaughterInterruptionResolutionResult ResolveDaughterInterruption(DaughterInterruptionChoice choice)
        {
            DaughterInterruptionResolutionResult guard = Survival.CanResolveDaughterInterruption(choice);
            if (!guard.Success) return guard;

            int minutesToAdvance = choice == DaughterInterruptionChoice.Hug
                ? Math.Max(1, _settings.DaughterHugTimeMinutes)
                : (choice == DaughterInterruptionChoice.Play ? Math.Max(15, _settings.DaughterPlayInterruptTimeMinutes) : 0);

            if (minutesToAdvance > 0)
            {
                double deltaSec = minutesToAdvance * 60.0d;
                double maxAdvance = Math.Max(0.0d, GameClock.DayEndSeconds - Clock.InGameSeconds);
                if (maxAdvance > 0.0d)
                {
                    Clock.AdvanceInGameSeconds(Math.Min(deltaSec, maxAdvance), GetNextPendingEventTriggerSeconds(), allowAutoRollover: false);
                }
            }

            DaughterInterruptionResolutionResult result = Survival.ApplyDaughterInterruptionChoice(
                choice,
                Clock.DayNumber,
                Clock.InGameSeconds);
            if (result.Success)
            {
                OnDaughterInterruptionResolved?.Invoke(result);
            }
            return result;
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

        public MonthlyLoanPaymentResult ConfirmMonthlyLoanPayment(double paymentAmount)
        {
            double portfolioValue = Portfolio.CalculateTotalMarketValue(PricingEngine.CompaniesById);
            return Survival.ConfirmMonthlyLoanPayment(paymentAmount, Clock.CurrentDate, Clock.DayNumber, portfolioValue);
        }

        public MonthlyLoanPaymentResult DeferMonthlyLoanPayment()
        {
            double portfolioValue = Portfolio.CalculateTotalMarketValue(PricingEngine.CompaniesById);
            return Survival.DeferMonthlyLoanPayment(Clock.CurrentDate, Clock.DayNumber, portfolioValue);
        }

        public RunSummarySnapshot GetRunSummary()
        {
            double portfolioValue = Portfolio.CalculateTotalMarketValue(PricingEngine.CompaniesById);
            return Survival.BuildRunSummary(Clock.CurrentDate, Clock.DayNumber, portfolioValue);
        }

        public TradeResult BuyShares(string companyId, int quantity, double? optionalStopLossPrice = null)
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
                PricingEngine.CompaniesById,
                optionalStopLossPrice);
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
                SchemaVersion = 4,
                DaysSurvived = Clock.DaysSurvived,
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
                DailyQualityTimeUsed = SurvivalState.DailyQualityTimeUsed,
                EveningQualityTimeSlotUsed = SurvivalState.EveningQualityTimeSlotUsed,
                EveningFamilyTimeBooked = SurvivalState.EveningFamilyTimeBooked,
                EveningFamilyTimeCompletedToday = SurvivalState.EveningFamilyTimeCompletedToday,
                IsMonthlyLoanPaymentDue = SurvivalState.IsMonthlyLoanPaymentDue,
                PendingLoanMinimumEmi = SurvivalState.PendingLoanMinimumEmi,
                DaughterCalmUntilDay = SurvivalState.DaughterCalmUntilDay,
                DaughterCalmUntilSeconds = SurvivalState.DaughterCalmUntilSeconds,
                DaughterNextInterruptAtSeconds = SurvivalState.DaughterNextInterruptAtSeconds,
                UsedOutingPhotoIndices = CloneUsedOutingPhotos(SurvivalState.UsedOutingPhotoIndices),
                WifeTips = ToWifeTipSaveDto(WifeTips.CreateSnapshot()),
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
                    MacroPoolIds = newsSnap.MacroPoolIds,
                    MorningPoolIds = newsSnap.MorningPoolIds,
                    BreakingPoolIds = newsSnap.BreakingPoolIds,
                    MorningCatalystPoolIds = newsSnap.MorningCatalystPoolIds,
                    BreakingCatalystPoolIds = newsSnap.BreakingCatalystPoolIds,
                    CurrentBreakingNewsProbability = newsSnap.CurrentBreakingNewsProbability,
                    BreakingNewsCountThisWeek = newsSnap.BreakingNewsCountThisWeek,
                    WeeklyCompanyCatalystCount = newsSnap.WeeklyCompanyCatalystCount,
                    WeeklyCompanyCatalystBudget = newsSnap.WeeklyCompanyCatalystBudget,
                    CurrentMorningNewsId = newsSnap.CurrentMorningNewsId,
                    CurrentMorningNewsIds = newsSnap.CurrentMorningNewsIds,
                    TriggeredBreakingNewsIds = newsSnap.TriggeredBreakingNewsIds,
                    TriggeredBreakingNewsSeconds = newsSnap.TriggeredBreakingNewsSeconds,
                    HasScheduledBreakingToday = newsSnap.HasScheduledBreakingToday,
                    ScheduledBreakingNewsId = newsSnap.ScheduledBreakingNewsId,
                    ScheduledBreakingTriggerSeconds = newsSnap.ScheduledBreakingTriggerSeconds,
                    BreakingTriggeredToday = newsSnap.BreakingTriggeredToday,
                    TodayDisplayedNewsIds = newsSnap.TodayDisplayedNewsIds,
                    LastCatalystCompanyId = newsSnap.LastCatalystCompanyId,
                    CurrentMorningCatalyst = ToDynamicSaveDto(newsSnap.CurrentMorningDynamicEntry),
                    ScheduledBreakingCatalyst = ToDynamicSaveDto(newsSnap.ScheduledBreakingDynamicEntry),
                    DynamicNewsEntries = ToDynamicSaveDtoList(newsSnap.DynamicNewsEntries)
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
                    RemainingCostBasis = h.RemainingCostBasis,
                    StopLossPrice = h.StopLossPrice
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

            SurvivalState.DailyQualityTimeUsed = dto.DailyQualityTimeUsed;
            SurvivalState.EveningQualityTimeSlotUsed = dto.EveningQualityTimeSlotUsed;
            SurvivalState.EveningFamilyTimeBooked = dto.EveningFamilyTimeBooked;
            SurvivalState.EveningFamilyTimeCompletedToday = dto.EveningFamilyTimeCompletedToday;
            SurvivalState.IsMonthlyLoanPaymentDue = dto.IsMonthlyLoanPaymentDue;
            SurvivalState.PendingLoanMinimumEmi = dto.PendingLoanMinimumEmi;
            SurvivalState.DaughterCalmUntilDay = dto.DaughterCalmUntilDay;
            SurvivalState.DaughterCalmUntilSeconds = dto.DaughterCalmUntilSeconds;
            SurvivalState.DaughterNextInterruptAtSeconds = dto.DaughterNextInterruptAtSeconds;
            SurvivalState.DaughterInterruptionPending = false;
            SurvivalState.ReplaceUsedOutingPhotoIndices(dto.UsedOutingPhotoIndices);

            if (dto.WifeTips != null)
            {
                WifeTipSchedulerSnapshot tipSnap = FromWifeTipSaveDto(dto.WifeTips);
                WifeTips.RestoreSnapshot(tipSnap);
                if (tipSnap.ScheduledTipToday != null && tipSnap.ScheduledTipToday.HasTriggered)
                {
                    PricingEngine.SetActiveSpikeAndFadeTip(WifeTips.ScheduledTipToday);
                }
                else
                {
                    PricingEngine.ClearActiveSpikeAndFadeTip();
                }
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
            int restoredDay = dto.Clock.DayNumber > 0 ? dto.Clock.DayNumber : (dto.DaysSurvived > 0 ? dto.DaysSurvived : 1);
            Clock.RestoreSnapshot(new ClockSnapshot
            {
                CurrentDateIso = dto.Clock.CurrentDateIso,
                DayNumber = restoredDay,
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
                MacroPoolIds = dto.News.MacroPoolIds,
                MorningPoolIds = dto.News.MorningPoolIds,
                BreakingPoolIds = dto.News.BreakingPoolIds,
                MorningCatalystPoolIds = dto.News.MorningCatalystPoolIds,
                BreakingCatalystPoolIds = dto.News.BreakingCatalystPoolIds,
                CurrentBreakingNewsProbability = dto.News.CurrentBreakingNewsProbability,
                BreakingNewsCountThisWeek = dto.News.BreakingNewsCountThisWeek,
                WeeklyCompanyCatalystCount = dto.News.WeeklyCompanyCatalystCount,
                WeeklyCompanyCatalystBudget = dto.News.WeeklyCompanyCatalystBudget,
                CurrentMorningNewsId = dto.News.CurrentMorningNewsId,
                CurrentMorningNewsIds = dto.News.CurrentMorningNewsIds,
                TriggeredBreakingNewsIds = dto.News.TriggeredBreakingNewsIds,
                TriggeredBreakingNewsSeconds = dto.News.TriggeredBreakingNewsSeconds,
                HasScheduledBreakingToday = dto.News.HasScheduledBreakingToday,
                ScheduledBreakingNewsId = dto.News.ScheduledBreakingNewsId,
                ScheduledBreakingTriggerSeconds = dto.News.ScheduledBreakingTriggerSeconds,
                BreakingTriggeredToday = dto.News.BreakingTriggeredToday,
                TodayDisplayedNewsIds = dto.News.TodayDisplayedNewsIds,
                LastCatalystCompanyId = dto.News.LastCatalystCompanyId,
                CurrentMorningDynamicEntry = FromDynamicSaveDto(dto.News.CurrentMorningCatalyst),
                ScheduledBreakingDynamicEntry = FromDynamicSaveDto(dto.News.ScheduledBreakingCatalyst),
                DynamicNewsEntries = FromDynamicSaveDtoList(dto.News.DynamicNewsEntries)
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
                    loadedHoldings.Add(new HoldingState(h.CompanyId, h.SharesOwned, h.AveragePurchasePrice, h.RemainingCostBasis, h.StopLossPrice));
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
                bool skipDecay = _skipNextMorningMoodDecay;
                _skipNextMorningMoodDecay = false;
                double portfolioValue = Portfolio.CalculateTotalMarketValue(PricingEngine.CompaniesById);
                LastSleepSummary = Survival.ProcessNewMorning(
                    date,
                    dayNumber,
                    Clock.LastRolloverWasAutoSleep,
                    _pendingMorningDividends,
                    portfolioValue,
                    skipMoodDecay: skipDecay);
                _pendingMorningDividends = null;
            }

            if (isWeekday)
            {
                IReadOnlyList<NewsEntryData> morningItems = NewsScheduler.OnNewDayMulti(date, true, dayNumber);
                bool promotePreviousClose = dayNumber > 1;
                List<NewsApplicationResult> results = PricingEngine.PrepareTradingDayMulti(morningItems, promotePreviousClose);
                WifeTips.OnNewTradingDay(true, FamilyMood.Wife, PricingEngine.Companies);
                OnMorningNewsFeedPublished?.Invoke(results);
                OnMorningNewsPublished?.Invoke(results.Count > 0 ? results[0] : new NewsApplicationResult(null, new List<SectorNewsOutcome>()));
            }
            else
            {
                NewsScheduler.OnNewDay(date, false, dayNumber);
                WifeTips.OnNewTradingDay(false, FamilyMood.Wife, PricingEngine.Companies);
            }

            OnDayRolledOver?.Invoke(date, dayNumber, isWeekday);
        }

        private void HandleMarketOpen()
        {
            PricingEngine.OnMarketOpen();
            OnMarketOpened?.Invoke();
            EvaluateActiveStopLosses();
        }

        private void HandleTimeProgressed(double inGameSeconds)
        {
            if (Clock.IsWeekday)
            {
                NewsEntryData breaking = NewsScheduler.TryTriggerScheduledBreakingNews(inGameSeconds);
                if (breaking != null)
                {
                    NewsApplicationResult result = PricingEngine.ApplyBreakingNews(breaking);
                    OnBreakingNewsPublished?.Invoke(result);
                }

                ActiveSpikeAndFadeTip tip = WifeTips.TryTriggerScheduledTip(inGameSeconds, PricingEngine);
                if (tip != null)
                {
                    OnWifeTipTriggered?.Invoke(tip);
                }

                if (SurvivalState.EveningFamilyTimeBooked
                    && !SurvivalState.EveningFamilyTimeCompletedToday
                    && inGameSeconds >= _settings.EveningFamilyTimeStartSeconds - 1e-7d)
                {
                    int boost = Survival.ExecuteBookedEveningFamilyTime();
                    OnEveningFamilyTimeCompleted?.Invoke(boost);
                }
            }

            DaughterInterruptionEvent interrupt = Survival.TryEvaluateDaughterInterruption(
                Clock.DayNumber,
                inGameSeconds,
                Clock.IsWeekday);
            if (interrupt != null)
            {
                OnDaughterInterruptionTriggered?.Invoke(interrupt);
            }
        }

        private void HandlePricingTick(double inGameSeconds)
        {
            PricingEngine.StepPricingTick(inGameSeconds);
            EvaluateActiveStopLosses();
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

        private static Dictionary<int, List<int>> CloneUsedOutingPhotos(Dictionary<int, List<int>> source)
        {
            var copy = new Dictionary<int, List<int>>();
            if (source == null) return copy;
            foreach (var kv in source)
            {
                copy[kv.Key] = kv.Value != null ? new List<int>(kv.Value) : new List<int>();
            }
            return copy;
        }

        private static WifeTipSaveDto ToWifeTipSaveDto(WifeTipSchedulerSnapshot snap)
        {
            if (snap == null) return new WifeTipSaveDto();
            return new WifeTipSaveDto
            {
                OnboardingTipTriggered = snap.OnboardingTipTriggered,
                OnboardingScheduledTradingDay = snap.OnboardingScheduledTradingDay,
                TradingDaysElapsed = snap.TradingDaysElapsed,
                CooldownTradingDaysRemaining = snap.CooldownTradingDaysRemaining,
                TipRngState = snap.TipRngState ?? "0",
                ActiveTip = snap.ScheduledTipToday == null
                    ? null
                    : new ActiveSpikeAndFadeTipSaveDto
                    {
                        CompanyId = snap.ScheduledTipToday.CompanyId,
                        CompanyName = snap.ScheduledTipToday.CompanyName,
                        Ticker = snap.ScheduledTipToday.Ticker,
                        TriggerSeconds = snap.ScheduledTipToday.TriggerSeconds,
                        HasTriggered = snap.ScheduledTipToday.HasTriggered,
                        EntryPrice = snap.ScheduledTipToday.EntryPrice,
                        TargetGainUsd = snap.ScheduledTipToday.TargetGainUsd,
                        ClimbDurationSeconds = snap.ScheduledTipToday.ClimbDurationSeconds,
                        PeakHoldSeconds = snap.ScheduledTipToday.PeakHoldSeconds,
                        FadeDurationSeconds = snap.ScheduledTipToday.FadeDurationSeconds,
                        SpokenMessage = snap.ScheduledTipToday.SpokenMessage
                    }
            };
        }

        private static WifeTipSchedulerSnapshot FromWifeTipSaveDto(WifeTipSaveDto dto)
        {
            if (dto == null) return null;
            return new WifeTipSchedulerSnapshot
            {
                OnboardingTipTriggered = dto.OnboardingTipTriggered,
                OnboardingScheduledTradingDay = dto.OnboardingScheduledTradingDay,
                TradingDaysElapsed = dto.TradingDaysElapsed,
                CooldownTradingDaysRemaining = dto.CooldownTradingDaysRemaining,
                TipRngState = dto.TipRngState ?? "0",
                ScheduledTipToday = dto.ActiveTip == null
                    ? null
                    : new ActiveSpikeAndFadeTip
                    {
                        CompanyId = dto.ActiveTip.CompanyId ?? string.Empty,
                        CompanyName = dto.ActiveTip.CompanyName ?? string.Empty,
                        Ticker = dto.ActiveTip.Ticker ?? string.Empty,
                        TriggerSeconds = dto.ActiveTip.TriggerSeconds,
                        HasTriggered = dto.ActiveTip.HasTriggered,
                        EntryPrice = dto.ActiveTip.EntryPrice,
                        TargetGainUsd = dto.ActiveTip.TargetGainUsd,
                        ClimbDurationSeconds = dto.ActiveTip.ClimbDurationSeconds,
                        PeakHoldSeconds = dto.ActiveTip.PeakHoldSeconds,
                        FadeDurationSeconds = dto.ActiveTip.FadeDurationSeconds,
                        SpokenMessage = dto.ActiveTip.SpokenMessage ?? string.Empty
                    }
            };
        }

        private static List<DynamicNewsSaveDto> ToDynamicSaveDtoList(List<NewsEntryData> entries)
        {
            var list = new List<DynamicNewsSaveDto>();
            if (entries == null) return list;
            for (int i = 0; i < entries.Count; i++)
            {
                DynamicNewsSaveDto dto = ToDynamicSaveDto(entries[i]);
                if (dto != null) list.Add(dto);
            }
            return list;
        }

        private static List<NewsEntryData> FromDynamicSaveDtoList(List<DynamicNewsSaveDto> dtos)
        {
            var list = new List<NewsEntryData>();
            if (dtos == null) return list;
            for (int i = 0; i < dtos.Count; i++)
            {
                NewsEntryData entry = FromDynamicSaveDto(dtos[i]);
                if (entry != null) list.Add(entry);
            }
            return list;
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
