using System.Collections.Generic;

namespace StockSim.Core.Persistence
{
    public sealed class SaveDataDto
    {
        public int SchemaVersion { get; set; } = 4;
        public int DaysSurvived { get; set; } = 1;

        // Future-proof household & survival fields
        public double AvailableCash { get; set; } = 5000.00d;
        public double OutstandingLoan { get; set; } = 10000.00d;
        public double OverdueBillAmount { get; set; }
        public double OverdueEmiAmount { get; set; }
        public double TotalDividendsEarnedUsd { get; set; }
        public double TotalBillsPaidUsd { get; set; }
        public double TotalEmiPaidUsd { get; set; }
        public double TotalLoanPrincipalRepaidUsd { get; set; }
        public int MissedEmiCount { get; set; }
        public int MissedBillCount { get; set; }
        public FamilyMoodDto FamilyMood { get; set; } = new FamilyMoodDto();
        public List<string> PurchasedItemIds { get; set; } = new List<string>();
        public DailyFamilyTimeUsesDto DailyFamilyTimeUses { get; set; } = new DailyFamilyTimeUsesDto();
        public bool DailyQualityTimeUsed { get; set; }
        public bool EveningQualityTimeSlotUsed { get; set; }
        public bool EveningFamilyTimeBooked { get; set; }
        public bool EveningFamilyTimeCompletedToday { get; set; }
        public bool IsMonthlyLoanPaymentDue { get; set; }
        public double PendingLoanMinimumEmi { get; set; }
        public int DaughterCalmUntilDay { get; set; }
        public double DaughterCalmUntilSeconds { get; set; }
        public double DaughterNextInterruptAtSeconds { get; set; } = -1.0d;
        public Dictionary<int, List<int>> UsedOutingPhotoIndices { get; set; } = new Dictionary<int, List<int>>();
        public WifeTipSaveDto WifeTips { get; set; } = new WifeTipSaveDto();
        public int RunOutcomeState { get; set; }
        public int DefeatReason { get; set; }
        public bool DemoMilestoneReached { get; set; }

        // Deterministic PRNG state (serialized as decimal string to preserve full 64-bit precision in JSON)
        public string RngState { get; set; } = "0";

        public ClockSaveDto Clock { get; set; } = new ClockSaveDto();
        public NewsSchedulerSaveDto News { get; set; } = new NewsSchedulerSaveDto();
        public List<CompanySaveDto> Companies { get; set; } = new List<CompanySaveDto>();
        public List<HoldingSaveDto> Holdings { get; set; } = new List<HoldingSaveDto>();
    }

    public sealed class FamilyMoodDto
    {
        public int Father { get; set; } = 75;
        public int Wife { get; set; } = 75;
        public int Daughter { get; set; } = 75;
    }

    public sealed class DailyFamilyTimeUsesDto
    {
        public int Father { get; set; }
        public int Wife { get; set; }
        public int Daughter { get; set; }
    }

    public sealed class ActiveSpikeAndFadeTipSaveDto
    {
        public string CompanyId { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string Ticker { get; set; } = string.Empty;
        public double TriggerSeconds { get; set; } = -1.0d;
        public bool HasTriggered { get; set; }
        public double EntryPrice { get; set; }
        public double TargetGainUsd { get; set; } = 3.10d;
        public double ClimbDurationSeconds { get; set; } = 4500.0d;
        public double PeakHoldSeconds { get; set; } = 900.0d;
        public double FadeDurationSeconds { get; set; } = 4500.0d;
        public string SpokenMessage { get; set; } = string.Empty;
    }

    public sealed class WifeTipSaveDto
    {
        public bool OnboardingTipTriggered { get; set; }
        public int OnboardingScheduledTradingDay { get; set; } = 1;
        public int TradingDaysElapsed { get; set; }
        public int CooldownTradingDaysRemaining { get; set; }
        public string TipRngState { get; set; } = "0";
        public ActiveSpikeAndFadeTipSaveDto ActiveTip { get; set; }
    }

    public sealed class ClockSaveDto
    {
        public string CurrentDateIso { get; set; } = "2025-06-02";
        public int DayNumber { get; set; } = 1;
        public double InGameSeconds { get; set; } = 21600.0d;
        public double SpeedMultiplier { get; set; } = 1.0d;
        public bool IsPaused { get; set; }
        public bool MarketOpenedToday { get; set; }
        public bool MarketClosedToday { get; set; }
        public double NextPricingTickSeconds { get; set; } = 36068.0d;
        public int LastRecordedHour { get; set; } = 9;
    }

    public sealed class NewsSchedulerSaveDto
    {
        public List<string> MacroPoolIds { get; set; } = new List<string>();
        public List<string> MorningPoolIds { get; set; } = new List<string>();
        public List<string> BreakingPoolIds { get; set; } = new List<string>();
        public List<string> MorningCatalystPoolIds { get; set; } = new List<string>();
        public List<string> BreakingCatalystPoolIds { get; set; } = new List<string>();
        public double CurrentBreakingNewsProbability { get; set; } = 0.30d;
        public int BreakingNewsCountThisWeek { get; set; }
        public int WeeklyCompanyCatalystCount { get; set; }
        public int WeeklyCompanyCatalystBudget { get; set; } = 1;
        public string CurrentMorningNewsId { get; set; } = string.Empty;
        public List<string> CurrentMorningNewsIds { get; set; } = new List<string>();
        public List<string> TriggeredBreakingNewsIds { get; set; } = new List<string>();
        public List<double> TriggeredBreakingNewsSeconds { get; set; } = new List<double>();
        public bool HasScheduledBreakingToday { get; set; }
        public string ScheduledBreakingNewsId { get; set; } = string.Empty;
        public double ScheduledBreakingTriggerSeconds { get; set; } = -1.0d;
        public bool BreakingTriggeredToday { get; set; }
        public List<string> TodayDisplayedNewsIds { get; set; } = new List<string>();
        public string LastCatalystCompanyId { get; set; } = string.Empty;
        public DynamicNewsSaveDto CurrentMorningCatalyst { get; set; }
        public DynamicNewsSaveDto ScheduledBreakingCatalyst { get; set; }
        public List<DynamicNewsSaveDto> DynamicNewsEntries { get; set; } = new List<DynamicNewsSaveDto>();
    }

    public sealed class DynamicNewsSaveDto
    {
        public string NewsId { get; set; } = string.Empty;
        public string Headline { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public int NewsType { get; set; }
        public int CatalystType { get; set; }
        public string TargetCompanyId { get; set; } = string.Empty;
        public string TargetCompanyName { get; set; } = string.Empty;
        public string TargetTicker { get; set; } = string.Empty;
        public int TargetSector { get; set; }
        public double DealValueUsd { get; set; }
        public bool IsPositiveCatalyst { get; set; } = true;
        public bool IsExtremeCatalyst { get; set; }
    }

    public sealed class HourlyPointSaveDto
    {
        public int Hour { get; set; }
        public double Price { get; set; }
    }

    public sealed class IntradayPointSaveDto
    {
        public double InGameSeconds { get; set; }
        public double Price { get; set; }
    }

    public sealed class DailyCloseSaveDto
    {
        public int DayNumber { get; set; }
        public string DateIso { get; set; } = string.Empty;
        public double ClosePrice { get; set; }
    }

    public sealed class CompanySaveDto
    {
        public string CompanyId { get; set; } = string.Empty;
        public double PreviousClose { get; set; }
        public double OpenPrice { get; set; }
        public double CurrentPrice { get; set; }
        public double TargetPrice { get; set; }
        public bool AffectedByMorningNews { get; set; }
        public bool MorningFadeOccurred { get; set; }
        public bool HasNewsImpactToday { get; set; }
        public double AccumulatedNewsTargetImpact { get; set; }
        public bool HasCatalystOverrideToday { get; set; }
        public double ActiveCatalystClamp { get; set; }
        public double PendingFollowThroughImpact { get; set; }
        public int ChartArchetype { get; set; }
        public List<string> HistoricalNewsBlurbs { get; set; } = new List<string>();
        public List<HourlyPointSaveDto> TodayHourlyPoints { get; set; } = new List<HourlyPointSaveDto>();
        public List<IntradayPointSaveDto> TodayIntradayPoints { get; set; } = new List<IntradayPointSaveDto>();
        public List<DailyCloseSaveDto> DailyClosingHistory { get; set; } = new List<DailyCloseSaveDto>();
    }

    public sealed class HoldingSaveDto
    {
        public string CompanyId { get; set; } = string.Empty;
        public int SharesOwned { get; set; }
        public double AveragePurchasePrice { get; set; }
        public double RemainingCostBasis { get; set; }
        public double StopLossPrice { get; set; }
    }
}
