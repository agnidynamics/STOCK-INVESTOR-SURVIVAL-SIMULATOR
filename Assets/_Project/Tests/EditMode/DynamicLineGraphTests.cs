using System;
using System.Collections.Generic;
using NUnit.Framework;
using StockSim.Core.Clock;
using StockSim.Core.Market;
using StockSim.Data;
using StockSim.Runtime.Workstation.Graph;
using UnityEditor;
using UnityEngine;

namespace StockSim.Tests.EditMode
{
    public sealed class DynamicLineGraphTests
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

        private MarketSimulationSession CreateSession(ulong seed = 7UL, bool start = true)
        {
            return new MarketSimulationSession(
                _balanceConfig.ToCoreSettings(),
                _companyDb.ToCoreDefinitions(),
                _newsDb.ToCoreMorningEntries(),
                _newsDb.ToCoreBreakingEntries(),
                new SeededRandomSource(seed),
                new DateTime(2025, 6, 2),
                startInitialDay: start);
        }

        [Test]
        public void IntradayPoints_RecordedFrom10AMOpenAcrossLiveTicks_AndPersistedInSaveLoad()
        {
            MarketSimulationSession session = CreateSession(123UL);
            Assert.IsTrue(session.SkipToMarketOpen());

            CompanyRuntimeState tech = session.PricingEngine.GetCompany("TECH_001");
            Assert.AreEqual(1, tech.TodayIntradayPoints.Count);
            Assert.AreEqual(GameClock.MarketOpenSeconds, tech.TodayIntradayPoints[0].InGameSeconds, 1e-9);
            Assert.AreEqual(tech.OpenPrice, tech.TodayIntradayPoints[0].Price, 1e-9);

            // Advance 30 in-game minutes (1800s / 68s per tick => ~26 live ticks)
            session.Clock.AdvanceInGameSeconds(1800.0d, allowAutoRollover: false);
            Assert.GreaterOrEqual(tech.TodayIntradayPoints.Count, 20, "Expected live intraday tick points every ~68s.");
            Assert.AreEqual(tech.OpenPrice, tech.TodayIntradayPoints[0].Price, 1e-9, "10 AM OpenPrice anchor must never be overwritten.");

            for (int i = 1; i < tech.TodayIntradayPoints.Count; i++)
            {
                Assert.Greater(tech.TodayIntradayPoints[i].InGameSeconds, tech.TodayIntradayPoints[i - 1].InGameSeconds);
                Assert.GreaterOrEqual(tech.TodayIntradayPoints[i].Price, 1.00d);
            }

            // Round-trip save/load preserves exact intraday curve
            string json = session.ExportSaveJson(prettyPrint: false);
            MarketSimulationSession loaded = CreateSession(999UL, start: false);
            loaded.LoadFromSaveJson(json);

            CompanyRuntimeState loadedTech = loaded.PricingEngine.GetCompany("TECH_001");
            Assert.AreEqual(tech.TodayIntradayPoints.Count, loadedTech.TodayIntradayPoints.Count);
            for (int i = 0; i < tech.TodayIntradayPoints.Count; i++)
            {
                Assert.AreEqual(tech.TodayIntradayPoints[i].InGameSeconds, loadedTech.TodayIntradayPoints[i].InGameSeconds, 1e-6);
                Assert.AreEqual(tech.TodayIntradayPoints[i].Price, loadedTech.TodayIntradayPoints[i].Price, 1e-9);
            }

            // Legacy JSON missing todayIntradayPoints loads cleanly with empty list
            string legacyJson = "{\"schemaVersion\":1,\"availableCash\":5000,\"outstandingLoan\":10000,\"clock\":{\"currentDateIso\":\"2025-06-02\",\"dayNumber\":1,\"inGameSeconds\":36000,\"speedMultiplier\":1,\"isPaused\":false,\"marketOpenedToday\":true,\"marketClosedToday\":false,\"nextPricingTickSeconds\":36068,\"lastRecordedHour\":10},\"news\":{},\"companies\":[{\"companyId\":\"TECH_001\",\"previousClose\":280,\"openPrice\":282,\"currentPrice\":283,\"targetPrice\":285}],\"holdings\":[]}";
            MarketSimulationSession legacyLoaded = CreateSession(1UL, start: false);
            legacyLoaded.LoadFromSaveJson(legacyJson);
            Assert.AreEqual(0, legacyLoaded.PricingEngine.GetCompany("TECH_001").TodayIntradayPoints.Count);
        }

        [Test]
        public void DynamicLineGraph_IntradayAnchoredAtOpenPrice_MinYAxisSpan_AndDynamicExpansion()
        {
            var go = new GameObject("TestGraph", typeof(RectTransform), typeof(CanvasRenderer), typeof(DynamicLineGraph));
            try
            {
                var graph = go.GetComponent<DynamicLineGraph>();
                var def = new CompanyDefinition("TEST_01", "Test Co", "TST", MarketSector.Technology, 100_000_000_000d, 100.00d, RiskTier.Safe, 0.5d, "Desc");
                var state = new CompanyRuntimeState(def)
                {
                    PreviousClose = 100.00d,
                    OpenPrice = 100.00d,
                    CurrentPrice = 100.25d
                };
                // Simulate uninitialized 0.0 bogus entry + real intraday samples within +/- 1.5%
                state.TodayIntradayPoints.Add(new IntradayPricePoint(36000.0d, 0.0d));
                state.TodayIntradayPoints.Add(new IntradayPricePoint(36600.0d, 100.10d));
                state.TodayIntradayPoints.Add(new IntradayPricePoint(37200.0d, 99.85d));
                state.TodayIntradayPoints.Add(new IntradayPricePoint(37800.0d, 100.25d));

                graph.SetIntradayData(state, 37800.0d, isWeekday: true, isMarketOpen: true, marketClosedToday: false);

                Assert.IsFalse(graph.IsShowingWaitingState);
                Assert.AreEqual(100.00d, graph.FirstSamplePrice, 1e-9, "Point 0 must always be OpenPrice, never 0.0.");
                Assert.AreEqual(0.0f, graph.FirstSampleNormalized.x, 1e-5f, "Point 0 must start at x=0 (10:00 AM).");
                Assert.AreEqual(0.5f, graph.FirstSampleNormalized.y, 1e-4f, "OpenPrice must sit centered at y=0.5 within +/-1.5% min span.");
                Assert.AreEqual(98.50d, graph.YMin, 1e-6);
                Assert.AreEqual(101.50d, graph.YMax, 1e-6);
                Assert.GreaterOrEqual(graph.PlottedPointCount, 4);

                // Now push a +5% move -> Y-axis must expand dynamically with 10% padding
                state.TodayIntradayPoints.Add(new IntradayPricePoint(39000.0d, 105.00d));
                state.CurrentPrice = 105.00d;
                graph.SetIntradayData(state, 39000.0d, isWeekday: true, isMarketOpen: true, marketClosedToday: false);

                Assert.Less(graph.YMin, 98.50d, "Expanded YMin must include 10% padding below lower bound.");
                Assert.Greater(graph.YMax, 105.00d, "Expanded YMax must include 10% padding above high.");
                Assert.AreEqual(100.00d, graph.FirstSamplePrice, 1e-9);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void DynamicLineGraph_LifetimeMode_AnchoredAtInitialPrice_NoZeroFallback()
        {
            var go = new GameObject("TestLifetimeGraph", typeof(RectTransform), typeof(CanvasRenderer), typeof(DynamicLineGraph));
            try
            {
                var graph = go.GetComponent<DynamicLineGraph>();
                var def = new CompanyDefinition("TEST_02", "Life Co", "LFC", MarketSector.Finance, 50_000_000_000d, 200.00d, RiskTier.Safe, 1.0d, "Desc");
                var state = new CompanyRuntimeState(def)
                {
                    PreviousClose = 200.00d,
                    OpenPrice = 200.00d,
                    CurrentPrice = 201.00d
                };
                state.DailyClosingHistory.Add(new DailyClosingPrice(1, "2025-06-02", 0.0d)); // bogus 0 must be skipped
                state.DailyClosingHistory.Add(new DailyClosingPrice(2, "2025-06-03", 202.00d));

                graph.SetLifetimeData(state);

                Assert.AreEqual(GraphDisplayMode.Lifetime, graph.CurrentMode);
                Assert.AreEqual(200.00d, graph.FirstSamplePrice, 1e-9);
                Assert.AreEqual(0.0f, graph.FirstSampleNormalized.x, 1e-5f);
                Assert.AreEqual(0.5f, graph.FirstSampleNormalized.y, 1e-4f);
                Assert.AreEqual(2, graph.PlottedPointCount, "Bogus 0.0 close must be skipped.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
