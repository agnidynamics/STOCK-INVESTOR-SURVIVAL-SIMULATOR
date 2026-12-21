using System;
using NUnit.Framework;
using StockSim.Core.Clock;
using StockSim.Core.Household;
using StockSim.Core.Market;
using StockSim.Data;
using UnityEditor;

namespace StockSim.Tests.EditMode
{
    public sealed class Sprint3B3Tests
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

        private MarketSimulationSession CreateSession(ulong seed = 303UL, DateTime? startDate = null)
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
                catalystTemplates: _newsDb.ToCoreCatalystTemplates());
        }

        [Test]
        public void DaughterInterrupt_FiresStrictlyBelow55_NeverAtOrAbove55_AndBlocksDuplicateWhilePending()
        {
            MarketSimulationSession session = CreateSession();
            int triggeredCount = 0;
            DaughterInterruptionEvent lastEvt = null;
            session.OnDaughterInterruptionTriggered += evt =>
            {
                triggeredCount++;
                lastEvt = evt;
            };

            Assert.IsTrue(session.SkipToMarketOpen());

            // Mood at 75 -> never fires
            Assert.IsNull(session.TriggerDaughterInterruptionCheckNow());
            Assert.AreEqual(0, triggeredCount);

            // Mood at exactly 55 -> never fires (threshold is strictly < 55)
            session.FamilyMood.Daughter = 55;
            Assert.IsNull(session.TriggerDaughterInterruptionCheckNow());
            Assert.AreEqual(0, triggeredCount);

            // Mood at 54 -> fires strictly once
            session.FamilyMood.Daughter = 54;
            DaughterInterruptionEvent evt1 = session.TriggerDaughterInterruptionCheckNow();
            Assert.IsNotNull(evt1);
            Assert.AreEqual(54, evt1.DaughterMood);
            Assert.AreEqual(1, triggeredCount);
            Assert.AreSame(evt1, lastEvt);
            Assert.IsTrue(session.SurvivalState.DaughterInterruptionPending);

            // Repeated check while already pending -> blocked (no duplicate event)
            Assert.IsNull(session.TriggerDaughterInterruptionCheckNow());
            Assert.AreEqual(1, triggeredCount);
        }

        [Test]
        public void DaughterInterrupt_BuyToy_DeductsCash_ZeroMinutes_BoostsMood_LongCalm_AndRejectsLowCash()
        {
            MarketSimulationSession session = CreateSession();
            Assert.IsTrue(session.SkipToMarketOpen());
            session.FamilyMood.Daughter = 50;

            double cashBefore = session.Financials.AvailableCash;
            double secondsBefore = session.Clock.InGameSeconds;
            double toyCost = session.Settings.DaughterToyCostUsd;
            int expectedBoost = session.Settings.DaughterToyMoodBoost;

            Assert.IsNotNull(session.TriggerDaughterInterruptionCheckNow());

            DaughterInterruptionResolutionResult result = session.ResolveDaughterInterruption(DaughterInterruptionChoice.BuyToy);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(toyCost, result.CostUsd, 1e-6);
            Assert.AreEqual(0, result.MinutesElapsed);
            Assert.AreEqual(expectedBoost, result.MoodDelta);
            Assert.AreEqual(cashBefore - toyCost, session.Financials.AvailableCash, 1e-6);
            Assert.AreEqual(secondsBefore, session.Clock.InGameSeconds, 1e-6);
            Assert.AreEqual(50 + expectedBoost, session.FamilyMood.Daughter);
            Assert.IsFalse(session.SurvivalState.DaughterInterruptionPending);
            Assert.IsTrue(session.SurvivalState.IsDaughterCalmed(session.Clock.DayNumber, session.Clock.InGameSeconds));

            // Even if mood drops below 55 again during the 24h calm period, interruption stays suppressed
            session.FamilyMood.Daughter = 45;
            Assert.IsNull(session.TriggerDaughterInterruptionCheckNow());

            // Advance 1 day (still inside 24h calm right at 6 AM since toy bought at 10 AM) -> still calm
            session.SleepToNextMorning();
            session.FamilyMood.Daughter = 45;
            Assert.IsTrue(session.SurvivalState.IsDaughterCalmed(session.Clock.DayNumber, session.Clock.InGameSeconds));
            Assert.IsNull(session.TriggerDaughterInterruptionCheckNow());

            // Rejects cleanly when cash < toyCost
            session.Financials.AvailableCash = toyCost - 0.01d;
            DaughterInterruptionResolutionResult fail = session.ResolveDaughterInterruption(DaughterInterruptionChoice.BuyToy);
            Assert.IsFalse(fail.Success);
            StringAssert.Contains("Not enough cash", fail.Message);
            Assert.AreEqual(toyCost - 0.01d, session.Financials.AvailableCash, 1e-6);
        }

        [Test]
        public void DaughterInterrupt_Hug_ZeroCost_Advances5Min_ZeroMood_Calms2Hours_ThenReInterrupts()
        {
            MarketSimulationSession session = CreateSession();
            Assert.IsTrue(session.SkipToMarketOpen());
            session.FamilyMood.Daughter = 50;

            double cashBefore = session.Financials.AvailableCash;
            double secondsBefore = session.Clock.InGameSeconds;

            Assert.IsNotNull(session.TriggerDaughterInterruptionCheckNow());

            DaughterInterruptionResolutionResult result = session.ResolveDaughterInterruption(DaughterInterruptionChoice.Hug);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(0.0d, result.CostUsd, 1e-6);
            Assert.AreEqual(5, result.MinutesElapsed);
            Assert.AreEqual(0, result.MoodDelta);
            Assert.AreEqual(cashBefore, session.Financials.AvailableCash, 1e-6);
            Assert.AreEqual(secondsBefore + 300.0d, session.Clock.InGameSeconds, 1e-4);
            Assert.AreEqual(50, session.FamilyMood.Daughter);
            Assert.AreEqual(2.0d, result.CalmHoursApplied, 1e-6);

            // Blocked during the 2-hour calm window (e.g. +1 hr 50 min)
            int reTriggerCount = 0;
            DaughterInterruptionEvent secondEvt = null;
            session.OnDaughterInterruptionTriggered += evt =>
            {
                reTriggerCount++;
                secondEvt = evt;
            };
            session.Clock.AdvanceInGameSeconds(110.0d * 60.0d, -1.0d, allowAutoRollover: false);
            Assert.IsTrue(session.SurvivalState.IsDaughterCalmed(session.Clock.DayNumber, session.Clock.InGameSeconds));
            Assert.AreEqual(0, reTriggerCount);
            Assert.IsNull(session.TriggerDaughterInterruptionCheckNow());

            // Advance past 2-hour mark -> automatically re-interrupts because Daughter mood is still < 55
            session.Clock.AdvanceInGameSeconds(15.0d * 60.0d, -1.0d, allowAutoRollover: false);
            Assert.IsFalse(session.SurvivalState.IsDaughterCalmed(session.Clock.DayNumber, session.Clock.InGameSeconds));
            Assert.AreEqual(1, reTriggerCount);
            Assert.IsNotNull(secondEvt);
            Assert.AreEqual(50, secondEvt.DaughterMood);
            Assert.IsTrue(session.SurvivalState.DaughterInterruptionPending);
        }

        [Test]
        public void DaughterInterrupt_Play_ZeroCost_Advances1Hour_Boosts5Mood_SetsLongCalm()
        {
            MarketSimulationSession session = CreateSession();
            Assert.IsTrue(session.SkipToMarketOpen());
            session.FamilyMood.Daughter = 48;

            double cashBefore = session.Financials.AvailableCash;
            double secondsBefore = session.Clock.InGameSeconds;

            Assert.IsNotNull(session.TriggerDaughterInterruptionCheckNow());

            DaughterInterruptionResolutionResult result = session.ResolveDaughterInterruption(DaughterInterruptionChoice.Play);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(0.0d, result.CostUsd, 1e-6);
            Assert.AreEqual(60, result.MinutesElapsed);
            Assert.AreEqual(5, result.MoodDelta);
            Assert.AreEqual(cashBefore, session.Financials.AvailableCash, 1e-6);
            Assert.AreEqual(secondsBefore + 3600.0d, session.Clock.InGameSeconds, 1e-4);
            Assert.AreEqual(53, session.FamilyMood.Daughter);
            Assert.GreaterOrEqual(result.CalmHoursApplied, 12.0d);
            Assert.IsTrue(session.SurvivalState.IsDaughterCalmed(session.Clock.DayNumber, session.Clock.InGameSeconds));

            // Still < 55 (53%) but suppressed by long calm window
            Assert.IsNull(session.TriggerDaughterInterruptionCheckNow());
        }

        [Test]
        public void DaughterInterrupt_SchemaV3SaveLoad_PreservesActiveCalmCooldowns()
        {
            MarketSimulationSession session = CreateSession(909UL);
            Assert.IsTrue(session.SkipToMarketOpen());
            session.FamilyMood.Daughter = 50;

            Assert.IsNotNull(session.TriggerDaughterInterruptionCheckNow());
            DaughterInterruptionResolutionResult hug = session.ResolveDaughterInterruption(DaughterInterruptionChoice.Hug);
            Assert.IsTrue(hug.Success);

            int expectedCalmDay = session.SurvivalState.DaughterCalmUntilDay;
            double expectedCalmSec = session.SurvivalState.DaughterCalmUntilSeconds;
            double expectedNextAt = session.SurvivalState.DaughterNextInterruptAtSeconds;

            string json = session.ExportSaveJson(prettyPrint: true);
            Assert.IsTrue(json.Contains("DaughterCalmUntilDay") || json.Contains("daughterCalmUntilDay"));

            MarketSimulationSession loaded = CreateSession(111UL);
            loaded.LoadFromSaveJson(json);

            Assert.AreEqual(expectedCalmDay, loaded.SurvivalState.DaughterCalmUntilDay);
            Assert.AreEqual(expectedCalmSec, loaded.SurvivalState.DaughterCalmUntilSeconds, 1e-4);
            Assert.AreEqual(expectedNextAt, loaded.SurvivalState.DaughterNextInterruptAtSeconds, 1e-4);
            Assert.IsFalse(loaded.SurvivalState.DaughterInterruptionPending);
            Assert.IsTrue(loaded.SurvivalState.IsDaughterCalmed(loaded.Clock.DayNumber, loaded.Clock.InGameSeconds));
            Assert.IsNull(loaded.TriggerDaughterInterruptionCheckNow());
        }

        [Test]
        public void DaughterInterrupt_AfterDecoupledOneMinuteTicks_HugAdvancesExact5Min_NeverRewindsClock()
        {
            MarketSimulationSession session = CreateSession(777UL);
            Assert.IsTrue(session.SkipToMarketOpen());

            // Advance 5 decoupled 1-minute steps (emulating SimulationClockController without pricing ticks)
            for (int i = 0; i < 5; i++)
            {
                session.AdvanceClockBySeconds(60.0d);
            }

            double beforeSec = session.Clock.InGameSeconds;
            Assert.AreEqual(GameClock.MarketOpenSeconds + 300.0d, beforeSec, 1e-4);

            session.FamilyMood.Daughter = 50;
            Assert.IsNotNull(session.TriggerDaughterInterruptionCheckNow());

            DaughterInterruptionResolutionResult result = session.ResolveDaughterInterruption(DaughterInterruptionChoice.Hug);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(5, result.MinutesElapsed);
            Assert.AreEqual(beforeSec + 300.0d, session.Clock.InGameSeconds, 1e-4, "Hug must advance exact 5 minutes and never rewind to a stale pricing tick.");
        }
    }
}
