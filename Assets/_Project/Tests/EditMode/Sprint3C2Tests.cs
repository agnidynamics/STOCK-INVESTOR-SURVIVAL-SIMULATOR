using System;
using NUnit.Framework;
using StockSim.Core.Clock;
using StockSim.Core.Household;
using StockSim.Core.Market;
using StockSim.Data;
using UnityEditor;

namespace StockSim.Tests.EditMode
{
    public sealed class Sprint3C2Tests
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

        private MarketSimulationSession CreateSession(DateTime startDate, ulong seed = 3201UL)
        {
            return new MarketSimulationSession(
                _balanceConfig.ToCoreSettings(),
                _companyDb.ToCoreDefinitions(),
                _newsDb.ToCoreMorningEntries(),
                _newsDb.ToCoreBreakingEntries(),
                new SeededRandomSource(seed),
                startDate,
                startInitialDay: true,
                shopCatalog: null,
                catalystTemplates: _newsDb.ToCoreCatalystTemplates(),
                macroNews: _newsDb.ToCoreMacroEntries());
        }

        [Test]
        public void TwentyFifthRollover_DoesNotAutoDeduct_SupportsExtraPrincipal_AndPayFullLoanVictory()
        {
            var session = CreateSession(new DateTime(2025, 6, 24));
            session.Financials.AvailableCash = 5000.00d;
            session.Financials.OutstandingLoan = 10000.00d;
            session.Financials.MissedEmiCount = 2;

            MonthlyLoanPaymentDueEvent dueEvt = null;
            session.OnMonthlyLoanPaymentDue += e => dueEvt = e;

            session.SleepToNextMorning(); // -> June 25
            Assert.IsNotNull(dueEvt);
            Assert.IsTrue(session.SurvivalState.IsMonthlyLoanPaymentDue);
            Assert.AreEqual(400.00d, session.SurvivalState.PendingLoanMinimumEmi, 1e-9);
            Assert.AreEqual(5000.00d, session.Financials.AvailableCash, 1e-9, "Cash must NOT be silently deducted.");
            Assert.AreEqual(10000.00d, session.Financials.OutstandingLoan, 1e-9);

            // Reject below min EMI
            Assert.IsFalse(session.ConfirmMonthlyLoanPayment(350.00d).Success);

            // Pay $900 ($400 interest + $500 extra principal) -> resets missed strikes to 0
            MonthlyLoanPaymentResult res = session.ConfirmMonthlyLoanPayment(900.00d);
            Assert.IsTrue(res.Success);
            Assert.IsFalse(res.WasDeferred);
            Assert.AreEqual(400.00d, res.InterestPaidUsd, 1e-9);
            Assert.AreEqual(500.00d, res.ExtraPrincipalPaidUsd, 1e-9);
            Assert.AreEqual(4100.00d, session.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(9500.00d, session.Financials.OutstandingLoan, 1e-9);
            Assert.AreEqual(0, session.Financials.MissedEmiCount);
            Assert.IsFalse(session.SurvivalState.IsMonthlyLoanPaymentDue);

            // Pay off in full on next 25th -> VictoryLoanPaidOff
            var victorySession = CreateSession(new DateTime(2025, 6, 24));
            victorySession.Financials.AvailableCash = 12000.00d;
            victorySession.Financials.OutstandingLoan = 10000.00d;
            victorySession.SleepToNextMorning();
            MonthlyLoanPaymentResult payoff = victorySession.ConfirmMonthlyLoanPayment(10400.00d);
            Assert.IsTrue(payoff.Success);
            Assert.AreEqual(1600.00d, victorySession.Financials.AvailableCash, 1e-9);
            Assert.AreEqual(0.0d, victorySession.Financials.OutstandingLoan, 1e-9);
            Assert.AreEqual(RunOutcomeState.VictoryLoanPaidOff, victorySession.SurvivalState.RunOutcome);
        }

        [Test]
        public void DeferMonthlyLoanPayment_CapitalizesInterest_AndTriggersDefaultAtFourthStrike()
        {
            var session = CreateSession(new DateTime(2025, 6, 24));
            session.Financials.AvailableCash = 100.00d;
            session.Financials.OutstandingLoan = 10000.00d;

            double expectedLoan = 10000.00d;
            for (int strike = 1; strike <= 4; strike++)
            {
                session.FamilyMood.Father = 90;
                session.FamilyMood.Wife = 90;
                session.FamilyMood.Daughter = 90;
                session.Financials.MissedBillCount = 0;

                while (!session.SurvivalState.IsMonthlyLoanPaymentDue)
                {
                    session.FamilyMood.Father = 90;
                    session.FamilyMood.Wife = 90;
                    session.FamilyMood.Daughter = 90;
                    session.SleepToNextMorning();
                    if (session.Clock.CurrentDate.Day == 5)
                    {
                        session.Financials.MissedBillCount = 0;
                        session.SurvivalState.RunOutcome = RunOutcomeState.Active;
                        session.SurvivalState.DefeatReason = DefeatReason.None;
                    }
                }

                double interest = MathUtil.Round2(expectedLoan * 0.04d);
                Assert.AreEqual(interest, session.SurvivalState.PendingLoanMinimumEmi, 1e-9);

                MonthlyLoanPaymentResult defRes = session.DeferMonthlyLoanPayment();
                Assert.IsTrue(defRes.Success);
                Assert.IsTrue(defRes.WasDeferred);
                expectedLoan = MathUtil.Round2(expectedLoan + interest);
                Assert.AreEqual(expectedLoan, session.Financials.OutstandingLoan, 1e-9);
                Assert.AreEqual(strike, session.Financials.MissedEmiCount);

                if (strike < 4)
                {
                    Assert.AreEqual(RunOutcomeState.Active, session.SurvivalState.RunOutcome);
                }
                else
                {
                    Assert.AreEqual(RunOutcomeState.Defeat, session.SurvivalState.RunOutcome);
                    Assert.AreEqual(DefeatReason.LoanDefault, session.SurvivalState.DefeatReason);
                }
            }
        }

        [Test]
        public void QualityTime_OnePersonPerDay_Dynamic1HrTrading_3HrsNonTrading_AndInterruptUnblocked()
        {
            // 1. Weekday non-trading morning (7:00 AM) -> 3 hrs
            var morning = CreateSession(new DateTime(2025, 6, 2)); // Monday
            morning.AdvanceClockBySeconds(3600.0d, allowAutoRollover: false); // 7:00 AM
            Assert.AreEqual(180, morning.Survival.GetQualityTimeDurationMinutes(true, morning.Clock.InGameSeconds));
            Assert.IsTrue(morning.SpendTimeWithWife().Success);
            Assert.AreEqual(10 * 3600.0d, morning.Clock.InGameSeconds, 1e-6); // 7 AM + 3 hrs = 10 AM
            Assert.IsTrue(morning.SurvivalState.DailyQualityTimeUsed);
            HouseholdActionResult blockedDaughter = morning.PlayWithDaughter();
            Assert.IsFalse(blockedDaughter.Success);
            StringAssert.Contains("Already spent quality time today", blockedDaughter.Message);

            // Emergency Daughter <55% interruption MUST stay unblocked even when DailyQualityTimeUsed == true
            morning.FamilyMood.Daughter = 45;
            DaughterInterruptionEvent interrupt = morning.TriggerDaughterInterruptionCheckNow();
            Assert.IsNotNull(interrupt);
            Assert.IsTrue(morning.ResolveDaughterInterruption(DaughterInterruptionChoice.Hug).Success);

            // 2. Weekday trading hours (11:00 AM) -> 1 hr; Daughter locks Wife
            var trading = CreateSession(new DateTime(2025, 6, 2)); // Monday
            Assert.IsTrue(trading.SkipToMarketOpen()); // 10:00 AM
            trading.AdvanceClockBySeconds(3600.0d, allowAutoRollover: false); // 11:00 AM
            Assert.AreEqual(60, trading.Survival.GetQualityTimeDurationMinutes(true, trading.Clock.InGameSeconds));
            Assert.IsTrue(trading.PlayWithDaughter().Success);
            Assert.AreEqual(12 * 3600.0d, trading.Clock.InGameSeconds, 1e-6); // 11 AM + 1 hr = 12 PM
            Assert.IsFalse(trading.SpendTimeWithWife().Success);

            // 3. Weekday after close (4:30 PM) -> 3 hrs
            var evening = CreateSession(new DateTime(2025, 6, 2));
            evening.AdvanceClockBySeconds(59400.0d - evening.Clock.InGameSeconds, allowAutoRollover: false);
            Assert.AreEqual(180, evening.Survival.GetQualityTimeDurationMinutes(true, evening.Clock.InGameSeconds));

            // 4. Weekend (Saturday 11:00 AM) -> 3 hrs
            var weekend = CreateSession(new DateTime(2025, 6, 7)); // Saturday
            weekend.AdvanceClockBySeconds(11 * 3600.0d - weekend.Clock.InGameSeconds, allowAutoRollover: false);
            Assert.AreEqual(180, weekend.Survival.GetQualityTimeDurationMinutes(false, weekend.Clock.InGameSeconds));
            Assert.IsTrue(weekend.SpendTimeWithWife().Success);
            Assert.AreEqual(14 * 3600.0d, weekend.Clock.InGameSeconds, 1e-6);
        }

        [Test]
        public void SchemaV4_SaveLoadRoundTrip_PreservesLoanDueAndDailyQualityTime_AndLoadsV3Cleanly()
        {
            var session = CreateSession(new DateTime(2025, 6, 24));
            session.SleepToNextMorning(); // -> June 25 sets IsMonthlyLoanPaymentDue = true, PendingLoanMinimumEmi = $400
            Assert.IsTrue(session.SurvivalState.IsMonthlyLoanPaymentDue);
            Assert.IsTrue(session.SpendTimeWithWife().Success);
            Assert.IsTrue(session.SurvivalState.DailyQualityTimeUsed);

            string json = session.ExportSaveJson(prettyPrint: true);
            StringAssert.Contains("\"isMonthlyLoanPaymentDue\": true", json);
            StringAssert.Contains("\"pendingLoanMinimumEmi\": 400", json);
            StringAssert.Contains("\"dailyQualityTimeUsed\": true", json);

            var loaded = CreateSession(new DateTime(2025, 6, 2), seed: 999UL);
            loaded.LoadFromSaveJson(json);
            Assert.IsTrue(loaded.SurvivalState.IsMonthlyLoanPaymentDue);
            Assert.AreEqual(400.00d, loaded.SurvivalState.PendingLoanMinimumEmi, 1e-9);
            Assert.IsTrue(loaded.SurvivalState.DailyQualityTimeUsed);
            Assert.IsFalse(loaded.PlayWithDaughter().Success);

            // Legacy v3 JSON missing Sprint 3C-2 fields loads cleanly with defaults
            string v3Json = "{\"schemaVersion\":3,\"availableCash\":4000,\"outstandingLoan\":9500,\"familyMood\":{\"father\":75,\"wife\":75,\"daughter\":75},\"rngState\":\"42\",\"clock\":{\"currentDateIso\":\"2025-06-10\",\"dayNumber\":9,\"inGameSeconds\":21600,\"speedMultiplier\":1,\"isPaused\":false,\"marketOpenedToday\":false,\"marketClosedToday\":false,\"nextPricingTickSeconds\":36068,\"lastRecordedHour\":9},\"news\":{},\"companies\":[],\"holdings\":[]}";
            var fromV3 = CreateSession(new DateTime(2025, 6, 2), seed: 7UL);
            fromV3.LoadFromSaveJson(v3Json);
            Assert.IsFalse(fromV3.SurvivalState.IsMonthlyLoanPaymentDue);
            Assert.AreEqual(0.0d, fromV3.SurvivalState.PendingLoanMinimumEmi, 1e-9);
            Assert.IsFalse(fromV3.SurvivalState.DailyQualityTimeUsed);
        }
    }
}
