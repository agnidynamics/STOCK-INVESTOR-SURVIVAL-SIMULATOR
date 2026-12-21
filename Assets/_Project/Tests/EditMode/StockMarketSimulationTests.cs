using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StockSim.Core.Clock;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Core.Persistence;
using StockSim.Core.Portfolio;
using StockSim.Data;
using UnityEditor;

namespace StockSim.Tests.EditMode
{
    public sealed class StockMarketSimulationTests
    {
        private const string CompanyAssetPath = "Assets/Data Sets/Companies/CompanyDatabase.asset";
        private const string NewsAssetPath = "Assets/Data Sets/News/NewsDatabase.asset";
        private const string BalanceAssetPath = "Assets/Data Sets/Other/MarketBalanceConfig.asset";

        private CompanyDatabase _companyDb;
        private NewsDatabase _newsDb;
        private MarketBalanceConfig _balanceConfig;

        [OneTimeSetUp]
        public void LoadAssets()
        {
            _companyDb = AssetDatabase.LoadAssetAtPath<CompanyDatabase>(CompanyAssetPath);
            _newsDb = AssetDatabase.LoadAssetAtPath<NewsDatabase>(NewsAssetPath);
            _balanceConfig = AssetDatabase.LoadAssetAtPath<MarketBalanceConfig>(BalanceAssetPath);

            Assert.IsNotNull(_companyDb, "CompanyDatabase.asset not found.");
            Assert.IsNotNull(_newsDb, "NewsDatabase.asset not found.");
            Assert.IsNotNull(_balanceConfig, "MarketBalanceConfig.asset not found.");
        }

        private MarketSimulationSession CreateSession(IRandomSource rng = null, DateTime? startDate = null, bool start = true)
        {
            return new MarketSimulationSession(
                _balanceConfig.ToCoreSettings(),
                _companyDb.ToCoreDefinitions(),
                _newsDb.ToCoreMorningEntries(),
                _newsDb.ToCoreBreakingEntries(),
                rng ?? new SeededRandomSource(20250602UL),
                startDate ?? new DateTime(2025, 6, 2),
                startInitialDay: start);
        }

        [Test]
        public void Simulate30PlusTradingDays_All50Companies_StableAndCrossesMonth2Day1()
        {
            // Starts Mon 2025-06-02; 45 calendar days crosses 2025-07-01 (Month 2 Day 1) with 33 trading days.
            var session = CreateSession(new SeededRandomSource(123456789UL), new DateTime(2025, 6, 2));
            session.Financials.AvailableCash = 50000.00d;

            var initialPrices = session.PricingEngine.Companies
                .ToDictionary(c => c.Definition.CompanyId, c => c.Definition.InitialSharePrice);

            double globalMinPrice = double.MaxValue;
            double globalMaxPrice = double.MinValue;
            int totalMorningNews = 0;
            int totalBreakingNews = 0;
            int tradingDaysCompleted = 0;
            int weekendDays = 0;
            double totalDividendsPaid = 0.0d;
            int breakingThisWeek = 0;
            int breakingToday = 0;
            bool boughtStarterPositions = false;
            DateTime lastDividendDate = DateTime.MinValue;

            session.OnMorningNewsPublished += _ => totalMorningNews++;
            session.OnBreakingNewsPublished += _ =>
            {
                totalBreakingNews++;
                breakingToday++;
                breakingThisWeek++;
                Assert.IsTrue(session.Clock.IsWeekday, "Breaking News fired on weekend!");
                Assert.GreaterOrEqual(session.Clock.InGameSeconds, GameClock.MarketOpenSeconds - 1e-6,
                    "Breaking News fired before 10:00 AM.");
                Assert.LessOrEqual(session.Clock.InGameSeconds, GameClock.BreakingWindowEndSeconds + 1e-6,
                    "Breaking News fired after 1:00 PM.");
                Assert.LessOrEqual(breakingToday, 1, "More than 1 Breaking News on same day.");
                Assert.LessOrEqual(breakingThisWeek, 3, "More than 3 Breaking News in same week.");
            };
            session.OnDividendsPaid += summary =>
            {
                lastDividendDate = summary.PaymentDate;
                totalDividendsPaid += summary.TotalPayoutUsd;
            };
            session.OnMarketClosed += () =>
            {
                tradingDaysCompleted++;
                foreach (CompanyRuntimeState c in session.PricingEngine.Companies)
                {
                    Assert.AreEqual(c.TargetPrice, c.CurrentPrice, 1e-9,
                        $"4 PM convergence failed for {c.Definition.CompanyId} on day {session.Clock.DayNumber}");
                    Assert.AreEqual(7, c.TodayHourlyPoints.Count,
                        $"Expected 7 hourly points for {c.Definition.CompanyId} on day {session.Clock.DayNumber}");
                    Assert.AreEqual(c.OpenPrice, c.TodayHourlyPoints[0].Price, 1e-9, "10 AM point must equal OpenPrice.");
                    Assert.AreEqual(c.TargetPrice, c.TodayHourlyPoints[6].Price, 1e-9, "4 PM point must equal TargetPrice.");
                }
            };
            session.OnDayRolledOver += (date, dayNum, isWeekday) =>
            {
                breakingToday = 0;
                if (date.DayOfWeek == DayOfWeek.Monday) breakingThisWeek = 0;
            };

            const int totalCalendarDays = 45;
            totalMorningNews = 1; // Day 1 morning fired inside Start()

            for (int day = 0; day < totalCalendarDays; day++)
            {
                if (session.Clock.IsWeekday)
                {
                    Assert.IsTrue(session.SkipToMarketOpen(), "SkipToMarketOpen failed on weekday.");

                    if (!boughtStarterPositions)
                    {
                        CompanyRuntimeState safe = session.PricingEngine.Companies.First(c => c.Definition.RiskTier == RiskTier.Safe);
                        CompanyRuntimeState steady = session.PricingEngine.Companies.First(c => c.Definition.RiskTier == RiskTier.Steady);
                        CompanyRuntimeState risky = session.PricingEngine.Companies.First(c => c.Definition.RiskTier == RiskTier.Risky);

                        Assert.IsTrue(session.BuyShares(safe.Definition.CompanyId, 20).Success);
                        Assert.IsTrue(session.BuyShares(steady.Definition.CompanyId, 10).Success);
                        Assert.IsTrue(session.BuyShares(risky.Definition.CompanyId, 10).Success);
                        boughtStarterPositions = true;
                    }

                    // Advance through the 6-hour trading session in 1-second real-time steps at 1x speed
                    while (session.Clock.IsMarketOpen)
                    {
                        session.AdvanceRealTime(1.0d);
                        foreach (CompanyRuntimeState c in session.PricingEngine.Companies)
                        {
                            Assert.GreaterOrEqual(c.CurrentPrice, 1.00d,
                                $"Price fell below $1.00 for {c.Definition.CompanyId}");
                            if (c.CurrentPrice < globalMinPrice) globalMinPrice = c.CurrentPrice;
                            if (c.CurrentPrice > globalMaxPrice) globalMaxPrice = c.CurrentPrice;
                        }
                    }
                }
                else
                {
                    weekendDays++;
                    var snapPrices = session.PricingEngine.Companies.Select(c => c.CurrentPrice).ToArray();
                    double prevProb = session.NewsScheduler.CurrentBreakingNewsProbability;
                    session.AdvanceRealTime(10.0d);
                    for (int i = 0; i < session.PricingEngine.Companies.Count; i++)
                    {
                        Assert.AreEqual(snapPrices[i], session.PricingEngine.Companies[i].CurrentPrice, 1e-9,
                            "Prices must not move on weekends.");
                    }
                    Assert.AreEqual(prevProb, session.NewsScheduler.CurrentBreakingNewsProbability, 1e-9,
                        "Breaking probability must not change on weekends.");
                }

                Assert.IsTrue(session.PassTimeWithFamily(), "PassTimeWithFamily failed.");
            }

            Assert.GreaterOrEqual(tradingDaysCompleted, 30);
            Assert.AreEqual(new DateTime(2025, 7, 1), lastDividendDate, "Month 2 Day 1 dividend did not fire.");
            Assert.Greater(totalDividendsPaid, 0.0d, "Safe holding dividend payout should be > $0.");

            double minDriftPct = double.MaxValue;
            double maxDriftPct = double.MinValue;
            string minDriftTicker = "";
            string maxDriftTicker = "";

            foreach (CompanyRuntimeState c in session.PricingEngine.Companies)
            {
                double startPrice = initialPrices[c.Definition.CompanyId];
                double driftPct = ((c.CurrentPrice - startPrice) / startPrice) * 100.0d;
                if (driftPct < minDriftPct) { minDriftPct = driftPct; minDriftTicker = c.Definition.Ticker; }
                if (driftPct > maxDriftPct) { maxDriftPct = driftPct; maxDriftTicker = c.Definition.Ticker; }
                Assert.AreEqual(tradingDaysCompleted, c.DailyClosingHistory.Count);
            }

            TestContext.Out.WriteLine(
                $"[30-Day Summary] TradingDays={tradingDaysCompleted}, Weekends={weekendDays}, " +
                $"MorningNews={totalMorningNews}, BreakingNews={totalBreakingNews}, DividendsPaid=${totalDividendsPaid:F2}, " +
                $"MinPrice=${globalMinPrice:F2}, MaxPrice=${globalMaxPrice:F2}, " +
                $"MinDrift={minDriftPct:F2}% ({minDriftTicker}), MaxDrift={maxDriftPct:F2}% ({maxDriftTicker})");
        }

        [Test]
        public void IntradayConvergence_ExactTargetAt4PM_Across1x2x4xSpeeds()
        {
            double[] speeds = { 1.0d, 2.0d, 4.0d };
            foreach (double speed in speeds)
            {
                var session = CreateSession(new SeededRandomSource(99887766UL));
                session.Clock.SetSpeedMultiplier(speed);
                Assert.IsTrue(session.SkipToMarketOpen());

                double delta = speed == 4.0d ? 0.5d : (speed == 2.0d ? 0.25d : 0.1d);
                int steps = 0;
                while (session.Clock.IsMarketOpen && steps++ < 50000)
                {
                    session.AdvanceRealTime(delta);
                }

                Assert.IsTrue(session.Clock.MarketClosedToday, $"Market did not close at speed {speed}x.");
                foreach (CompanyRuntimeState c in session.PricingEngine.Companies)
                {
                    Assert.AreEqual(c.TargetPrice, c.CurrentPrice, 1e-9,
                        $"Mismatch at 4 PM for {c.Definition.CompanyId} at {speed}x");
                    Assert.AreEqual(7, c.TodayHourlyPoints.Count,
                        $"Hourly point count mismatch for {c.Definition.CompanyId} at {speed}x");
                    Assert.AreEqual(c.OpenPrice, c.TodayHourlyPoints[0].Price, 1e-9);
                    Assert.AreEqual(c.TargetPrice, c.TodayHourlyPoints[6].Price, 1e-9);
                }
            }
        }

        [Test]
        public void PreMarketOpeningGaps_AndFadeChance_SectorCoherent()
        {
            var settings = _balanceConfig.ToCoreSettings();
            var companies = _companyDb.ToCoreDefinitions();
            var morningTechPos = new NewsEntryData(
                "T_POS",
                "Tech Rally",
                "Positive technology catalyst.",
                NewsType.Morning,
                new[] { MarketSector.Technology },
                null);

            // Case 1: NON-FADE (fadeRoll = 0.50 >= 0.20), baseMag = 0.025, gapRatio = 0.45
            var nonFadeRng = new SequenceRandomSource(
                doubles: new[] { 0.5d, 0.50d, 0.5d }, // NextRange(0.02,0.03)=0.025, fadeRoll=0.50, gapRatio=0.45
                fallbackDouble: 0.5d);
            var engine1 = new MarketPricingEngine(settings, nonFadeRng);
            engine1.Initialize(companies);
            var res1 = engine1.PrepareTradingDay(morningTechPos, promotePreviousClose: false);

            Assert.AreEqual(1, res1.SectorOutcomes.Count);
            Assert.IsFalse(res1.SectorOutcomes[0].IsFade);

            foreach (CompanyRuntimeState c in engine1.Companies)
            {
                if (c.Definition.Sector == MarketSector.Technology)
                {
                    RiskTierBalance tier = settings.GetTierBalance(c.Definition.RiskTier);
                    double expectedNet = MathUtil.Clamp(0.025d * tier.NewsMultiplier, -tier.MaxClamp, tier.MaxClamp);
                    double expectedTarget = MathUtil.EnforcePriceFloor(c.PreviousClose * (1.0d + expectedNet));
                    double expectedOpen = MathUtil.EnforcePriceFloor(c.PreviousClose * (1.0d + expectedNet * 0.45d));

                    Assert.IsTrue(c.AffectedByMorningNews);
                    Assert.IsFalse(c.MorningFadeOccurred);
                    Assert.AreEqual(expectedTarget, c.TargetPrice, 1e-9);
                    Assert.AreEqual(expectedOpen, c.OpenPrice, 1e-9);

                    double gapRatio = (c.OpenPrice - c.PreviousClose) / (c.TargetPrice - c.PreviousClose);
                    Assert.GreaterOrEqual(gapRatio, 0.34d);
                    Assert.LessOrEqual(gapRatio, 0.56d);
                }
                else
                {
                    Assert.IsFalse(c.AffectedByMorningNews);
                    Assert.AreEqual(c.PreviousClose, c.OpenPrice, 1e-9, "Unaffected sector must not have an opening gap.");
                }
            }

            // Case 2: FADE (fadeRoll = 0.10 < 0.20), baseMag = 0.030
            var fadeRng = new SequenceRandomSource(
                doubles: new[] { 1.0d, 0.10d, 0.5d }, // baseMag=0.03, fadeRoll=0.10 (fade!), gapRatio unused on fade
                fallbackDouble: 0.5d);
            var engine2 = new MarketPricingEngine(settings, fadeRng);
            engine2.Initialize(companies);
            var res2 = engine2.PrepareTradingDay(morningTechPos, promotePreviousClose: false);
            Assert.IsTrue(res2.SectorOutcomes[0].IsFade);

            foreach (CompanyRuntimeState c in engine2.Companies.Where(x => x.Definition.Sector == MarketSector.Technology))
            {
                RiskTierBalance tier = settings.GetTierBalance(c.Definition.RiskTier);
                double rawImpact = 0.030d * tier.NewsMultiplier;
                double expectedOpen = MathUtil.EnforcePriceFloor(c.PreviousClose * (1.0d + rawImpact * 0.30d));
                double expectedTarget = MathUtil.EnforcePriceFloor(c.PreviousClose * (1.0d - rawImpact * 0.50d));

                Assert.IsTrue(c.MorningFadeOccurred);
                Assert.Greater(c.OpenPrice, c.PreviousClose, "Faded positive news must open higher.");
                Assert.Less(c.TargetPrice, c.PreviousClose, "Faded positive news must close lower.");
                Assert.AreEqual(expectedOpen, c.OpenPrice, 1e-9);
                Assert.AreEqual(expectedTarget, c.TargetPrice, 1e-9);
            }

            // Case 3: Statistical fade frequency over 1,000 trials (~20%)
            var statEngine = new MarketPricingEngine(settings, new SeededRandomSource(424242UL));
            statEngine.Initialize(companies);
            int fades = 0;
            const int trials = 1000;
            for (int i = 0; i < trials; i++)
            {
                if (statEngine.PrepareTradingDay(morningTechPos, promotePreviousClose: false).SectorOutcomes[0].IsFade)
                {
                    fades++;
                }
            }
            double fadeRate = (double)fades / trials;
            Assert.GreaterOrEqual(fadeRate, 0.16d, $"Observed fade rate too low: {fadeRate:P2}");
            Assert.LessOrEqual(fadeRate, 0.24d, $"Observed fade rate too high: {fadeRate:P2}");
        }

        [Test]
        public void PriceFloor_ExtremeNegativeNews_NeverDropsBelowOneDollar()
        {
            var settings = _balanceConfig.ToCoreSettings();
            var pennyRisky = new List<CompanyDefinition>
            {
                new CompanyDefinition("PENNY_001", "MicroTest Corp", "MCTC", MarketSector.Technology, 50_000_000d, 1.05d, RiskTier.Risky, 0.0d, "Test.")
            };
            var negMorning = new NewsEntryData("NM", "Bad Morning", "Drop.", NewsType.Morning, null, new[] { MarketSector.Technology });
            var negBreaking = new NewsEntryData("NB", "Worse Breaking", "Drop more.", NewsType.Breaking, null, new[] { MarketSector.Technology });

            // Force max negative, no fade, max negative noise
            var rng = new SequenceRandomSource(new[] { 1.0d, 0.99d, 1.0d }, fallbackDouble: 0.0d);
            var engine = new MarketPricingEngine(settings, rng);
            engine.Initialize(pennyRisky);
            engine.PrepareTradingDay(negMorning, promotePreviousClose: false);
            Assert.GreaterOrEqual(engine.Companies[0].OpenPrice, 1.00d);
            Assert.GreaterOrEqual(engine.Companies[0].TargetPrice, 1.00d);

            engine.OnMarketOpen();
            engine.ApplyBreakingNews(negBreaking);
            Assert.GreaterOrEqual(engine.Companies[0].TargetPrice, 1.00d);

            for (double sec = GameClock.MarketOpenSeconds + 68.0d; sec < GameClock.MarketCloseSeconds; sec += 68.0d)
            {
                engine.StepPricingTick(sec);
                Assert.GreaterOrEqual(engine.Companies[0].CurrentPrice, 1.00d);
            }
            engine.OnMarketClose(1, "2025-06-02");
            Assert.GreaterOrEqual(engine.Companies[0].CurrentPrice, 1.00d);
        }

        [Test]
        public void BreakingNews_ProbabilityProgression_Caps_MondayAndWeekendRules()
        {
            var settings = _balanceConfig.ToCoreSettings();
            var morning = _newsDb.ToCoreMorningEntries();
            var breaking = _newsDb.ToCoreBreakingEntries();

            // Force rolls to fail until probability reaches 1.00 (roll=0.95 fails 0.30, 0.50, 0.70, 0.90; succeeds at 1.00)
            var rng = new SequenceRandomSource(fallbackDouble: 0.95d);
            var scheduler = new NewsScheduler(settings, rng, morning, breaking);

            // Mon: prob 0.30 -> fail -> 0.50
            scheduler.OnNewDay(new DateTime(2025, 6, 2), true);
            Assert.IsFalse(scheduler.HasScheduledBreakingToday);
            Assert.AreEqual(0.50d, scheduler.CurrentBreakingNewsProbability, 1e-9);

            // Tue: prob 0.50 -> fail -> 0.70
            scheduler.OnNewDay(new DateTime(2025, 6, 3), true);
            Assert.IsFalse(scheduler.HasScheduledBreakingToday);
            Assert.AreEqual(0.70d, scheduler.CurrentBreakingNewsProbability, 1e-9);

            // Wed: prob 0.70 -> fail -> 0.90
            scheduler.OnNewDay(new DateTime(2025, 6, 4), true);
            Assert.IsFalse(scheduler.HasScheduledBreakingToday);
            Assert.AreEqual(0.90d, scheduler.CurrentBreakingNewsProbability, 1e-9);

            // Thu: prob 0.90 -> fail -> 1.00
            scheduler.OnNewDay(new DateTime(2025, 6, 5), true);
            Assert.IsFalse(scheduler.HasScheduledBreakingToday);
            Assert.AreEqual(1.00d, scheduler.CurrentBreakingNewsProbability, 1e-9);

            // Fri: prob 1.00 -> MUST trigger (0.95 < 1.00), resets prob to 0.30, weeklyCount = 1
            scheduler.OnNewDay(new DateTime(2025, 6, 6), true);
            Assert.IsTrue(scheduler.HasScheduledBreakingToday);
            Assert.GreaterOrEqual(scheduler.ScheduledBreakingTriggerSeconds, GameClock.MarketOpenSeconds);
            Assert.LessOrEqual(scheduler.ScheduledBreakingTriggerSeconds, GameClock.BreakingWindowEndSeconds);
            Assert.AreEqual(0.30d, scheduler.CurrentBreakingNewsProbability, 1e-9);
            Assert.AreEqual(1, scheduler.BreakingNewsCountThisWeek);

            // Force progression to 0.70 before weekend and confirm weekend carries over unchanged
            var rng2 = new SequenceRandomSource(fallbackDouble: 0.95d);
            var sch2 = new NewsScheduler(settings, rng2, morning, breaking);
            sch2.OnNewDay(new DateTime(2025, 6, 5), true); // Thu: 0.30 -> 0.50
            sch2.OnNewDay(new DateTime(2025, 6, 6), true); // Fri: 0.50 -> 0.70
            Assert.AreEqual(0.70d, sch2.CurrentBreakingNewsProbability, 1e-9);

            sch2.OnNewDay(new DateTime(2025, 6, 7), false); // Sat
            sch2.OnNewDay(new DateTime(2025, 6, 8), false); // Sun
            Assert.AreEqual(0.70d, sch2.CurrentBreakingNewsProbability, 1e-9, "Weekend must preserve probability.");

            // Monday resets weekly count to 0 but does NOT reset probability!
            // With roll=0.60 (< 0.70), it triggers on Monday using the carried-over 0.70 probability.
            rng2.FallbackDouble = 0.60d;
            sch2.OnNewDay(new DateTime(2025, 6, 9), true);
            Assert.IsTrue(sch2.HasScheduledBreakingToday, "Monday must keep carried-over 0.70 probability.");
            Assert.AreEqual(1, sch2.BreakingNewsCountThisWeek);
            Assert.AreEqual(0.30d, sch2.CurrentBreakingNewsProbability, 1e-9);

            // Test 3/week cap: Tue & Wed trigger (total 3), Thu & Fri cannot trigger even with roll=0.0
            rng2.FallbackDouble = 0.0d;
            sch2.OnNewDay(new DateTime(2025, 6, 10), true); // Tue -> count 2
            Assert.IsTrue(sch2.HasScheduledBreakingToday);
            sch2.OnNewDay(new DateTime(2025, 6, 11), true); // Wed -> count 3
            Assert.IsTrue(sch2.HasScheduledBreakingToday);
            sch2.OnNewDay(new DateTime(2025, 6, 12), true); // Thu -> capped!
            Assert.IsFalse(sch2.HasScheduledBreakingToday);
            sch2.OnNewDay(new DateTime(2025, 6, 13), true); // Fri -> capped!
            Assert.IsFalse(sch2.HasScheduledBreakingToday);
            Assert.AreEqual(3, sch2.BreakingNewsCountThisWeek);

            // Next Monday resets weekly count back to 0 so breaking news can trigger again
            sch2.OnNewDay(new DateTime(2025, 6, 16), true);
            Assert.IsTrue(sch2.HasScheduledBreakingToday);
            Assert.AreEqual(1, sch2.BreakingNewsCountThisWeek);

            // Verify mid-day Breaking News ONLY updates affected sectors
            var engine = new MarketPricingEngine(settings, new SeededRandomSource(555UL));
            engine.Initialize(_companyDb.ToCoreDefinitions());
            engine.PrepareTradingDay(null, promotePreviousClose: false);
            var targetBefore = engine.Companies.ToDictionary(c => c.Definition.CompanyId, c => c.TargetPrice);

            var breakingEnergy = new NewsEntryData("BE", "Energy Spike", "Oil up.", NewsType.Breaking, new[] { MarketSector.Energy }, null);
            engine.ApplyBreakingNews(breakingEnergy);

            foreach (CompanyRuntimeState c in engine.Companies)
            {
                if (c.Definition.Sector != MarketSector.Energy)
                {
                    Assert.AreEqual(targetBefore[c.Definition.CompanyId], c.TargetPrice, 1e-9,
                        $"Unaffected company {c.Definition.CompanyId} target changed on breaking news!");
                }
            }
        }

        [Test]
        public void Portfolio_WeightedAverageCostBasis_PartialSell_AndMarketHourGuards()
        {
            var portfolio = new PortfolioService();
            var companies = _companyDb.ToCoreDefinitions().Select(d => new CompanyRuntimeState(d))
                .ToDictionary(c => c.Definition.CompanyId, c => c);

            double cash = 10000.00d;
            // Market closed guards
            Assert.IsFalse(portfolio.TryBuy("TECH_001", 5, 100.00d, isMarketOpen: false, ref cash, companies).Success);
            Assert.IsFalse(portfolio.TrySell("TECH_001", 1, 100.00d, isMarketOpen: false, ref cash).Success);

            // Insufficient cash guard
            Assert.IsFalse(portfolio.TryBuy("TECH_001", 200, 100.00d, isMarketOpen: true, ref cash, companies).Success);

            // Buy 10 shares @ $100.00 => cost $1000.00, avg $100.00, cash $9000.00
            Assert.IsTrue(portfolio.TryBuy("TECH_001", 10, 100.00d, true, ref cash, companies).Success);
            Assert.AreEqual(9000.00d, cash, 1e-9);

            // Buy 10 shares @ $130.00 => total cost $2300.00, 20 shares, avg $115.00, cash $7700.00
            Assert.IsTrue(portfolio.TryBuy("TECH_001", 10, 130.00d, true, ref cash, companies).Success);
            Assert.AreEqual(7700.00d, cash, 1e-9);
            HoldingState h = portfolio.GetHolding("TECH_001");
            Assert.AreEqual(20, h.SharesOwned);
            Assert.AreEqual(115.00d, h.AveragePurchasePrice, 1e-9);
            Assert.AreEqual(2300.00d, h.RemainingCostBasis, 1e-9);

            // Sell > owned guard
            Assert.IsFalse(portfolio.TrySell("TECH_001", 21, 140.00d, true, ref cash).Success);

            // Partial sell 5 shares @ $140.00 => proceeds $700.00, avg UNCHANGED at $115.00, remaining basis $1725.00
            Assert.IsTrue(portfolio.TrySell("TECH_001", 5, 140.00d, true, ref cash).Success);
            Assert.AreEqual(8400.00d, cash, 1e-9);
            Assert.AreEqual(15, h.SharesOwned);
            Assert.AreEqual(115.00d, h.AveragePurchasePrice, 1e-9);
            Assert.AreEqual(1725.00d, h.RemainingCostBasis, 1e-9);

            // Second holding to verify A-Z sorting by CompanyName
            Assert.IsTrue(portfolio.TryBuy("AUTO_001", 2, 50.00d, true, ref cash, companies).Success);
            var valuations = portfolio.GetValuationsSortedByCompanyName(companies);
            Assert.AreEqual(2, valuations.Count);
            Assert.LessOrEqual(string.Compare(valuations[0].CompanyName, valuations[1].CompanyName, StringComparison.OrdinalIgnoreCase), 0);

            // Full sell removes holding (cash: 8400 - 100 for AUTO_001 + 1800 for TECH_001 = 10100.00)
            Assert.IsTrue(portfolio.TrySell("TECH_001", 15, 120.00d, true, ref cash).Success);
            Assert.IsNull(portfolio.GetHolding("TECH_001"));
            Assert.AreEqual(10100.00d, cash, 1e-9);
        }

        [Test]
        public void MonthlyDividends_FirstOfMonth_PaysSafeHoldingsOnly()
        {
            var companies = _companyDb.ToCoreDefinitions().Select(d => new CompanyRuntimeState(d))
                .ToDictionary(c => c.Definition.CompanyId, c => c);

            CompanyRuntimeState safe = companies.Values.First(c => c.Definition.RiskTier == RiskTier.Safe);
            CompanyRuntimeState steady = companies.Values.First(c => c.Definition.RiskTier == RiskTier.Steady);
            CompanyRuntimeState risky = companies.Values.First(c => c.Definition.RiskTier == RiskTier.Risky);

            var holdings = new List<HoldingState>
            {
                new HoldingState(safe.Definition.CompanyId, 50, safe.CurrentPrice, safe.CurrentPrice * 50),
                new HoldingState(steady.Definition.CompanyId, 50, steady.CurrentPrice, steady.CurrentPrice * 50),
                new HoldingState(risky.Definition.CompanyId, 50, risky.CurrentPrice, risky.CurrentPrice * 50)
            };

            double expectedPayout = MathUtil.Round2(50 * safe.Definition.MonthlyDividendPerShare);
            double cash = 1000.00d;
            var svc = new DividendService();
            var summary = svc.ProcessMonthlyDividends(new DateTime(2025, 7, 1), holdings, companies, ref cash);

            Assert.AreEqual(1, summary.Lines.Count, "Only Safe holdings should pay dividends.");
            Assert.AreEqual(safe.Definition.CompanyId, summary.Lines[0].CompanyId);
            Assert.AreEqual(expectedPayout, summary.TotalPayoutUsd, 1e-9);
            Assert.AreEqual(MathUtil.Round2(1000.00d + expectedPayout), cash, 1e-9);
        }

        [Test]
        public void MidDayJsonSaveLoad_RestoresExactStateWithoutRerolls_AndIncludesHouseholdFields()
        {
            // Find a seed where Day 1 has a scheduled Breaking News after 11:30 AM (41400s)
            MarketSimulationSession original = null;
            for (ulong seed = 1UL; seed <= 50UL; seed++)
            {
                var candidate = CreateSession(new SeededRandomSource(seed), new DateTime(2025, 6, 2));
                if (candidate.NewsScheduler.HasScheduledBreakingToday
                    && candidate.NewsScheduler.ScheduledBreakingTriggerSeconds > 41400.0d)
                {
                    original = candidate;
                    break;
                }
            }
            Assert.IsNotNull(original, "Could not find a seed with Breaking News scheduled after 11:30 AM.");

            original.Financials.AvailableCash = 25000.00d;
            original.Financials.OutstandingLoan = 8400.50d;
            original.Financials.MissedEmiCount = 1;
            original.Financials.MissedBillCount = 2;
            original.FamilyMood.Father = 60;
            original.FamilyMood.Wife = 72;
            original.FamilyMood.Daughter = 88;

            Assert.IsTrue(original.SkipToMarketOpen());
            Assert.IsTrue(original.BuyShares("TECH_001", 10).Success);

            original.Clock.SetSpeedMultiplier(4.0d);
            // Advance ~75 in-game minutes (10:00 -> ~11:15 AM) while breaking news is still pending
            while (original.Clock.InGameSeconds < 40500.0d)
            {
                original.AdvanceRealTime(0.5d);
            }

            Assert.IsTrue(original.NewsScheduler.HasScheduledBreakingToday);
            Assert.IsFalse(original.NewsScheduler.BreakingTriggeredToday);

            string pendingIdBefore = original.NewsScheduler.ScheduledBreakingNewsId;
            double pendingTimeBefore = original.NewsScheduler.ScheduledBreakingTriggerSeconds;
            string json = original.ExportSaveJson(prettyPrint: true);

            // Verify future-proof household schema keys exist in JSON
            StringAssert.Contains("\"availableCash\"", json);
            StringAssert.Contains("\"outstandingLoan\"", json);
            StringAssert.Contains("\"missedEmiCount\"", json);
            StringAssert.Contains("\"missedBillCount\"", json);
            StringAssert.Contains("\"familyMood\"", json);
            StringAssert.Contains("\"father\"", json);
            StringAssert.Contains("\"wife\"", json);
            StringAssert.Contains("\"daughter\"", json);

            // Load into a brand-new session
            var loaded = CreateSession(new SeededRandomSource(999UL), new DateTime(2025, 1, 1), start: false);
            loaded.LoadFromSaveJson(json);

            Assert.AreEqual(1.0d, loaded.Clock.SpeedMultiplier, 1e-9, "SpeedMultiplier must reset to 1x on load.");
            Assert.AreEqual(original.Clock.InGameSeconds, loaded.Clock.InGameSeconds, 1e-9);
            Assert.AreEqual(original.Clock.CurrentDate, loaded.Clock.CurrentDate);
            Assert.AreEqual(original.Financials.AvailableCash, loaded.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(original.Financials.OutstandingLoan, loaded.Financials.OutstandingLoan, 1e-9);
            Assert.AreEqual(1, loaded.Financials.MissedEmiCount);
            Assert.AreEqual(2, loaded.Financials.MissedBillCount);
            Assert.AreEqual(60, loaded.FamilyMood.Father);
            Assert.AreEqual(72, loaded.FamilyMood.Wife);
            Assert.AreEqual(88, loaded.FamilyMood.Daughter);
            Assert.AreEqual(pendingIdBefore, loaded.NewsScheduler.ScheduledBreakingNewsId);
            Assert.AreEqual(pendingTimeBefore, loaded.NewsScheduler.ScheduledBreakingTriggerSeconds, 1e-9);
            Assert.AreEqual(10, loaded.Portfolio.GetHolding("TECH_001").SharesOwned);

            for (int i = 0; i < original.PricingEngine.Companies.Count; i++)
            {
                CompanyRuntimeState a = original.PricingEngine.Companies[i];
                CompanyRuntimeState b = loaded.PricingEngine.Companies[i];
                Assert.AreEqual(a.OpenPrice, b.OpenPrice, 1e-9);
                Assert.AreEqual(a.CurrentPrice, b.CurrentPrice, 1e-9);
                Assert.AreEqual(a.TargetPrice, b.TargetPrice, 1e-9);
                Assert.AreEqual(a.TodayHourlyPoints.Count, b.TodayHourlyPoints.Count);
            }

            // Continue BOTH sessions at 1x through pending Breaking News and 4:00 PM Close
            original.Clock.SetSpeedMultiplier(1.0d);
            string origFiredBreaking = null;
            string loadFiredBreaking = null;
            original.OnBreakingNewsPublished += res => origFiredBreaking = res.Entry.NewsId;
            loaded.OnBreakingNewsPublished += res => loadFiredBreaking = res.Entry.NewsId;

            while (original.Clock.IsMarketOpen) original.AdvanceRealTime(1.0d);
            while (loaded.Clock.IsMarketOpen) loaded.AdvanceRealTime(1.0d);

            Assert.AreEqual(pendingIdBefore, origFiredBreaking);
            Assert.AreEqual(pendingIdBefore, loadFiredBreaking, "Loaded session must fire exact pending breaking news without reroll.");

            for (int i = 0; i < original.PricingEngine.Companies.Count; i++)
            {
                Assert.AreEqual(
                    original.PricingEngine.Companies[i].CurrentPrice,
                    loaded.PricingEngine.Companies[i].CurrentPrice,
                    1e-9,
                    $"Divergent 4 PM close after mid-day load for {original.PricingEngine.Companies[i].Definition.CompanyId}");
            }
        }

        [Test]
        public void SourceScriptableObjects_UnmutatedAfterSimulation()
        {
            int companyCountBefore = _companyDb.Companies.Count;
            double firstPriceBefore = _companyDb.Companies[0].InitialSharePrice;
            int morningCountBefore = _newsDb.MorningNews.Count;
            int breakingCountBefore = _newsDb.BreakingNews.Count;
            string firstHeadlineBefore = _newsDb.MorningNews[0].Headline;

            var session = CreateSession(new SeededRandomSource(777UL));
            for (int day = 0; day < 10; day++)
            {
                if (session.Clock.IsWeekday)
                {
                    session.SkipToMarketOpen();
                    while (session.Clock.IsMarketOpen) session.AdvanceRealTime(2.0d);
                }
                session.PassTimeWithFamily();
            }

            Assert.AreEqual(companyCountBefore, _companyDb.Companies.Count);
            Assert.AreEqual(firstPriceBefore, _companyDb.Companies[0].InitialSharePrice, 1e-9);
            Assert.AreEqual(morningCountBefore, _newsDb.MorningNews.Count);
            Assert.AreEqual(breakingCountBefore, _newsDb.BreakingNews.Count);
            Assert.AreEqual(firstHeadlineBefore, _newsDb.MorningNews[0].Headline);
        }

        [Test]
        public void MarketClose_FiresStrictlyOnceAt4PM_AndIsMarketOpenStaysFalseThrough11PM()
        {
            double[] speeds = { 1.0d, 4.0d };
            foreach (double speed in speeds)
            {
                var session = CreateSession(new SeededRandomSource(888UL), new DateTime(2025, 6, 2)); // Monday
                session.Clock.SetSpeedMultiplier(speed);

                int marketCloseCount = 0;
                session.OnMarketClosed += () => marketCloseCount++;

                // Pre-Market (6:00 AM -> 9:59 AM)
                Assert.IsFalse(session.Clock.IsMarketOpen);
                session.Clock.AdvanceInGameSeconds(GameClock.MarketOpenSeconds - 120.0d - session.Clock.InGameSeconds, allowAutoRollover: false);
                Assert.IsFalse(session.Clock.IsMarketOpen);
                Assert.AreEqual(0, marketCloseCount);

                // Jump to 3:58 PM during active market hours
                Assert.IsTrue(session.SkipToMarketOpen());
                Assert.IsTrue(session.Clock.IsMarketOpen);
                session.Clock.AdvanceInGameSeconds(57480.0d - session.Clock.InGameSeconds, allowAutoRollover: false); // 3:58 PM
                Assert.IsTrue(session.Clock.IsMarketOpen);

                // Step across 4:00 PM through 10:55 PM in small real-time ticks
                double realDelta = speed == 4.0d ? 0.25d : 0.5d;
                int guard = 0;
                while (session.Clock.DayNumber == 1 && session.Clock.InGameSeconds < GameClock.DayEndSeconds - 300.0d && guard++ < 5000)
                {
                    session.AdvanceRealTime(realDelta);
                    if (session.Clock.InGameSeconds >= GameClock.MarketCloseSeconds - 1e-7d)
                    {
                        Assert.IsFalse(session.Clock.IsMarketOpen,
                            $"IsMarketOpen became true after 4 PM at {session.Clock.InGameSeconds}s (speed {speed}x)");
                        Assert.IsTrue(session.Clock.MarketClosedToday);
                        Assert.AreEqual(1, marketCloseCount,
                            $"OnMarketClosed count={marketCloseCount} at {session.Clock.InGameSeconds}s (speed {speed}x)");
                    }
                }

                Assert.AreEqual(1, marketCloseCount, $"Expected strictly 1 OnMarketClosed at speed {speed}x");
            }
        }

        [Test]
        public void DecoupledClockProgression_OneMinuteStepsAnd1HzPricing_ConvergesExactlyAt4PM()
        {
            double[] speeds = { 1.0d, 4.0d };
            foreach (double speed in speeds)
            {
                var session = CreateSession(new SeededRandomSource(1234UL), new DateTime(2025, 6, 2)); // Monday
                session.Clock.SetSpeedMultiplier(speed);

                int closeCount = 0;
                int directClockPricingTicks = 0;
                session.OnMarketClosed += () => closeCount++;
                session.Clock.OnPricingTick += _ => directClockPricingTicks++;

                Assert.IsTrue(session.SkipToMarketOpen());
                Assert.IsTrue(session.Clock.IsMarketOpen);

                // Step clock 1 minute (60s) at a time while stepping pricing at ~1 real second intervals
                double stepInterval = (60.0d / session.Settings.BaseTimeScale) / speed;
                double pricingAccumulator = 0.0d;
                int safety = 0;
                while (!session.Clock.MarketClosedToday && safety++ < 1000)
                {
                    double beforeSec = session.Clock.InGameSeconds;
                    session.AdvanceClockBySeconds(60.0d, allowAutoRollover: true);
                    Assert.LessOrEqual(session.Clock.InGameSeconds - beforeSec, 60.0d + 1e-6d,
                        "Each clock tick must advance at most 1 minute (60s).");

                    pricingAccumulator += stepInterval;
                    if (pricingAccumulator >= 1.0d - 1e-9d)
                    {
                        pricingAccumulator -= 1.0d;
                        session.StepMarketPricingPulse();
                    }
                }

                Assert.AreEqual(0, directClockPricingTicks, "Decoupled AdvanceClockBySeconds must never fire Clock.OnPricingTick.");
                Assert.IsTrue(session.Clock.MarketClosedToday);
                Assert.AreEqual(1, closeCount);
                Assert.IsFalse(session.Clock.IsMarketOpen);
                foreach (CompanyRuntimeState company in session.PricingEngine.Companies)
                {
                    Assert.AreEqual(company.TargetPrice, company.CurrentPrice, 1e-6d,
                        $"Company {company.Definition.CompanyId} failed to converge cleanly to TargetPrice at 4 PM under speed {speed}x.");
                }
            }
        }

        private sealed class SequenceRandomSource : IRandomSource
        {
            private readonly Queue<double> _doubles;
            public double FallbackDouble { get; set; }

            public SequenceRandomSource(IEnumerable<double> doubles = null, double fallbackDouble = 0.5d)
            {
                _doubles = new Queue<double>(doubles ?? Array.Empty<double>());
                FallbackDouble = fallbackDouble;
            }

            public double NextDouble()
            {
                return _doubles.Count > 0 ? _doubles.Dequeue() : FallbackDouble;
            }

            public double NextRange(double minInclusive, double maxInclusive)
            {
                return minInclusive + NextDouble() * (maxInclusive - minInclusive);
            }

            public int NextInt(int minInclusive, int maxExclusive)
            {
                return minInclusive;
            }
        }
    }
}
