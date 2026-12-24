using System;
using System.Collections.Generic;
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
    public sealed class Sprint3C1Tests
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

            Assert.IsNotNull(_companyDb);
            Assert.IsNotNull(_newsDb);
            Assert.IsNotNull(_balanceConfig);
        }

        private MarketSimulationSession CreateSession(ulong seed = 404UL, DateTime? startDate = null)
        {
            return new MarketSimulationSession(
                _balanceConfig.ToCoreSettings(),
                _companyDb.ToCoreDefinitions(),
                _newsDb.ToCoreMorningEntries(),
                _newsDb.ToCoreBreakingEntries(),
                new SeededRandomSource(seed),
                startDate ?? new DateTime(2025, 6, 2), // Monday
                startInitialDay: true,
                shopCatalog: null,
                catalystTemplates: _newsDb.ToCoreCatalystTemplates(),
                macroNews: _newsDb.ToCoreMacroEntries());
        }

        [Test]
        public void MultiHeadlineNews_FourTradingWeeks_Has2To4Daily_AlwaysAtLeastOneSector_And1To2CompanyCatalystsPerWeek()
        {
            var settings = _balanceConfig.ToCoreSettings();
            var companies = _companyDb.ToCoreDefinitions();
            var morning = _newsDb.ToCoreMorningEntries();
            var breaking = _newsDb.ToCoreBreakingEntries();
            var catalysts = _newsDb.ToCoreCatalystTemplates();
            var macro = _newsDb.ToCoreMacroEntries();

            Assert.GreaterOrEqual(macro.Count, 12, "Expected 12-16 Macro Economy stories in NewsDatabase.asset.");

            // Test across 3 distinct seeds, 4 trading weeks (28 calendar days = 20 trading days) each
            ulong[] seeds = { 1001UL, 2025UL, 9001UL };
            foreach (ulong seed in seeds)
            {
                var scheduler = new NewsScheduler(settings, new SeededRandomSource(seed), morning, breaking, catalysts, companies, macro);
                var startDate = new DateTime(2025, 6, 2); // Monday
                int weeklyCompanyCount = 0;

                for (int d = 0; d < 28; d++)
                {
                    DateTime date = startDate.AddDays(d);
                    bool isWeekday = date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday;
                    if (date.DayOfWeek == DayOfWeek.Monday) weeklyCompanyCount = 0;

                    IReadOnlyList<NewsEntryData> items = scheduler.OnNewDayMulti(date, isWeekday, d + 1);
                    if (!isWeekday)
                    {
                        Assert.AreEqual(0, items.Count);
                        continue;
                    }

                    Assert.GreaterOrEqual(items.Count, 2, $"Seed {seed} Day {d + 1} ({date:yyyy-MM-dd}) had <2 morning items.");
                    Assert.LessOrEqual(items.Count, 4, $"Seed {seed} Day {d + 1} ({date:yyyy-MM-dd}) had >4 morning items.");

                    int sectorCount = 0;
                    for (int i = 0; i < items.Count; i++)
                    {
                        NewsEntryData entry = items[i];
                        Assert.IsFalse(entry.Headline.Contains("%"), $"Headline spoiler in {entry.NewsId}");
                        Assert.IsFalse(entry.Body.Contains("%"), $"Body spoiler in {entry.NewsId}");
                        if (entry.Tier == NewsTier.Sector) sectorCount++;
                        if (entry.Tier == NewsTier.Company) weeklyCompanyCount++;
                    }
                    Assert.GreaterOrEqual(sectorCount, 1, $"Seed {seed} Day {d + 1} must have >=1 Sector news story.");

                    // Count scheduled breaking catalyst toward weekly cap verification too
                    if (scheduler.HasScheduledBreakingToday)
                    {
                        NewsEntryData br = scheduler.GetEntryById(scheduler.ScheduledBreakingNewsId);
                        if (br != null && br.Tier == NewsTier.Company)
                        {
                            weeklyCompanyCount++;
                        }
                    }

                    if (date.DayOfWeek == DayOfWeek.Friday)
                    {
                        Assert.GreaterOrEqual(weeklyCompanyCount, 1, $"Seed {seed} Week ending {date:yyyy-MM-dd} had 0 company catalysts.");
                        Assert.LessOrEqual(weeklyCompanyCount, 2, $"Seed {seed} Week ending {date:yyyy-MM-dd} had {weeklyCompanyCount} company catalysts (>2).");
                    }
                }
            }
        }

        [Test]
        public void MacroPlusSector_StackingClampedByRiskTier_AndCompanyCatalystOverridesSectorClamp()
        {
            var settings = _balanceConfig.ToCoreSettings();
            var safeTech = new CompanyDefinition("S_TECH", "Safe Tech", "STCH", MarketSector.Technology, 12_000_000_000d, 100.00d, RiskTier.Safe, 0.50d, "Desc");
            var safeEnergy = new CompanyDefinition("S_ENRG", "Safe Energy", "SENR", MarketSector.Energy, 12_000_000_000d, 100.00d, RiskTier.Safe, 0.50d, "Desc");

            // Deterministic RNG returning 0.90 (never fades, near max magnitude)
            var rng = new FixedDoubleRng(0.90d);
            var engine = new MarketPricingEngine(settings, rng);
            engine.Initialize(new[] { safeTech, safeEnergy });

            var items = new List<NewsEntryData>
            {
                NewsEntryData.CreateMacro("MAC_1", "Strong GDP growth", "Broad boost.", isPositive: true),
                new NewsEntryData("SEC_1", "Tech surges", "Chip boom.", NewsType.Morning, new[] { MarketSector.Technology }, null),
                new NewsEntryData(
                    "CAT_1",
                    "US Govt awards $4.0B deal to Safe Energy (SENR)",
                    "Big contract.",
                    NewsType.Morning,
                    null,
                    null,
                    isCompanyCatalyst: true,
                    catalystType: CatalystType.GovtContract,
                    targetCompanyId: "S_ENRG",
                    targetCompanyName: "Safe Energy",
                    targetTicker: "SENR",
                    targetSector: MarketSector.Energy,
                    dealValueUsd: 4_000_000_000d,
                    isPositiveCatalyst: true,
                    isExtremeCatalyst: false)
            };

            engine.PrepareTradingDayMulti(items, promotePreviousClose: false);

            double safeClamp = settings.SafeTier.MaxClamp; // 0.04 (4%)
            double techPct = (engine.GetCompany("S_TECH").TargetPrice - 100.0d) / 100.0d;
            double enrgPct = (engine.GetCompany("S_ENRG").TargetPrice - 100.0d) / 100.0d;

            // Macro + Sector on Safe Tech must be strictly clamped at SafeTier.MaxClamp (4%)
            Assert.Greater(techPct, 0.0d);
            Assert.LessOrEqual(techPct, safeClamp + 1e-4d);

            // Company Catalyst on Safe Energy ($12B cap, $4B deal) overrides Safe 4% cap!
            Assert.IsTrue(engine.GetCompany("S_ENRG").HasCatalystOverrideToday);
            Assert.Greater(enrgPct, 0.11d, "Company catalyst must override Safe 4% RiskTier clamp.");
        }

        [Test]
        public void StopLoss_Validation_1HzTriggerAutoSellsAllShares_AndPartialSellRetainsStopLoss()
        {
            MarketSimulationSession session = CreateSession();
            Assert.IsTrue(session.SkipToMarketOpen());

            CompanyRuntimeState tech = session.PricingEngine.GetCompany("TECH_001");
            tech.CurrentPrice = 100.00d;
            session.Financials.AvailableCash = 5000.00d;

            // Invalid SL >= buy price must fail cleanly without mutating cash
            TradeResult badBuy = session.BuyShares("TECH_001", 5, optionalStopLossPrice: 100.00d);
            Assert.IsFalse(badBuy.Success);
            Assert.AreEqual(5000.00d, session.Financials.AvailableCash, 1e-6);

            TradeResult badLow = session.BuyShares("TECH_001", 5, optionalStopLossPrice: 0.50d);
            Assert.IsFalse(badLow.Success);

            // Valid Buy with optional Stop Loss at $90.00
            TradeResult buy = session.BuyShares("TECH_001", 10, optionalStopLossPrice: 90.00d);
            Assert.IsTrue(buy.Success);
            Assert.AreEqual(4000.00d, session.Financials.AvailableCash, 1e-6);
            Assert.AreEqual(90.00d, session.Portfolio.GetHolding("TECH_001").StopLossPrice, 1e-6);

            // Partial manual sell retains Stop Loss on remaining shares
            TradeResult partSell = session.SellShares("TECH_001", 4);
            Assert.IsTrue(partSell.Success);
            HoldingState afterPartial = session.Portfolio.GetHolding("TECH_001");
            Assert.AreEqual(6, afterPartial.SharesOwned);
            Assert.AreEqual(90.00d, afterPartial.StopLossPrice, 1e-6);

            // SetStopLoss rejects >= currentPrice
            StopLossResult badSl = session.SetStopLoss("TECH_001", 105.00d);
            Assert.IsFalse(badSl.Success);

            // Drop live price to $89.50 (<= $90.00) and run 1 Hz evaluation -> sells all 6 shares & fires event
            StopLossExecutionEvent fired = null;
            session.OnStopLossTriggered += evt => fired = evt;

            double cashBeforeTrigger = session.Financials.AvailableCash;
            tech.CurrentPrice = 89.50d;
            List<StopLossExecutionEvent> triggered = session.EvaluateActiveStopLosses();

            Assert.AreEqual(1, triggered.Count);
            Assert.IsNotNull(fired);
            Assert.AreEqual("TECH_001", fired.CompanyId);
            Assert.AreEqual(6, fired.SharesSold);
            Assert.AreEqual(89.50d, fired.ExecutionPrice, 1e-6);
            Assert.AreEqual(cashBeforeTrigger + 6 * 89.50d, session.Financials.AvailableCash, 1e-4);
            Assert.IsNull(session.Portfolio.GetHolding("TECH_001"));
        }

        [Test]
        public void DaysSurvived_IncrementsAcrossWeekdaysAndWeekends_AndSchemaV4RoundTripAndV3Fallback()
        {
            MarketSimulationSession session = CreateSession(555UL);
            Assert.AreEqual(1, session.Clock.DaysSurvived); // Mon Jun 2

            // Sleep across full week including Sat & Sun -> Mon Jun 9 is Day 8
            for (int i = 0; i < 7; i++) session.SleepToNextMorning();
            Assert.AreEqual(DayOfWeek.Monday, session.Clock.CurrentDate.DayOfWeek);
            Assert.AreEqual(8, session.Clock.DaysSurvived);

            Assert.IsTrue(session.SkipToMarketOpen());
            CompanyRuntimeState tech = session.PricingEngine.GetCompany("TECH_001");
            tech.CurrentPrice = 120.00d;
            Assert.IsTrue(session.BuyShares("TECH_001", 5, optionalStopLossPrice: 108.50d).Success);

            int expectedDays = session.Clock.DaysSurvived;
            int expectedWeeklyCatCount = session.NewsScheduler.WeeklyCompanyCatalystCount;
            int expectedWeeklyCatBudget = session.NewsScheduler.WeeklyCompanyCatalystBudget;
            int expectedMorningCount = session.NewsScheduler.CurrentMorningNewsIds.Count;

            string v4Json = session.ExportSaveJson(prettyPrint: true);
            SaveDataDto parsed = SaveLoadSerializer.Deserialize(v4Json);
            Assert.AreEqual(4, parsed.SchemaVersion);
            Assert.AreEqual(expectedDays, parsed.DaysSurvived);

            MarketSimulationSession reloaded = CreateSession(111UL);
            reloaded.LoadFromSaveJson(v4Json);
            Assert.AreEqual(expectedDays, reloaded.Clock.DaysSurvived);
            Assert.AreEqual(expectedWeeklyCatCount, reloaded.NewsScheduler.WeeklyCompanyCatalystCount);
            Assert.AreEqual(expectedWeeklyCatBudget, reloaded.NewsScheduler.WeeklyCompanyCatalystBudget);
            Assert.AreEqual(expectedMorningCount, reloaded.NewsScheduler.CurrentMorningNewsIds.Count);
            Assert.AreEqual(108.50d, reloaded.Portfolio.GetHolding("TECH_001").StopLossPrice, 1e-6);

            // Backward compatibility: Schema v3 JSON loads cleanly with StopLossPrice = 0 and safe defaults
            string v3Json = "{\"schemaVersion\":3,\"availableCash\":4500,\"outstandingLoan\":9500,\"rngState\":\"42\",\"clock\":{\"currentDateIso\":\"2025-06-04\",\"dayNumber\":3,\"inGameSeconds\":36000,\"speedMultiplier\":2,\"isPaused\":false,\"marketOpenedToday\":true,\"marketClosedToday\":false,\"nextPricingTickSeconds\":36068,\"lastRecordedHour\":10},\"news\":{\"currentMorningNewsId\":\"M01\"},\"companies\":[],\"holdings\":[{\"companyId\":\"TECH_001\",\"sharesOwned\":2,\"averagePurchasePrice\":100,\"remainingCostBasis\":200}]}";
            MarketSimulationSession fromV3 = CreateSession(222UL);
            fromV3.LoadFromSaveJson(v3Json);
            Assert.AreEqual(3, fromV3.Clock.DaysSurvived);
            Assert.AreEqual(1.0d, fromV3.Clock.SpeedMultiplier, 1e-6);
            Assert.AreEqual(0.0d, fromV3.Portfolio.GetHolding("TECH_001").StopLossPrice, 1e-6);
        }

        private sealed class FixedDoubleRng : IRandomSource
        {
            private readonly double _value;
            public FixedDoubleRng(double value) { _value = value; }
            public double NextDouble() => _value;
            public int NextInt(int minInclusive, int maxExclusive) => minInclusive;
            public double NextRange(double min, double max) => min + (max - min) * _value;
        }
    }
}
