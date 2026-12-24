using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using StockSim.Core.Clock;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Data;
using UnityEditor;

namespace StockSim.Tests.EditMode
{
    public sealed class Sprint3B1Tests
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

        [Test]
        public void MaterialityFormula_MatchesCalibrationTargets_AndNegativeAsymmetry()
        {
            var settings = _balanceConfig.ToCoreSettings();
            double deal = 4_000_000_000.0d;

            double move12B = CatalystCalculator.CalculateDay1TargetPercent(CatalystType.GovtContract, deal, 12_000_000_000d, true, false, 1.0d, settings);
            double move40B = CatalystCalculator.CalculateDay1TargetPercent(CatalystType.GovtContract, deal, 40_000_000_000d, true, false, 1.0d, settings);
            double move100B = CatalystCalculator.CalculateDay1TargetPercent(CatalystType.GovtContract, deal, 100_000_000_000d, true, false, 1.0d, settings);
            double move250B = CatalystCalculator.CalculateDay1TargetPercent(CatalystType.GovtContract, deal, 250_000_000_000d, true, false, 1.0d, settings);

            Assert.AreEqual(12.1d, Math.Round(move12B * 100.0d, 1), 0.15d);
            Assert.AreEqual(8.4d, Math.Round(move40B * 100.0d, 1), 0.15d);
            Assert.AreEqual(6.8d, Math.Round(move100B * 100.0d, 1), 0.15d);
            Assert.AreEqual(5.8d, Math.Round(move250B * 100.0d, 1), 0.15d);

            // 1.20x negative asymmetry (negative news hits 20% harder than positive equivalent)
            double posSmall = CatalystCalculator.CalculateDay1TargetPercent(CatalystType.MajorDeal, 2_000_000_000d, 100_000_000_000d, true, false, 1.0d, settings);
            double negSmall = CatalystCalculator.CalculateDay1TargetPercent(CatalystType.MajorDeal, 2_000_000_000d, 100_000_000_000d, false, false, 1.0d, settings);
            Assert.AreEqual(-posSmall * 1.20d, negSmall, 1e-9);
        }

        [Test]
        public void LayerBCatalyst_OverridesRiskTierClamp_AndSchedulesDay2FollowThroughDrift()
        {
            var settings = _balanceConfig.ToCoreSettings();
            // Safe stock with $12B market cap receives a $4B govt deal (~+12.1%, well above Safe 4% cap!)
            var safeSmall = new CompanyDefinition("TEST_SAFE", "Safe Defense Co", "SDEF", MarketSector.Defense, 12_000_000_000d, 100.00d, RiskTier.Safe, 0.50d, "Desc");
            var rng = new FixedSequenceRng(new[] { 0.5d, 0.50d, 0.5d }); // variance=1.0, fadeRoll=0.50 (>= 0.08 no fade), gapRatio=0.20
            var engine = new MarketPricingEngine(settings, rng);
            engine.Initialize(new[] { safeSmall });

            var catalyst = new NewsEntryData(
                "CAT_TEST_01",
                "US Govt awards $4.0B contract to Safe Defense Co (SDEF)",
                "Federal contract signed for SDEF.",
                NewsType.Morning,
                null,
                null,
                isCompanyCatalyst: true,
                catalystType: CatalystType.GovtContract,
                targetCompanyId: "TEST_SAFE",
                targetCompanyName: "Safe Defense Co",
                targetTicker: "SDEF",
                targetSector: MarketSector.Defense,
                dealValueUsd: 4_000_000_000d,
                isPositiveCatalyst: true,
                isExtremeCatalyst: false);

            engine.PrepareTradingDay(catalyst, promotePreviousClose: false);
            CompanyRuntimeState state = engine.GetCompany("TEST_SAFE");

            Assert.IsTrue(state.HasCatalystOverrideToday);
            double day1Pct = (state.TargetPrice - state.PreviousClose) / state.PreviousClose;
            Assert.Greater(day1Pct, 0.11d, "Catalyst clamp must override Safe RiskTier 4% cap.");
            Assert.Less(day1Pct, 0.13d);

            // Opening gap must sit inside Layer B 15%..25% band
            double gapRatio = (state.OpenPrice - state.PreviousClose) / (state.TargetPrice - state.PreviousClose);
            Assert.GreaterOrEqual(gapRatio, 0.14d);
            Assert.LessOrEqual(gapRatio, 0.26d);

            // Day-2 follow-through drift (~20% of Day-1 magnitude) must be queued
            Assert.AreEqual(day1Pct * 0.20d, state.PendingFollowThroughImpact, 1e-4);

            // Close Day 1 and prepare Day 2 with NO morning news -> Day 2 target includes ~20% follow-through
            engine.OnMarketClose(1, "2025-06-02");
            engine.PrepareTradingDay(null, promotePreviousClose: true);
            double day2Pct = (state.TargetPrice - state.PreviousClose) / state.PreviousClose;
            Assert.Greater(day2Pct, 0.015d, "Day-2 follow-through drift should push TargetPrice cleanly higher.");
        }

        [Test]
        public void HistoricalPreSim_DeterministicPerSeed_Under20Ms_60Points_AndBlurbs()
        {
            var settings = _balanceConfig.ToCoreSettings();
            var companies = _companyDb.ToCoreDefinitions();
            var morning = _newsDb.ToCoreMorningEntries();
            var breaking = _newsDb.ToCoreBreakingEntries();

            var s1 = new MarketSimulationSession(settings, companies, morning, breaking, new SeededRandomSource(777UL), new DateTime(2025, 6, 2), startInitialDay: false);
            var sw = Stopwatch.StartNew();
            s1.InitializeNewRun(777UL);
            sw.Stop();

            Assert.Less(sw.ElapsedMilliseconds, 20L, $"60-day pre-sim took {sw.ElapsedMilliseconds}ms (>20ms limit).");

            var s2 = new MarketSimulationSession(settings, companies, morning, breaking, new SeededRandomSource(777UL), new DateTime(2025, 6, 2), startInitialDay: false);
            s2.InitializeNewRun(777UL);

            int oversoldCount = 0;
            int runnerCount = 0;

            for (int i = 0; i < s1.PricingEngine.Companies.Count; i++)
            {
                CompanyRuntimeState c1 = s1.PricingEngine.Companies[i];
                CompanyRuntimeState c2 = s2.PricingEngine.Companies[i];

                Assert.AreEqual(60, c1.DailyClosingHistory.Count, $"Expected 60 pre-sim closes for {c1.Definition.CompanyId}");
                Assert.AreEqual(c1.ChartArchetype, c2.ChartArchetype);
                Assert.AreEqual(c1.PreviousClose, c2.PreviousClose, 1e-9);
                Assert.AreEqual(c1.DailyClosingHistory[59].ClosePrice, c1.PreviousClose, 1e-9,
                    "60th close must seamlessly anchor Day 1 PreviousClose.");

                for (int d = 0; d < 60; d++)
                {
                    Assert.GreaterOrEqual(c1.DailyClosingHistory[d].ClosePrice, 1.00d);
                    Assert.AreEqual(c1.DailyClosingHistory[d].ClosePrice, c2.DailyClosingHistory[d].ClosePrice, 1e-9);
                }

                Assert.GreaterOrEqual(c1.HistoricalNewsBlurbs.Count, 2);
                Assert.LessOrEqual(c1.HistoricalNewsBlurbs.Count, 3);
                foreach (string blurb in c1.HistoricalNewsBlurbs)
                {
                    Assert.IsTrue(IsAsciiOnly(blurb), $"Non-ASCII historical blurb: {blurb}");
                }

                double trend30 = c1.Get30DayTrendPercent();
                if (c1.ChartArchetype == ChartArchetype.OversoldPullback && c1.DailyClosingHistory[29].ClosePrice > 5.0d)
                {
                    oversoldCount++;
                    Assert.LessOrEqual(trend30, -14.5d, $"OversoldPullback 30D trend out of range for {c1.Definition.Ticker}: {trend30}%");
                    Assert.GreaterOrEqual(trend30, -28.5d, $"OversoldPullback 30D trend out of range for {c1.Definition.Ticker}: {trend30}%");
                }
                else if (c1.ChartArchetype == ChartArchetype.OverheatedRunner)
                {
                    runnerCount++;
                    Assert.GreaterOrEqual(trend30, 19.5d, $"OverheatedRunner 30D trend out of range for {c1.Definition.Ticker}: {trend30}%");
                    Assert.LessOrEqual(trend30, 35.5d, $"OverheatedRunner 30D trend out of range for {c1.Definition.Ticker}: {trend30}%");
                }
            }

            Assert.Greater(oversoldCount, 0);
            Assert.Greater(runnerCount, 0);
        }

        [Test]
        public void SchemaV3_SaveLoadRoundTrip_Preserves60DHistoryAndCatalysts_AndLoadsV2Cleanly()
        {
            var settings = _balanceConfig.ToCoreSettings();
            var companies = _companyDb.ToCoreDefinitions();
            var morning = _newsDb.ToCoreMorningEntries();
            var breaking = _newsDb.ToCoreBreakingEntries();
            var catalysts = _newsDb.ToCoreCatalystTemplates();

            var s1 = new MarketSimulationSession(
                settings, companies, morning, breaking,
                new SeededRandomSource(1234UL),
                new DateTime(2025, 6, 2),
                startInitialDay: false,
                shopCatalog: null,
                catalystTemplates: catalysts);
            s1.InitializeNewRun(1234UL);

            // Sprint 3C-1: Day 1 generates 2-4 multi-tier morning items with zero '%' spoilers
            IReadOnlyList<NewsEntryData> mItems = s1.NewsScheduler.GetCurrentMorningNewsEntries();
            Assert.GreaterOrEqual(mItems.Count, 2, "Day 1 morning news should produce 2-4 headlines.");
            NewsEntryData mEntry = mItems[0];
            Assert.IsNotNull(mEntry);
            for (int i = 0; i < mItems.Count; i++)
            {
                Assert.IsFalse(mItems[i].Headline.Contains("%"), "Headline must not contain % spoilers.");
                Assert.IsFalse(mItems[i].Body.Contains("%"), "Body must not contain % spoilers.");
            }

            string jsonV4 = s1.ExportSaveJson(prettyPrint: false);
            Assert.IsTrue(jsonV4.Contains("\"schemaVersion\":4"));

            var s2 = new MarketSimulationSession(
                settings, companies, morning, breaking,
                new SeededRandomSource(9999UL),
                new DateTime(2025, 6, 2),
                startInitialDay: false,
                shopCatalog: null,
                catalystTemplates: catalysts);
            s2.LoadFromSaveJson(jsonV4);

            NewsEntryData loadedMorning = s2.NewsScheduler.GetEntryById(s2.NewsScheduler.CurrentMorningNewsId);
            Assert.IsNotNull(loadedMorning);
            Assert.AreEqual(mEntry.NewsId, loadedMorning.NewsId);
            Assert.AreEqual(mEntry.TargetCompanyId, loadedMorning.TargetCompanyId);
            Assert.AreEqual(mEntry.Headline, loadedMorning.Headline);

            CompanyRuntimeState srcTech = s1.PricingEngine.GetCompany("TECH_001");
            CompanyRuntimeState dstTech = s2.PricingEngine.GetCompany("TECH_001");
            Assert.AreEqual(60, dstTech.DailyClosingHistory.Count);
            Assert.AreEqual(srcTech.ChartArchetype, dstTech.ChartArchetype);
            Assert.AreEqual(srcTech.HistoricalNewsBlurbs.Count, dstTech.HistoricalNewsBlurbs.Count);

            // Backward compatibility: Schema v2 payload loads cleanly with safe defaults
            string v2Json = "{\"schemaVersion\":2,\"availableCash\":4200,\"outstandingLoan\":9000,\"familyMood\":{\"father\":72,\"wife\":74,\"daughter\":76},\"clock\":{\"currentDateIso\":\"2025-06-05\",\"dayNumber\":4,\"inGameSeconds\":40000,\"speedMultiplier\":1,\"isPaused\":false,\"marketOpenedToday\":true,\"marketClosedToday\":false,\"nextPricingTickSeconds\":40068,\"lastRecordedHour\":11},\"news\":{\"currentMorningNewsId\":\"\"},\"companies\":[{\"companyId\":\"TECH_001\",\"previousClose\":280,\"openPrice\":281,\"currentPrice\":282,\"targetPrice\":284}],\"holdings\":[]}";
            var sV2 = new MarketSimulationSession(settings, companies, morning, breaking, new SeededRandomSource(1UL), startInitialDay: false);
            sV2.LoadFromSaveJson(v2Json);
            Assert.AreEqual(4200.0d, sV2.Financials.AvailableCash, 1e-6);
            Assert.AreEqual(9000.0d, sV2.Financials.OutstandingLoan, 1e-6);
            Assert.AreEqual(282.0d, sV2.PricingEngine.GetCompany("TECH_001").CurrentPrice, 1e-6);
        }

        private static bool IsAsciiOnly(string value)
        {
            if (string.IsNullOrEmpty(value)) return true;
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] == '\n' || value[i] == '\r') continue;
                if (value[i] < 0x20 || value[i] > 0x7E) return false;
            }
            return true;
        }

        private sealed class FixedSequenceRng : IRandomSource
        {
            private readonly double[] _doubles;
            private int _index;

            public FixedSequenceRng(double[] doubles)
            {
                _doubles = doubles ?? Array.Empty<double>();
            }

            public double NextDouble()
            {
                if (_index < _doubles.Length) return _doubles[_index++];
                return 0.5d;
            }

            public double NextRange(double minInclusive, double maxInclusive)
            {
                if (maxInclusive <= minInclusive) return minInclusive;
                return minInclusive + NextDouble() * (maxInclusive - minInclusive);
            }

            public int NextInt(int minInclusive, int maxExclusive)
            {
                return minInclusive;
            }
        }
    }
}
