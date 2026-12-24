using System;
using System.Collections.Generic;
using StockSim.Core.Market;
using StockSim.Core.Portfolio;

namespace StockSim.Core.Household
{
    public enum FamilyMember
    {
        Father = 0,
        Wife = 1,
        Daughter = 2
    }

    public enum ShopItemCategory
    {
        GiftWife = 0,
        GiftDaughter = 1,
        HomeUpgrade = 2
    }

    public enum RunOutcomeState
    {
        Active = 0,
        DemoCompleted = 1,
        VictoryLoanPaidOff = 2,
        Defeat = 3
    }

    public enum DefeatReason
    {
        None = 0,
        Eviction = 1,
        LoanDefault = 2,
        FamilyMoodCollapse = 3
    }

    public enum WeekendOutingTier
    {
        ParkAndIceCream = 0,
        MovieAndDinner = 1,
        ShoppingMallAndTreat = 2
    }

    public enum DaughterInterruptionChoice
    {
        BuyToy = 0,
        Hug = 1,
        Play = 2
    }

    public sealed class DaughterInterruptionEvent
    {
        public int DaughterMood { get; }
        public int DayNumber { get; }
        public double InGameSeconds { get; }
        public string RequestMessage { get; }

        public DaughterInterruptionEvent(int daughterMood, int dayNumber, double inGameSeconds, string requestMessage)
        {
            DaughterMood = daughterMood;
            DayNumber = dayNumber;
            InGameSeconds = inGameSeconds;
            RequestMessage = requestMessage ?? "Daddy, can we play? Or can you buy me a toy?";
        }
    }

    public sealed class DaughterInterruptionResolutionResult
    {
        public bool Success { get; }
        public string Message { get; }
        public DaughterInterruptionChoice Choice { get; }
        public double CostUsd { get; }
        public int MinutesElapsed { get; }
        public int MoodDelta { get; }
        public double CalmHoursApplied { get; }

        public DaughterInterruptionResolutionResult(
            bool success,
            string message,
            DaughterInterruptionChoice choice,
            double costUsd = 0.0d,
            int minutesElapsed = 0,
            int moodDelta = 0,
            double calmHoursApplied = 0.0d)
        {
            Success = success;
            Message = message ?? string.Empty;
            Choice = choice;
            CostUsd = MathUtil.Round2(Math.Max(0.0d, costUsd));
            MinutesElapsed = Math.Max(0, minutesElapsed);
            MoodDelta = moodDelta;
            CalmHoursApplied = Math.Max(0.0d, calmHoursApplied);
        }
    }

    public sealed class WeekendOutingDefinition
    {
        public WeekendOutingTier Tier { get; }
        public string DisplayName { get; }
        public string Summary { get; }
        public double CostUsd { get; }
        public int FatherBoost { get; }
        public int WifeBoost { get; }
        public int DaughterBoost { get; }

        public WeekendOutingDefinition(
            WeekendOutingTier tier,
            string displayName,
            string summary,
            double costUsd,
            int fatherBoost,
            int wifeBoost,
            int daughterBoost)
        {
            Tier = tier;
            DisplayName = displayName ?? string.Empty;
            Summary = summary ?? string.Empty;
            CostUsd = MathUtil.Round2(Math.Max(0.0d, costUsd));
            FatherBoost = fatherBoost;
            WifeBoost = wifeBoost;
            DaughterBoost = daughterBoost;
        }
    }

    public sealed class WeekendOutingResult
    {
        public bool Success { get; }
        public string Message { get; }
        public WeekendOutingTier Tier { get; }
        public double CostUsd { get; }
        public int FatherDelta { get; }
        public int WifeDelta { get; }
        public int DaughterDelta { get; }
        public int SelectedPhotoIndex { get; }
        public SleepRolloverSummary RolloverSummary { get; set; }

        public WeekendOutingResult(
            bool success,
            string message,
            WeekendOutingTier tier,
            double costUsd = 0.0d,
            int fatherDelta = 0,
            int wifeDelta = 0,
            int daughterDelta = 0,
            int selectedPhotoIndex = 0,
            SleepRolloverSummary rolloverSummary = null)
        {
            Success = success;
            Message = message ?? string.Empty;
            Tier = tier;
            CostUsd = MathUtil.Round2(costUsd);
            FatherDelta = fatherDelta;
            WifeDelta = wifeDelta;
            DaughterDelta = daughterDelta;
            SelectedPhotoIndex = selectedPhotoIndex;
            RolloverSummary = rolloverSummary;
        }
    }

    public sealed class ShopItemDefinition
    {
        public string ItemId { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public ShopItemCategory Category { get; }
        public double PriceUsd { get; }
        public bool IsOneTime { get; }
        public int FatherMoodBoost { get; }
        public int WifeMoodBoost { get; }
        public int DaughterMoodBoost { get; }
        public int DailyMoodDecayReduction { get; }

        public ShopItemDefinition(
            string itemId,
            string displayName,
            string description,
            ShopItemCategory category,
            double priceUsd,
            bool isOneTime,
            int fatherMoodBoost = 0,
            int wifeMoodBoost = 0,
            int daughterMoodBoost = 0,
            int dailyMoodDecayReduction = 0)
        {
            ItemId = itemId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Category = category;
            PriceUsd = MathUtil.Round2(Math.Max(0.0d, priceUsd));
            IsOneTime = isOneTime;
            FatherMoodBoost = fatherMoodBoost;
            WifeMoodBoost = wifeMoodBoost;
            DaughterMoodBoost = daughterMoodBoost;
            DailyMoodDecayReduction = Math.Max(0, dailyMoodDecayReduction);
        }
    }

    public sealed class HouseholdActionResult
    {
        public bool Success { get; }
        public string Message { get; }
        public double AmountUsd { get; }

        public HouseholdActionResult(bool success, string message, double amountUsd = 0.0d)
        {
            Success = success;
            Message = message ?? string.Empty;
            AmountUsd = MathUtil.Round2(amountUsd);
        }
    }

    public sealed class MonthlyBillEvent
    {
        public DateTime Date { get; }
        public double BillAmountUsd { get; }
        public bool Paid { get; }
        public double OverdueTotalUsd { get; }
        public int ConsecutiveMissedBills { get; }
        public int MoodPenaltyApplied { get; }

        public MonthlyBillEvent(
            DateTime date,
            double billAmountUsd,
            bool paid,
            double overdueTotalUsd,
            int consecutiveMissedBills,
            int moodPenaltyApplied)
        {
            Date = date.Date;
            BillAmountUsd = MathUtil.Round2(billAmountUsd);
            Paid = paid;
            OverdueTotalUsd = MathUtil.Round2(overdueTotalUsd);
            ConsecutiveMissedBills = Math.Max(0, consecutiveMissedBills);
            MoodPenaltyApplied = Math.Max(0, moodPenaltyApplied);
        }
    }

    public sealed class MonthlyEmiEvent
    {
        public DateTime Date { get; }
        public double EmiAmountUsd { get; }
        public double RemainingLoanUsd { get; }
        public bool Paid { get; }
        public double OverdueTotalUsd { get; }
        public int ConsecutiveMissedEmis { get; }
        public int MoodPenaltyApplied { get; }

        public MonthlyEmiEvent(
            DateTime date,
            double emiAmountUsd,
            double remainingLoanUsd,
            bool paid,
            double overdueTotalUsd,
            int consecutiveMissedEmis,
            int moodPenaltyApplied)
        {
            Date = date.Date;
            EmiAmountUsd = MathUtil.Round2(emiAmountUsd);
            RemainingLoanUsd = MathUtil.Round2(remainingLoanUsd);
            Paid = paid;
            OverdueTotalUsd = MathUtil.Round2(overdueTotalUsd);
            ConsecutiveMissedEmis = Math.Max(0, consecutiveMissedEmis);
            MoodPenaltyApplied = Math.Max(0, moodPenaltyApplied);
        }
    }

    public sealed class MonthlyLoanPaymentDueEvent
    {
        public DateTime Date { get; }
        public double OutstandingLoanUsd { get; }
        public double MinimumEmiDueUsd { get; }
        public double InterestRate { get; }
        public int ConsecutiveMissedEmis { get; }
        public int MaxMissedEmisBeforeDefeat { get; }

        public MonthlyLoanPaymentDueEvent(
            DateTime date,
            double outstandingLoanUsd,
            double minimumEmiDueUsd,
            double interestRate,
            int consecutiveMissedEmis,
            int maxMissedEmisBeforeDefeat)
        {
            Date = date.Date;
            OutstandingLoanUsd = MathUtil.Round2(Math.Max(0.0d, outstandingLoanUsd));
            MinimumEmiDueUsd = MathUtil.Round2(Math.Max(0.0d, minimumEmiDueUsd));
            InterestRate = Math.Max(0.0d, interestRate);
            ConsecutiveMissedEmis = Math.Max(0, consecutiveMissedEmis);
            MaxMissedEmisBeforeDefeat = Math.Max(1, maxMissedEmisBeforeDefeat);
        }
    }

    public sealed class MonthlyLoanPaymentResult
    {
        public bool Success { get; }
        public bool WasDeferred { get; }
        public string Message { get; }
        public double TotalPaidUsd { get; }
        public double InterestPaidUsd { get; }
        public double ExtraPrincipalPaidUsd { get; }
        public double CapitalizedInterestUsd { get; }
        public double NewCashUsd { get; }
        public double NewRemainingLoanUsd { get; }
        public int ConsecutiveMissedEmis { get; }
        public RunOutcomeState RunOutcome { get; }
        public DefeatReason DefeatReason { get; }

        public MonthlyLoanPaymentResult(
            bool success,
            bool wasDeferred,
            string message,
            double totalPaidUsd = 0.0d,
            double interestPaidUsd = 0.0d,
            double extraPrincipalPaidUsd = 0.0d,
            double capitalizedInterestUsd = 0.0d,
            double newCashUsd = 0.0d,
            double newRemainingLoanUsd = 0.0d,
            int consecutiveMissedEmis = 0,
            RunOutcomeState runOutcome = RunOutcomeState.Active,
            DefeatReason defeatReason = DefeatReason.None)
        {
            Success = success;
            WasDeferred = wasDeferred;
            Message = message ?? string.Empty;
            TotalPaidUsd = MathUtil.Round2(Math.Max(0.0d, totalPaidUsd));
            InterestPaidUsd = MathUtil.Round2(Math.Max(0.0d, interestPaidUsd));
            ExtraPrincipalPaidUsd = MathUtil.Round2(Math.Max(0.0d, extraPrincipalPaidUsd));
            CapitalizedInterestUsd = MathUtil.Round2(Math.Max(0.0d, capitalizedInterestUsd));
            NewCashUsd = MathUtil.Round2(Math.Max(0.0d, newCashUsd));
            NewRemainingLoanUsd = MathUtil.Round2(Math.Max(0.0d, newRemainingLoanUsd));
            ConsecutiveMissedEmis = Math.Max(0, consecutiveMissedEmis);
            RunOutcome = runOutcome;
            DefeatReason = defeatReason;
        }
    }

    public sealed class SleepRolloverSummary
    {
        public DateTime NewDate { get; }
        public int NewDayNumber { get; }
        public bool WasAutoSleep { get; }
        public int EffectiveMoodDecayApplied { get; }
        public DividendPayoutSummary Dividends { get; }
        public MonthlyBillEvent BillEvent { get; }
        public MonthlyEmiEvent EmiEvent { get; }
        public MonthlyLoanPaymentDueEvent LoanPaymentDueEvent { get; }
        public bool TriggeredDemoMilestone { get; }
        public RunOutcomeState RunOutcome { get; }
        public DefeatReason DefeatReason { get; }

        public SleepRolloverSummary(
            DateTime newDate,
            int newDayNumber,
            bool wasAutoSleep,
            int effectiveMoodDecayApplied,
            DividendPayoutSummary dividends,
            MonthlyBillEvent billEvent,
            MonthlyEmiEvent emiEvent,
            bool triggeredDemoMilestone,
            RunOutcomeState runOutcome,
            DefeatReason defeatReason,
            MonthlyLoanPaymentDueEvent loanPaymentDueEvent = null)
        {
            NewDate = newDate.Date;
            NewDayNumber = newDayNumber;
            WasAutoSleep = wasAutoSleep;
            EffectiveMoodDecayApplied = Math.Max(0, effectiveMoodDecayApplied);
            Dividends = dividends;
            BillEvent = billEvent;
            EmiEvent = emiEvent;
            LoanPaymentDueEvent = loanPaymentDueEvent;
            TriggeredDemoMilestone = triggeredDemoMilestone;
            RunOutcome = runOutcome;
            DefeatReason = defeatReason;
        }
    }

    public sealed class RunSummarySnapshot
    {
        public RunOutcomeState Outcome { get; }
        public DefeatReason DefeatReason { get; }
        public DateTime CurrentDate { get; }
        public int DaysSurvived { get; }
        public double AvailableCash { get; }
        public double PortfolioMarketValue { get; }
        public double NetWorth { get; }
        public double OutstandingLoan { get; }
        public double TotalDividendsEarnedUsd { get; }
        public double TotalBillsPaidUsd { get; }
        public double TotalEmiPaidUsd { get; }
        public double TotalLoanPrincipalRepaidUsd { get; }
        public int FatherMood { get; }
        public int WifeMood { get; }
        public int DaughterMood { get; }
        public int CombinedFamilyMood { get; }
        public int OwnedUpgradesCount { get; }
        public int MissedBillCount { get; }
        public int MissedEmiCount { get; }

        public RunSummarySnapshot(
            RunOutcomeState outcome,
            DefeatReason defeatReason,
            DateTime currentDate,
            int daysSurvived,
            double availableCash,
            double portfolioMarketValue,
            double outstandingLoan,
            double totalDividendsEarnedUsd,
            double totalBillsPaidUsd,
            double totalEmiPaidUsd,
            double totalLoanPrincipalRepaidUsd,
            int fatherMood,
            int wifeMood,
            int daughterMood,
            int combinedFamilyMood,
            int ownedUpgradesCount,
            int missedBillCount,
            int missedEmiCount)
        {
            Outcome = outcome;
            DefeatReason = defeatReason;
            CurrentDate = currentDate.Date;
            DaysSurvived = Math.Max(1, daysSurvived);
            AvailableCash = MathUtil.Round2(availableCash);
            PortfolioMarketValue = MathUtil.Round2(portfolioMarketValue);
            OutstandingLoan = MathUtil.Round2(outstandingLoan);
            NetWorth = MathUtil.Round2(AvailableCash + PortfolioMarketValue - OutstandingLoan);
            TotalDividendsEarnedUsd = MathUtil.Round2(totalDividendsEarnedUsd);
            TotalBillsPaidUsd = MathUtil.Round2(totalBillsPaidUsd);
            TotalEmiPaidUsd = MathUtil.Round2(totalEmiPaidUsd);
            TotalLoanPrincipalRepaidUsd = MathUtil.Round2(totalLoanPrincipalRepaidUsd);
            FatherMood = fatherMood;
            WifeMood = wifeMood;
            DaughterMood = daughterMood;
            CombinedFamilyMood = combinedFamilyMood;
            OwnedUpgradesCount = Math.Max(0, ownedUpgradesCount);
            MissedBillCount = Math.Max(0, missedBillCount);
            MissedEmiCount = Math.Max(0, missedEmiCount);
        }
    }

    public sealed class HouseholdSurvivalState
    {
        private readonly HashSet<string> _purchasedItemIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<int, List<int>> _usedOutingPhotoIndices = new Dictionary<int, List<int>>();

        public IReadOnlyCollection<string> PurchasedItemIds => _purchasedItemIds;
        public Dictionary<int, List<int>> UsedOutingPhotoIndices => _usedOutingPhotoIndices;
        public int FatherUsesToday { get; set; }
        public int WifeUsesToday { get; set; }
        public int DaughterUsesToday { get; set; }

        public bool DailyQualityTimeUsed { get; set; }
        public bool EveningQualityTimeSlotUsed { get; set; }
        public bool EveningFamilyTimeBooked { get; set; }
        public bool EveningFamilyTimeCompletedToday { get; set; }

        public bool IsMonthlyLoanPaymentDue { get; set; }
        public double PendingLoanMinimumEmi { get; set; }

        public int DaughterCalmUntilDay { get; set; }
        public double DaughterCalmUntilSeconds { get; set; }
        public double DaughterNextInterruptAtSeconds { get; set; } = -1.0d;
        public bool DaughterInterruptionPending { get; set; }

        public bool IsDaughterCalmed(int currentDay, double currentInGameSeconds)
        {
            if (DaughterCalmUntilDay <= 0) return false;
            if (currentDay < DaughterCalmUntilDay) return true;
            if (currentDay == DaughterCalmUntilDay && currentInGameSeconds < DaughterCalmUntilSeconds - 1e-7d) return true;
            return false;
        }

        public void SetDaughterCalm(int currentDay, double currentInGameSeconds, double calmHours)
        {
            double totalSec = currentInGameSeconds + Math.Max(0.0d, calmHours) * 3600.0d;
            int dayOffset = (int)Math.Floor(totalSec / 86400.0d);
            double remSec = totalSec - dayOffset * 86400.0d;
            DaughterCalmUntilDay = Math.Max(1, currentDay) + dayOffset;
            DaughterCalmUntilSeconds = remSec;
        }

        public RunOutcomeState RunOutcome { get; set; } = RunOutcomeState.Active;
        public DefeatReason DefeatReason { get; set; } = DefeatReason.None;
        public bool DemoMilestoneReached { get; set; }

        public bool OwnsItem(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && _purchasedItemIds.Contains(itemId);
        }

        public bool RecordPurchasedItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            return _purchasedItemIds.Add(itemId);
        }

        public void ReplacePurchasedItems(IEnumerable<string> itemIds)
        {
            _purchasedItemIds.Clear();
            if (itemIds == null) return;
            foreach (string id in itemIds)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    _purchasedItemIds.Add(id);
                }
            }
        }

        public int GetFamilyTimeUsesToday(FamilyMember member)
        {
            switch (member)
            {
                case FamilyMember.Father: return FatherUsesToday;
                case FamilyMember.Wife: return WifeUsesToday;
                case FamilyMember.Daughter: return DaughterUsesToday;
                default: return 0;
            }
        }

        public void IncrementFamilyTimeUse(FamilyMember member)
        {
            switch (member)
            {
                case FamilyMember.Father:
                    FatherUsesToday++;
                    break;
                case FamilyMember.Wife:
                    WifeUsesToday++;
                    break;
                case FamilyMember.Daughter:
                    DaughterUsesToday++;
                    break;
            }
        }

        public int PickNextOutingPhotoIndex(WeekendOutingTier tier, int poolSize, IRandomSource rng)
        {
            int safeSize = Math.Max(1, poolSize);
            int key = (int)tier;
            if (!_usedOutingPhotoIndices.TryGetValue(key, out List<int> used) || used == null)
            {
                used = new List<int>();
                _usedOutingPhotoIndices[key] = used;
            }

            if (used.Count >= safeSize)
            {
                used.Clear();
            }

            var available = new List<int>(safeSize);
            for (int i = 0; i < safeSize; i++)
            {
                if (!used.Contains(i)) available.Add(i);
            }

            int pick = available.Count == 1
                ? available[0]
                : (rng != null ? available[rng.NextInt(0, available.Count)] : available[0]);
            used.Add(pick);
            return pick;
        }

        public void ReplaceUsedOutingPhotoIndices(Dictionary<int, List<int>> source)
        {
            _usedOutingPhotoIndices.Clear();
            if (source == null) return;
            foreach (var kv in source)
            {
                _usedOutingPhotoIndices[kv.Key] = kv.Value != null ? new List<int>(kv.Value) : new List<int>();
            }
        }

        public void ResetDailyCounters()
        {
            FatherUsesToday = 0;
            WifeUsesToday = 0;
            DaughterUsesToday = 0;
            DailyQualityTimeUsed = false;
            EveningQualityTimeSlotUsed = false;
            EveningFamilyTimeBooked = false;
            EveningFamilyTimeCompletedToday = false;
            DaughterNextInterruptAtSeconds = -1.0d;
            DaughterInterruptionPending = false;
        }
    }
}
