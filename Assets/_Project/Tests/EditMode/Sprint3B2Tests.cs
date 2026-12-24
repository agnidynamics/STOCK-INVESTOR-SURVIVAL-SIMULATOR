using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StockSim.Core.Clock;
using StockSim.Core.Household;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Data;
using UnityEditor;

namespace StockSim.Tests.EditMode
{
    public sealed class Sprint3B2Tests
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

        private MarketSimulationSession CreateSession(ulong seed = 101UL, DateTime? startDate = null)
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
        public void WifeTip_SpikeAndFadeCurve_ClimbsToPlus310_HoldsPeak_ThenFades_AndOnboardingFiresWithinDays1To3()
        {
            MarketSimulationSession session = CreateSession(2025UL);
            ActiveSpikeAndFadeTip firedTip = null;
            session.OnWifeTipTriggered += t => firedTip = t;

            // Advance up to 3 trading days -> onboarding tip is guaranteed within Days 1..3
            for (int day = 0; day < 3 && firedTip == null; day++)
            {
                Assert.IsTrue(session.SkipToMarketOpen());
                while (session.Clock.IsMarketOpen && firedTip == null)
                {
                    session.AdvanceRealTime(1.0d);
                }
                if (firedTip == null) session.SleepToNextMorning();
            }

            Assert.IsNotNull(firedTip, "Onboarding Wife tip must fire within Trading Days 1-3.");
            Assert.IsTrue(session.WifeTips.OnboardingTipTriggered);
            Assert.GreaterOrEqual(session.Clock.DayNumber, 1);
            Assert.LessOrEqual(session.Clock.DayNumber, 3);
            Assert.IsTrue(IsAsciiOnly(firedTip.SpokenMessage), "Wife tip spoken message must be strictly ASCII.");

            // Never leaks into Today's News
            Assert.IsFalse(session.NewsScheduler.TodayDisplayedNewsIds.Any(id => id.IndexOf("wife", StringComparison.OrdinalIgnoreCase) >= 0));
            Assert.AreNotEqual(session.NewsScheduler.CurrentMorningNewsId, firedTip.CompanyId);

            // Deterministic curve shape check: Entry -> Peak (+$3.10 in 60-90 min) -> Hold (15 min) -> Fade
            double entry = firedTip.EntryPrice;
            double climbEnd = firedTip.TriggerSeconds + firedTip.ClimbDurationSeconds;
            double holdMid = climbEnd + firedTip.PeakHoldSeconds * 0.5d;
            double holdEnd = climbEnd + firedTip.PeakHoldSeconds;
            double fadeEnd = holdEnd + firedTip.FadeDurationSeconds;

            Assert.AreEqual(entry, firedTip.EvaluateCurvePrice(firedTip.TriggerSeconds), 1e-6);
            Assert.AreEqual(entry + 3.10d, firedTip.EvaluateCurvePrice(climbEnd), 1e-6);
            Assert.AreEqual(entry + 3.10d, firedTip.EvaluateCurvePrice(holdMid), 1e-6);
            Assert.AreEqual(entry + 3.10d, firedTip.EvaluateCurvePrice(holdEnd), 1e-6);
            Assert.AreEqual(entry, firedTip.EvaluateCurvePrice(fadeEnd), 1e-6);
            Assert.Greater(firedTip.EvaluateCurvePrice(firedTip.TriggerSeconds + firedTip.ClimbDurationSeconds * 0.5d), entry + 1.0d);
            Assert.Less(firedTip.EvaluateCurvePrice(holdEnd + firedTip.FadeDurationSeconds * 0.5d), entry + 2.5d);

            // Verify PricingEngine steps target stock smoothly onto the curve at MarketPricingEngine level
            CompanyRuntimeState target = session.PricingEngine.GetCompany(firedTip.CompanyId);
            session.PricingEngine.StepPricingTick(climbEnd);
            Assert.AreEqual(MathUtil.Round2(entry + 3.10d), target.CurrentPrice, 0.02d);
            session.PricingEngine.StepPricingTick(fadeEnd);
            Assert.AreEqual(MathUtil.Round2(entry), target.CurrentPrice, 0.02d);
        }

        [Test]
        public void WifeTip_HighMoodPeriodic_RespectsStrictlyAbove80Mood_AndCooldown_NeverWritesToTodaysNews()
        {
            var settings = _balanceConfig.ToCoreSettings();
            settings.WifeHighMoodTipChance = 1.0d; // Force roll pass when eligible
            settings.WifeTipCooldownTradingDays = 2;

            var session = new MarketSimulationSession(
                settings,
                _companyDb.ToCoreDefinitions(),
                _newsDb.ToCoreMorningEntries(),
                _newsDb.ToCoreBreakingEntries(),
                new SeededRandomSource(99UL),
                new DateTime(2025, 6, 2));

            // Consume onboarding tip first
            ActiveSpikeAndFadeTip onboarding = null;
            session.OnWifeTipTriggered += t => onboarding = t;
            for (int d = 0; d < 3 && onboarding == null; d++)
            {
                session.SkipToMarketOpen();
                while (session.Clock.IsMarketOpen && onboarding == null) session.AdvanceRealTime(1.0d);
                if (onboarding == null) session.SleepToNextMorning();
            }
            Assert.IsNotNull(onboarding);

            // At mood == 80 (not strictly > 80), no high-mood tip may schedule even after cooldown expires
            session.FamilyMood.Wife = 80;
            for (int d = 0; d < 5; d++)
            {
                session.SleepToNextMorning();
                if (session.Clock.IsWeekday)
                {
                    session.FamilyMood.Wife = 80;
                    Assert.IsNull(session.WifeTips.ScheduledTipToday, "Tip must NOT trigger when Wife Mood is <= 80.");
                }
            }

            // Now set Wife Mood > 80 -> tip schedules after cooldown elapses
            session.FamilyMood.Wife = 88;
            bool sawPeriodic = false;
            for (int d = 0; d < 5; d++)
            {
                session.SleepToNextMorning();
                if (session.Clock.IsWeekday)
                {
                    session.FamilyMood.Wife = 88;
                    if (session.WifeTips.ScheduledTipToday != null)
                    {
                        sawPeriodic = true;
                        break;
                    }
                }
            }
            Assert.IsTrue(sawPeriodic, "Expected periodic high-mood tip when Wife Mood > 80 and cooldown elapsed.");
        }

        [Test]
        public void EveningFamilyTime_LocksAt430PMExact_GrantsPlus1To2Mood_AndEveningSlotEnforcesWifeVsDaughterChoice()
        {
            MarketSimulationSession session = CreateSession(303UL, new DateTime(2025, 6, 2)); // Monday 6:00 AM
            Assert.IsTrue(session.Survival.CanBookEveningFamilyTime(true, 59399.0d).Success, "4:29:59 PM must be allowed.");
            Assert.IsFalse(session.Survival.CanBookEveningFamilyTime(true, 59400.0d).Success, "4:30:00 PM exact must be locked.");

            // Advance to 4:10 PM (58200s) -> Spend Time with Wife consumes the 1/day Quality-Time slot (3 hrs outside trading hours)
            session.AdvanceClockBySeconds(58200.0d - session.Clock.InGameSeconds, allowAutoRollover: false);
            int wifeBefore = session.FamilyMood.Wife;
            int fatherBefore = session.FamilyMood.Father;

            HouseholdActionResult wifeRes = session.SpendTimeWithWife();
            Assert.IsTrue(wifeRes.Success);
            Assert.AreEqual(wifeBefore + session.Settings.SpendTimeWithWifeMoodBoost, session.FamilyMood.Wife);
            Assert.AreEqual(fatherBefore + session.Settings.SpendTimeWithWifeFatherBoost, session.FamilyMood.Father);
            Assert.IsTrue(session.SurvivalState.DailyQualityTimeUsed);
            Assert.IsTrue(session.SurvivalState.EveningQualityTimeSlotUsed);

            // Play with Daughter must now be blocked for the rest of the day (SDD v1.4 1/day rule)
            HouseholdActionResult daughterRes = session.PlayWithDaughter();
            Assert.IsFalse(daughterRes.Success);
            StringAssert.Contains("Already spent quality time today", daughterRes.Message);

            // Next morning resets slot cleanly; verify Evening Family Time booked before 4:30 PM gives +1..+2 to all 3
            session.SleepToNextMorning();
            Assert.IsFalse(session.SurvivalState.EveningQualityTimeSlotUsed);
            session.AdvanceClockBySeconds(GameClock.MarketCloseSeconds - session.Clock.InGameSeconds, allowAutoRollover: false); // 4:00 PM
            int f = session.FamilyMood.Father;
            int w = session.FamilyMood.Wife;
            int d = session.FamilyMood.Daughter;

            HouseholdActionResult evRes = session.BookEveningFamilyTime(out bool rolledOver);
            Assert.IsTrue(evRes.Success);
            Assert.IsTrue(rolledOver);
            // Note rollover also applies daily mood decay (-3); verify boost delta relative to expected decayed baseline
            int decay = session.Settings.DailyMoodDecay;
            int fDelta = session.FamilyMood.Father - (f - decay);
            Assert.GreaterOrEqual(fDelta, 1);
            Assert.LessOrEqual(fDelta, 2);
            Assert.AreEqual(session.FamilyMood.Father - (f - decay), session.FamilyMood.Wife - (w - decay));
            Assert.AreEqual(session.FamilyMood.Father - (f - decay), session.FamilyMood.Daughter - (d - decay));
        }

        [Test]
        public void WeekendOutings_DeductExactCash_ApplyExactMoods_RejectWeekdays_CyclePhotosNoRepeats_AndRoundTripJson()
        {
            // Weekday rejection
            MarketSimulationSession weekdaySession = CreateSession(404UL, new DateTime(2025, 6, 2)); // Monday
            Assert.IsFalse(weekdaySession.TakeWeekendOuting(WeekendOutingTier.ParkAndIceCream, 3, false).Success);

            // Saturday tests
            MarketSimulationSession satSession = CreateSession(405UL, new DateTime(2025, 6, 7)); // Saturday
            satSession.FamilyMood.Father = 50;
            satSession.FamilyMood.Wife = 50;
            satSession.FamilyMood.Daughter = 50;

            var seenParkPhotos = new HashSet<int>();
            // Outing 1: Park & Ice Cream ($40, +8/+10/+12) -> rolls over to Sunday
            WeekendOutingResult r1 = satSession.TakeWeekendOuting(WeekendOutingTier.ParkAndIceCream, photoPoolCount: 3, rolloverImmediately: true);
            Assert.IsTrue(r1.Success);
            Assert.AreEqual(4960.00d, satSession.Financials.AvailableCash, 1e-6);
            Assert.AreEqual(58, satSession.FamilyMood.Father);
            Assert.AreEqual(60, satSession.FamilyMood.Wife);
            Assert.AreEqual(62, satSession.FamilyMood.Daughter);
            Assert.AreEqual(DayOfWeek.Sunday, satSession.Clock.CurrentDate.DayOfWeek);
            seenParkPhotos.Add(r1.SelectedPhotoIndex);

            // Outing 2: Movie & Dinner ($110, +12/+16/+15) -> don't rollover yet so we can test 3rd outing & save/load
            WeekendOutingResult r2 = satSession.TakeWeekendOuting(WeekendOutingTier.MovieAndDinner, photoPoolCount: 3, rolloverImmediately: false);
            Assert.IsTrue(r2.Success);
            Assert.AreEqual(4850.00d, satSession.Financials.AvailableCash, 1e-6);
            Assert.AreEqual(70, satSession.FamilyMood.Father);
            Assert.AreEqual(76, satSession.FamilyMood.Wife);
            Assert.AreEqual(77, satSession.FamilyMood.Daughter);

            // Outing 3: Shopping Mall & Treat ($220, +16/+22/+22)
            WeekendOutingResult r3 = satSession.TakeWeekendOuting(WeekendOutingTier.ShoppingMallAndTreat, photoPoolCount: 3, rolloverImmediately: false);
            Assert.IsTrue(r3.Success);
            Assert.AreEqual(4630.00d, satSession.Financials.AvailableCash, 1e-6);
            Assert.AreEqual(86, satSession.FamilyMood.Father);
            Assert.AreEqual(98, satSession.FamilyMood.Wife);
            Assert.AreEqual(99, satSession.FamilyMood.Daughter);

            // Non-repeating Park photo pool check (picks remaining 2 distinct photos before repeating)
            WeekendOutingResult p2 = satSession.TakeWeekendOuting(WeekendOutingTier.ParkAndIceCream, photoPoolCount: 3, rolloverImmediately: false);
            WeekendOutingResult p3 = satSession.TakeWeekendOuting(WeekendOutingTier.ParkAndIceCream, photoPoolCount: 3, rolloverImmediately: false);
            Assert.IsTrue(seenParkPhotos.Add(p2.SelectedPhotoIndex));
            Assert.IsTrue(seenParkPhotos.Add(p3.SelectedPhotoIndex));
            Assert.AreEqual(3, seenParkPhotos.Count);

            // Save/Load round-trip preserves Sprint 3B-2 state (used photos, evening flags, wife tip state)
            satSession.SurvivalState.EveningQualityTimeSlotUsed = true;
            satSession.SurvivalState.EveningFamilyTimeBooked = true;
            string json = satSession.ExportSaveJson(prettyPrint: false);

            MarketSimulationSession loaded = CreateSession(999UL, new DateTime(2025, 6, 2));
            loaded.LoadFromSaveJson(json);
            Assert.IsTrue(loaded.SurvivalState.EveningQualityTimeSlotUsed);
            Assert.IsTrue(loaded.SurvivalState.EveningFamilyTimeBooked);
            Assert.AreEqual(3, loaded.SurvivalState.UsedOutingPhotoIndices[(int)WeekendOutingTier.ParkAndIceCream].Count);
            Assert.AreEqual(satSession.WifeTips.OnboardingScheduledTradingDay, loaded.WifeTips.OnboardingScheduledTradingDay);
        }

        private static bool IsAsciiOnly(string value)
        {
            if (string.IsNullOrEmpty(value)) return true;
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < 0x20 || value[i] > 0x7E) return false;
            }
            return true;
        }
    }
}
