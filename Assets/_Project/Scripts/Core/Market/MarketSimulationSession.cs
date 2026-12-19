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

        public GameClock Clock { get; }
        public NewsScheduler NewsScheduler { get; }
        public MarketPricingEngine PricingEngine { get; }
        public PortfolioService Portfolio { get; }
        public DividendService DividendService { get; }
        public HouseholdFinancialState Financials { get; }
        public FamilyMoodState FamilyMood { get; }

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
            bool startInitialDay = true)
        {
            _settings = settings ?? MarketBalanceSettings.CreateDefault();
            _rng = rng ?? new SeededRandomSource();
            _seededRng = _rng as SeededRandomSource;

            Clock = new GameClock(_settings, startDate);
            NewsScheduler = new NewsScheduler(_settings, _rng, morningNews, breakingNews);
            PricingEngine = new MarketPricingEngine(_settings, _rng);
            PricingEngine.Initialize(companies);

            Portfolio = new PortfolioService();
            DividendService = new DividendService();
            Financials = new HouseholdFinancialState(_settings.StartingCash, _settings.StartingLoan, 0, 0);
            FamilyMood = new FamilyMoodState(_settings.StartingFamilyMood);

            SubscribeClockEvents();

            if (startInitialDay)
            {
                Start();
            }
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

        public bool SkipToMarketOpen()
        {
            return Clock.SkipToMarketOpen();
        }

        public bool PassTimeWithFamily()
        {
            return Clock.PassTimeWithFamily();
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
                SchemaVersion = 1,
                AvailableCash = Financials.AvailableCash,
                OutstandingLoan = Financials.OutstandingLoan,
                MissedEmiCount = Financials.MissedEmiCount,
                MissedBillCount = Financials.MissedBillCount,
                FamilyMood = new FamilyMoodDto
                {
                    Father = FamilyMood.Father,
                    Wife = FamilyMood.Wife,
                    Daughter = FamilyMood.Daughter
                },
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
                    CurrentBreakingNewsProbability = newsSnap.CurrentBreakingNewsProbability,
                    BreakingNewsCountThisWeek = newsSnap.BreakingNewsCountThisWeek,
                    CurrentMorningNewsId = newsSnap.CurrentMorningNewsId,
                    HasScheduledBreakingToday = newsSnap.HasScheduledBreakingToday,
                    ScheduledBreakingNewsId = newsSnap.ScheduledBreakingNewsId,
                    ScheduledBreakingTriggerSeconds = newsSnap.ScheduledBreakingTriggerSeconds,
                    BreakingTriggeredToday = newsSnap.BreakingTriggeredToday,
                    TodayDisplayedNewsIds = newsSnap.TodayDisplayedNewsIds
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
                    AccumulatedNewsTargetImpact = c.AccumulatedNewsTargetImpact
                };

                for (int j = 0; j < c.TodayHourlyPoints.Count; j++)
                {
                    cDto.TodayHourlyPoints.Add(new HourlyPointSaveDto
                    {
                        Hour = c.TodayHourlyPoints[j].Hour,
                        Price = c.TodayHourlyPoints[j].Price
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
            Financials.MissedEmiCount = dto.MissedEmiCount;
            Financials.MissedBillCount = dto.MissedBillCount;

            if (dto.FamilyMood != null)
            {
                FamilyMood.Father = dto.FamilyMood.Father;
                FamilyMood.Wife = dto.FamilyMood.Wife;
                FamilyMood.Daughter = dto.FamilyMood.Daughter;
            }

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
                CurrentBreakingNewsProbability = dto.News.CurrentBreakingNewsProbability,
                BreakingNewsCountThisWeek = dto.News.BreakingNewsCountThisWeek,
                CurrentMorningNewsId = dto.News.CurrentMorningNewsId,
                HasScheduledBreakingToday = dto.News.HasScheduledBreakingToday,
                ScheduledBreakingNewsId = dto.News.ScheduledBreakingNewsId,
                ScheduledBreakingTriggerSeconds = dto.News.ScheduledBreakingTriggerSeconds,
                BreakingTriggeredToday = dto.News.BreakingTriggeredToday,
                TodayDisplayedNewsIds = dto.News.TodayDisplayedNewsIds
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
            OnDividendsPaid?.Invoke(summary);
        }

        private void HandleDayStarted(DateTime date, int dayNumber, bool isWeekday)
        {
            if (isWeekday)
            {
                NewsEntryData morning = NewsScheduler.OnNewDay(date, true);
                bool promotePreviousClose = dayNumber > 1;
                NewsApplicationResult result = PricingEngine.PrepareTradingDay(morning, promotePreviousClose);
                OnMorningNewsPublished?.Invoke(result);
            }
            else
            {
                NewsScheduler.OnNewDay(date, false);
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
    }
}
