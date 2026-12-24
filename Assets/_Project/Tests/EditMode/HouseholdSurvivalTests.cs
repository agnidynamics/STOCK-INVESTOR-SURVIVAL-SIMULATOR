using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StockSim.Core.Clock;
using StockSim.Core.Household;
using StockSim.Core.Market;
using StockSim.Data;
using StockSim.Runtime.Workstation.Views;
using UnityEditor;

namespace StockSim.Tests.EditMode
{
    public sealed class HouseholdSurvivalTests
    {
        private const string CompanyAssetPath = "Assets/Data Sets/Companies/CompanyDatabase.asset";
        private const string NewsAssetPath = "Assets/Data Sets/News/NewsDatabase.asset";
        private const string BalanceAssetPath = "Assets/Data Sets/Other/MarketBalanceConfig.asset";
        private const string ShopAssetPath = "Assets/Data Sets/Other/ShopCatalogDatabase.asset";

        private CompanyDatabase _companyDb;
        private NewsDatabase _newsDb;
        private MarketBalanceConfig _balanceConfig;
        private ShopCatalogDatabase _shopDb;

        [OneTimeSetUp]
        public void LoadAssets()
        {
            _companyDb = AssetDatabase.LoadAssetAtPath<CompanyDatabase>(CompanyAssetPath);
            _newsDb = AssetDatabase.LoadAssetAtPath<NewsDatabase>(NewsAssetPath);
            _balanceConfig = AssetDatabase.LoadAssetAtPath<MarketBalanceConfig>(BalanceAssetPath);
            _shopDb = AssetDatabase.LoadAssetAtPath<ShopCatalogDatabase>(ShopAssetPath);

            Assert.IsNotNull(_companyDb, "CompanyDatabase.asset not found.");
            Assert.IsNotNull(_newsDb, "NewsDatabase.asset not found.");
            Assert.IsNotNull(_balanceConfig, "MarketBalanceConfig.asset not found.");
            Assert.IsNotNull(_shopDb, "ShopCatalogDatabase.asset not found.");
        }

        private MarketSimulationSession CreateSession(
            IRandomSource rng = null,
            DateTime? startDate = null,
            bool start = true,
            MarketBalanceSettings overrideSettings = null)
        {
            return new MarketSimulationSession(
                overrideSettings ?? _balanceConfig.ToCoreSettings(),
                _companyDb.ToCoreDefinitions(),
                _newsDb.ToCoreMorningEntries(),
                _newsDb.ToCoreBreakingEntries(),
                rng ?? new SeededRandomSource(20250602UL),
                startDate ?? new DateTime(2025, 6, 2),
                startInitialDay: start,
                shopCatalog: _shopDb.ToCoreDefinitions());
        }

        [Test]
        public void FormatMarketCap_TrimsTrailingZeros_PreservesMeaningfulDecimals()
        {
            Assert.AreEqual("$2.85T", InvestorProTheme.FormatMarketCap(2_850_000_000_000d));
            Assert.AreEqual("$1T", InvestorProTheme.FormatMarketCap(1_000_000_000_000d));
            Assert.AreEqual("$640B", InvestorProTheme.FormatMarketCap(640_000_000_000d));
            Assert.AreEqual("$510B", InvestorProTheme.FormatMarketCap(510_000_000_000d));
            Assert.AreEqual("$38.4B", InvestorProTheme.FormatMarketCap(38_400_000_000d));
            Assert.AreEqual("$260M", InvestorProTheme.FormatMarketCap(260_000_000d));
            Assert.AreEqual("$12.75M", InvestorProTheme.FormatMarketCap(12_750_000d));
        }

        [Test]
        public void SurvivalDataAssets_HaveValidGddV2DefaultsAndStarterCatalog()
        {
            Assert.AreEqual(0.02d, _balanceConfig.MonthlyBillPercentMin, 1e-9);
            Assert.AreEqual(0.04d, _balanceConfig.MonthlyBillPercentMax, 1e-9);
            Assert.AreEqual(50.00d, _balanceConfig.MonthlyBillMinUsd, 1e-9);
            Assert.AreEqual(100.00d, _balanceConfig.MonthlyBillMaxUsd, 1e-9);
            Assert.AreEqual(2, _balanceConfig.MaxMissedBillsBeforeDefeat);
            Assert.AreEqual(0.04d, _balanceConfig.MonthlyLoanInterestRate, 1e-9);
            Assert.AreEqual(4, _balanceConfig.MaxMissedEmisBeforeDefeat);
            Assert.AreEqual(3, _balanceConfig.DailyMoodDecay);
            Assert.AreEqual(8, _balanceConfig.MissedBillMoodPenalty);
            Assert.AreEqual(10, _balanceConfig.MissedEmiMoodPenalty);
            Assert.AreEqual(10, _balanceConfig.MoodCollapseThreshold);
            Assert.AreEqual(1, _balanceConfig.MaxFamilyTimePerMemberPerDay);

            Assert.GreaterOrEqual(_shopDb.Items.Count, 6);
            Assert.LessOrEqual(_shopDb.Items.Count, 8);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (ShopCatalogEntry item in _shopDb.Items)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(item.itemId));
                Assert.IsTrue(ids.Add(item.itemId), $"Duplicate itemId: {item.itemId}");
                Assert.Greater(item.priceUsd, 0.0d);
            }
            Assert.IsTrue(_shopDb.Items.Any(i => i.category == ShopItemCategory.GiftWife));
            Assert.IsTrue(_shopDb.Items.Any(i => i.category == ShopItemCategory.GiftDaughter));
            Assert.IsTrue(_shopDb.Items.Any(i => i.category == ShopItemCategory.HomeUpgrade && i.isOneTime));
        }

        [Test]
        public void SleepToNextMorning_EarlyWeekdayClosesMarketAccurately_AndAutoSleepsAt11PM()
        {
            var session = CreateSession(new SeededRandomSource(42UL), new DateTime(2025, 6, 2)); // Mon
            Assert.AreEqual(75, session.FamilyMood.CombinedMood);

            int marketCloses = 0;
            session.OnMarketClosed += () => marketCloses++;

            // Sleep early at 6:00 AM on a weekday -> must close trading day accurately first!
            SleepRolloverSummary summary = session.SleepToNextMorning();
            Assert.IsNotNull(summary);
            Assert.IsFalse(summary.WasAutoSleep);
            Assert.AreEqual(new DateTime(2025, 6, 3), session.Clock.CurrentDate);
            Assert.AreEqual(2, session.Clock.DayNumber);
            Assert.AreEqual(GameClock.DayStartSeconds, session.Clock.InGameSeconds, 1e-9);
            Assert.AreEqual(1, marketCloses);
            Assert.AreEqual(3, summary.EffectiveMoodDecayApplied);
            Assert.AreEqual(72, session.FamilyMood.Father);
            Assert.AreEqual(72, session.FamilyMood.Wife);
            Assert.AreEqual(72, session.FamilyMood.Daughter);

            foreach (CompanyRuntimeState c in session.PricingEngine.Companies)
            {
                Assert.AreEqual(1, c.DailyClosingHistory.Count,
                    $"Early sleep failed to record DailyClosingHistory for {c.Definition.CompanyId}");
            }

            // Now advance past 11:00 PM curfew via real time -> auto-sleep triggers rollover!
            SleepRolloverSummary autoSummary = null;
            session.Survival.OnSleepRolloverCompleted += s => autoSummary = s;
            session.Clock.SetSpeedMultiplier(4.0d);
            int guard = 0;
            while (session.Clock.DayNumber == 2 && guard++ < 5000)
            {
                session.AdvanceRealTime(2.0d);
            }

            Assert.AreEqual(3, session.Clock.DayNumber);
            Assert.AreEqual(new DateTime(2025, 6, 4), session.Clock.CurrentDate);
            Assert.GreaterOrEqual(session.Clock.InGameSeconds, GameClock.DayStartSeconds);
            Assert.Less(session.Clock.InGameSeconds, GameClock.DayStartSeconds + 600.0d);
            Assert.IsNotNull(autoSummary);
            Assert.IsTrue(autoSummary.WasAutoSleep);
            Assert.AreEqual(69, session.FamilyMood.CombinedMood);
        }

        [Test]
        public void MonthlyBill_FifthOfMonth_FundedAutoDeduct_UnfundedOverduePenaltyAndEviction()
        {
            // Funded case: cash=$3000, pct=0.03 (mid of 0.02..0.04) => bill=$90.00 (clamped [$50, $100])
            var fundedRng = new FixedRandomSource(0.5d);
            var funded = CreateSession(fundedRng, new DateTime(2025, 6, 4));
            funded.Financials.AvailableCash = 3000.00d;

            MonthlyBillEvent billEvt = null;
            funded.Survival.OnBillProcessed += e => billEvt = e;
            funded.SleepToNextMorning(); // -> June 5

            Assert.IsNotNull(billEvt);
            Assert.IsTrue(billEvt.Paid);
            Assert.AreEqual(90.00d, billEvt.BillAmountUsd, 1e-9);
            Assert.AreEqual(2910.00d, funded.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(90.00d, funded.Financials.TotalBillsPaidUsd, 1e-9);
            Assert.AreEqual(0, funded.Financials.MissedBillCount);
            Assert.AreEqual(0, billEvt.MoodPenaltyApplied);

            // Unfunded case: cash=$10 => bill clamped to $50 min => overdue + missed=1 + mood penalty
            var unfunded = CreateSession(new FixedRandomSource(0.5d), new DateTime(2025, 6, 4));
            unfunded.Financials.AvailableCash = 10.00d;
            MonthlyBillEvent missed1 = null;
            unfunded.Survival.OnBillProcessed += e => missed1 = e;
            unfunded.SleepToNextMorning(); // -> June 5

            Assert.IsNotNull(missed1);
            Assert.IsFalse(missed1.Paid);
            Assert.AreEqual(50.00d, missed1.BillAmountUsd, 1e-9);
            Assert.AreEqual(50.00d, unfunded.Financials.OverdueBillAmount, 1e-9);
            Assert.AreEqual(1, unfunded.Financials.MissedBillCount);
            // 75 - 3 daily decay - 8 missed bill penalty = 64
            Assert.AreEqual(64, unfunded.FamilyMood.CombinedMood);
            Assert.AreEqual(RunOutcomeState.Active, unfunded.SurvivalState.RunOutcome);

            // Repaying overdue bill clears overdue & resets missed count
            unfunded.Financials.AvailableCash = 100.00d;
            Assert.IsTrue(unfunded.PayOverdueBill().Success);
            Assert.AreEqual(50.00d, unfunded.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(0.0d, unfunded.Financials.OverdueBillAmount, 1e-9);
            Assert.AreEqual(0, unfunded.Financials.MissedBillCount);

            // Consecutive missed bills trigger Eviction defeat (keep mood healthy to isolate Eviction)
            var evictSession = CreateSession(new FixedRandomSource(0.5d), new DateTime(2025, 6, 4));
            evictSession.Financials.AvailableCash = 0.00d;
            evictSession.Financials.OutstandingLoan = 0.00d; // isolate bill eviction
            while (evictSession.Clock.CurrentDate < new DateTime(2025, 7, 5))
            {
                evictSession.FamilyMood.Father = 80;
                evictSession.FamilyMood.Wife = 80;
                evictSession.FamilyMood.Daughter = 80;
                evictSession.SleepToNextMorning();
            }
            Assert.AreEqual(2, evictSession.Financials.MissedBillCount);
            Assert.AreEqual(RunOutcomeState.Defeat, evictSession.SurvivalState.RunOutcome);
            Assert.AreEqual(DefeatReason.Eviction, evictSession.SurvivalState.DefeatReason);
        }

        [Test]
        public void MonthlyEmi_TwentyFifthOfMonth_FourPercent_UnfundedPenaltyRepayAndDefault()
        {
            // Funded 4% EMI on $10,000 = $400.00 — SDD v1.4 sets pending due state (NO silent auto-deduction)
            var funded = CreateSession(new FixedRandomSource(0.5d), new DateTime(2025, 6, 24));
            funded.Financials.AvailableCash = 1000.00d;
            funded.Financials.OutstandingLoan = 10000.00d;
            MonthlyLoanPaymentDueEvent dueEvt = null;
            funded.OnMonthlyLoanPaymentDue += e => dueEvt = e;

            funded.SleepToNextMorning(); // -> June 25
            Assert.IsNotNull(dueEvt);
            Assert.IsTrue(funded.SurvivalState.IsMonthlyLoanPaymentDue);
            Assert.AreEqual(400.00d, dueEvt.MinimumEmiDueUsd, 1e-9);
            Assert.AreEqual(1000.00d, funded.Financials.AvailableCash, 1e-9, "25th must not silently auto-deduct cash.");

            MonthlyLoanPaymentResult paidRes = funded.ConfirmMonthlyLoanPayment(400.00d);
            Assert.IsTrue(paidRes.Success);
            Assert.AreEqual(600.00d, funded.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(400.00d, funded.Financials.TotalEmiPaidUsd, 1e-9);
            Assert.AreEqual(0, funded.Financials.MissedEmiCount);
            Assert.IsFalse(funded.SurvivalState.IsMonthlyLoanPaymentDue);

            // Unfunded 4% EMI -> Defer capitalizes interest & increments missed strikes; confirming next month resets strikes
            var unfunded = CreateSession(new FixedRandomSource(0.5d), new DateTime(2025, 6, 24));
            unfunded.Financials.AvailableCash = 50.00d;
            unfunded.Financials.OutstandingLoan = 10000.00d;
            unfunded.SleepToNextMorning(); // -> June 25
            Assert.IsFalse(unfunded.ConfirmMonthlyLoanPayment(400.00d).Success);

            MonthlyLoanPaymentResult defRes = unfunded.DeferMonthlyLoanPayment();
            Assert.IsTrue(defRes.Success);
            Assert.IsTrue(defRes.WasDeferred);
            Assert.AreEqual(10400.00d, unfunded.Financials.OutstandingLoan, 1e-9);
            Assert.AreEqual(1, unfunded.Financials.MissedEmiCount);
            Assert.AreEqual(RunOutcomeState.Active, unfunded.SurvivalState.RunOutcome);

            // Four consecutive deferred EMIs trigger LoanDefault defeat (keep mood healthy & bills reset to isolate LoanDefault)
            var defSession = CreateSession(new FixedRandomSource(0.5d), new DateTime(2025, 6, 24));
            defSession.Financials.AvailableCash = 0.00d;
            defSession.Financials.OutstandingLoan = 10000.00d;
            int deferredCount = 0;
            while (deferredCount < 4 && defSession.Clock.CurrentDate < new DateTime(2025, 11, 1))
            {
                defSession.Financials.AvailableCash = 0.00d;
                defSession.FamilyMood.Father = 80;
                defSession.FamilyMood.Wife = 80;
                defSession.FamilyMood.Daughter = 80;
                defSession.SleepToNextMorning();
                if (defSession.Clock.CurrentDate.Day == 5)
                {
                    defSession.Financials.MissedBillCount = 0;
                    defSession.SurvivalState.RunOutcome = RunOutcomeState.Active;
                    defSession.SurvivalState.DefeatReason = DefeatReason.None;
                }
                if (defSession.SurvivalState.IsMonthlyLoanPaymentDue)
                {
                    Assert.IsTrue(defSession.DeferMonthlyLoanPayment().Success);
                    deferredCount++;
                }
            }
            Assert.AreEqual(4, deferredCount);
            Assert.AreEqual(4, defSession.Financials.MissedEmiCount);
            Assert.AreEqual(RunOutcomeState.Defeat, defSession.SurvivalState.RunOutcome);
            Assert.AreEqual(DefeatReason.LoanDefault, defSession.SurvivalState.DefeatReason);
        }

        [Test]
        public void RepayLoanPrincipal_ValidatesGuards_AndTriggersVictoryAtZero()
        {
            var session = CreateSession(new SeededRandomSource(11UL));
            session.Financials.AvailableCash = 12000.00d;
            session.Financials.OutstandingLoan = 10000.00d;

            RunSummarySnapshot outcomeSnap = null;
            session.Survival.OnRunOutcomeChanged += s => outcomeSnap = s;

            Assert.IsFalse(session.RepayLoanPrincipal(0.0d).Success);
            Assert.IsFalse(session.RepayLoanPrincipal(-100.0d).Success);
            Assert.IsFalse(session.RepayLoanPrincipal(10001.0d).Success);

            Assert.IsTrue(session.RepayLoanPrincipal(4000.0d).Success);
            Assert.AreEqual(8000.00d, session.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(6000.00d, session.Financials.OutstandingLoan, 1e-9);
            Assert.AreEqual(4000.00d, session.Financials.TotalLoanPrincipalRepaidUsd, 1e-9);
            Assert.AreEqual(RunOutcomeState.Active, session.SurvivalState.RunOutcome);

            Assert.IsTrue(session.RepayLoanPrincipal(6000.0d).Success);
            Assert.AreEqual(2000.00d, session.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(0.00d, session.Financials.OutstandingLoan, 1e-9);
            Assert.AreEqual(10000.00d, session.Financials.TotalLoanPrincipalRepaidUsd, 1e-9);
            Assert.AreEqual(RunOutcomeState.VictoryLoanPaidOff, session.SurvivalState.RunOutcome);
            Assert.IsNotNull(outcomeSnap);
            Assert.AreEqual(RunOutcomeState.VictoryLoanPaidOff, outcomeSnap.Outcome);
        }

        [Test]
        public void PassTimeWithFamily_AdvancesClock_BoostsMood_AndEnforcesDailySpamCap()
        {
            var session = CreateSession(new SeededRandomSource(7UL));
            session.FamilyMood.Father = 60;
            session.FamilyMood.Wife = 60;
            session.FamilyMood.Daughter = 60;

            double startSec = session.Clock.InGameSeconds; // 6:00 AM
            HouseholdActionResult firstWife = session.PassTimeWithFamily(FamilyMember.Wife, 60);
            Assert.IsTrue(firstWife.Success);
            Assert.AreEqual(startSec + 3600.0d, session.Clock.InGameSeconds, 1e-9);
            Assert.AreEqual(65, session.FamilyMood.Wife);
            Assert.AreEqual(65, session.FamilyMood.Father);
            Assert.AreEqual(60, session.FamilyMood.Daughter);

            // Second attempt on same day for Wife must be blocked (anti-spam cap)
            Assert.IsFalse(session.PassTimeWithFamily(FamilyMember.Wife, 60).Success);

            // Daughter is still available on same day
            Assert.IsTrue(session.PassTimeWithFamily(FamilyMember.Daughter, 60).Success);
            Assert.AreEqual(65, session.FamilyMood.Daughter);
            Assert.AreEqual(70, session.FamilyMood.Father);

            // Clock advance caps at 11:00 PM curfew without auto-rolling
            session.Clock.AdvanceInGameSeconds(GameClock.DayEndSeconds - 1800.0d - session.Clock.InGameSeconds, allowAutoRollover: false);
            Assert.IsTrue(session.PassTimeWithFamily(FamilyMember.Father, 60).Success);
            Assert.AreEqual(GameClock.DayEndSeconds, session.Clock.InGameSeconds, 1e-9);
            Assert.AreEqual(1, session.Clock.DayNumber);

            // Next morning resets daily family time counters
            session.SleepToNextMorning();
            Assert.AreEqual(2, session.Clock.DayNumber);
            Assert.IsTrue(session.PassTimeWithFamily(FamilyMember.Wife, 60).Success);
        }

        [Test]
        public void PurchaseShopItem_ValidatesCash_OneTimeGuard_AndComfortDecayReduction()
        {
            var session = CreateSession(new SeededRandomSource(19UL));
            session.Financials.AvailableCash = 500.00d;
            session.FamilyMood.Father = 50;
            session.FamilyMood.Wife = 50;
            session.FamilyMood.Daughter = 50;

            // Unknown item fails
            Assert.IsFalse(session.PurchaseShopItem("does_not_exist").Success);

            // Repeatable gift succeeds twice
            Assert.IsTrue(session.PurchaseShopItem("gift_daughter_stickers").Success);
            Assert.IsTrue(session.PurchaseShopItem("gift_daughter_stickers").Success);
            Assert.AreEqual(470.00d, session.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(62, session.FamilyMood.Daughter);

            // One-time upgrade succeeds once, blocks duplicate
            Assert.IsTrue(session.PurchaseShopItem("upgrade_reading_lamp").Success);
            Assert.AreEqual(350.00d, session.Financials.AvailableCash, 1e-9);
            Assert.IsTrue(session.SurvivalState.OwnsItem("upgrade_reading_lamp"));
            Assert.IsFalse(session.PurchaseShopItem("upgrade_reading_lamp").Success);

            // Daily decay reduced by 1 (3 -> 2)
            int wifeBeforeSleep = session.FamilyMood.Wife;
            SleepRolloverSummary summary = session.SleepToNextMorning();
            Assert.AreEqual(2, summary.EffectiveMoodDecayApplied);
            Assert.AreEqual(wifeBeforeSleep - 2, session.FamilyMood.Wife);

            // Insufficient cash guard
            session.Financials.AvailableCash = 10.00d;
            Assert.IsFalse(session.PurchaseShopItem("upgrade_smart_tv").Success);
        }

        [Test]
        public void MoodCollapse_TriggersDefeatWhenCombinedMoodReachesThreshold()
        {
            var session = CreateSession(new SeededRandomSource(33UL));
            session.FamilyMood.Father = 12;
            session.FamilyMood.Wife = 12;
            session.FamilyMood.Daughter = 12;

            session.SleepToNextMorning(); // 12 - 3 = 9 <= 10 threshold
            Assert.AreEqual(9, session.FamilyMood.CombinedMood);
            Assert.AreEqual(RunOutcomeState.Defeat, session.SurvivalState.RunOutcome);
            Assert.AreEqual(DefeatReason.FamilyMoodCollapse, session.SurvivalState.DefeatReason);
        }

        [Test]
        public void FullMonthSurvivalLoop_AndMidDaySaveLoadRoundTrip()
        {
            var session = CreateSession(new SeededRandomSource(2025UL), new DateTime(2025, 6, 2));
            session.Financials.AvailableCash = 10000.00d;

            bool demoMilestoneFired = false;
            int billsProcessed = 0;
            int emisProcessed = 0;
            int dividendsFired = 0;
            session.Survival.OnDemoMilestoneReached += _ => demoMilestoneFired = true;
            session.Survival.OnBillProcessed += _ => billsProcessed++;
            session.Survival.OnEmiProcessed += _ => emisProcessed++;
            session.OnDividendsPaid += _ => dividendsFired++;

            Assert.IsTrue(session.SkipToMarketOpen());
            CompanyRuntimeState safe = session.PricingEngine.Companies.First(c => c.Definition.RiskTier == RiskTier.Safe);
            Assert.IsTrue(session.BuyShares(safe.Definition.CompanyId, 10).Success);
            Assert.IsTrue(session.PurchaseShopItem("upgrade_reading_lamp").Success);
            Assert.IsTrue(session.PassTimeWithFamily(FamilyMember.Wife, 60).Success);

            // Save mid-day and restore into a brand-new session
            string json = session.ExportSaveJson(prettyPrint: true);
            var loaded = CreateSession(new SeededRandomSource(999UL), new DateTime(2025, 1, 1), start: false);
            loaded.LoadFromSaveJson(json);

            Assert.IsTrue(loaded.SurvivalState.OwnsItem("upgrade_reading_lamp"));
            Assert.AreEqual(1, loaded.SurvivalState.WifeUsesToday);
            Assert.AreEqual(session.Financials.AvailableCash, loaded.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(session.FamilyMood.Wife, loaded.FamilyMood.Wife);
            Assert.AreEqual(session.Clock.InGameSeconds, loaded.Clock.InGameSeconds, 1e-9);

            // Run original across Month 1 into July 2 (crosses June 5 bill, June 25 interactive EMI, July 1 dividends + DemoCompleted)
            while (session.Clock.CurrentDate < new DateTime(2025, 7, 2))
            {
                session.SleepToNextMorning();
                if (session.SurvivalState.IsMonthlyLoanPaymentDue)
                {
                    Assert.IsTrue(session.ConfirmMonthlyLoanPayment(session.SurvivalState.PendingLoanMinimumEmi).Success);
                }
            }

            Assert.AreEqual(1, billsProcessed, "Expected June 5 bill to fire once.");
            Assert.AreEqual(1, emisProcessed, "Expected June 25 EMI to fire once.");
            Assert.AreEqual(1, dividendsFired, "Expected July 1 dividends to fire once.");
            Assert.IsTrue(demoMilestoneFired, "Expected DemoMilestoneReached on July 1.");
            Assert.AreEqual(RunOutcomeState.DemoCompleted, session.SurvivalState.RunOutcome);
            Assert.Greater(session.Financials.TotalDividendsEarnedUsd, 0.0d);
            Assert.Greater(session.Financials.TotalBillsPaidUsd, 0.0d);
            Assert.Greater(session.Financials.TotalEmiPaidUsd, 0.0d);

            // Phase 1 backward compatibility: JSON missing new survival fields still loads safely
            string legacyJson = "{\"schemaVersion\":1,\"availableCash\":4500,\"outstandingLoan\":9000,\"missedEmiCount\":0,\"missedBillCount\":0,\"familyMood\":{\"father\":70,\"wife\":72,\"daughter\":74},\"rngState\":\"123\",\"clock\":{\"currentDateIso\":\"2025-06-03\",\"dayNumber\":2,\"inGameSeconds\":21600,\"speedMultiplier\":1,\"isPaused\":false,\"marketOpenedToday\":false,\"marketClosedToday\":false,\"nextPricingTickSeconds\":36068,\"lastRecordedHour\":9},\"news\":{},\"companies\":[],\"holdings\":[]}";
            var fromLegacy = CreateSession(new SeededRandomSource(1UL), start: false);
            fromLegacy.LoadFromSaveJson(legacyJson);
            Assert.AreEqual(4500.00d, fromLegacy.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(9000.00d, fromLegacy.Financials.OutstandingLoan, 1e-9);
            Assert.AreEqual(0.0d, fromLegacy.Financials.OverdueBillAmount, 1e-9);
            Assert.AreEqual(RunOutcomeState.Active, fromLegacy.SurvivalState.RunOutcome);
            Assert.AreEqual(0, fromLegacy.SurvivalState.PurchasedItemIds.Count);
        }

        private sealed class FixedRandomSource : IRandomSource
        {
            private readonly double _value;

            public FixedRandomSource(double value)
            {
                _value = value;
            }

            public double NextDouble() => _value;
            public double NextRange(double minInclusive, double maxInclusive) => minInclusive + _value * (maxInclusive - minInclusive);
            public int NextInt(int minInclusive, int maxExclusive) => minInclusive;
        }
    }
}
