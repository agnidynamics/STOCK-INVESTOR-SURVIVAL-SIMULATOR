using System;
using System.Collections.Generic;

namespace StockSim.Core.Market
{
    public sealed class CompanyDefinition
    {
        public string CompanyId { get; }
        public string CompanyName { get; }
        public string Ticker { get; }
        public MarketSector Sector { get; }
        public double MarketCapitalizationUsd { get; }
        public double InitialSharePrice { get; }
        public RiskTier RiskTier { get; }
        public double MonthlyDividendPerShare { get; }
        public string BusinessDescription { get; }
        public CompanySizeCategory SizeCategory { get; }

        public CompanyDefinition(
            string companyId,
            string companyName,
            string ticker,
            MarketSector sector,
            double marketCapitalizationUsd,
            double initialSharePrice,
            RiskTier riskTier,
            double monthlyDividendPerShare,
            string businessDescription)
        {
            CompanyId = companyId ?? string.Empty;
            CompanyName = companyName ?? string.Empty;
            Ticker = ticker ?? string.Empty;
            Sector = sector;
            MarketCapitalizationUsd = marketCapitalizationUsd;
            InitialSharePrice = MathUtil.EnforcePriceFloor(initialSharePrice);
            RiskTier = riskTier;
            MonthlyDividendPerShare = riskTier == RiskTier.Safe
                ? MathUtil.Round2(monthlyDividendPerShare)
                : 0.00d;
            BusinessDescription = businessDescription ?? string.Empty;
            SizeCategory = MarketSectorExtensions.DeriveSizeCategory(marketCapitalizationUsd);
        }
    }

    public sealed class RiskTierBalance
    {
        public double NormalDailyRange { get; set; }
        public double NewsMultiplier { get; set; }
        public double MaxClamp { get; set; }
        public double IntradayNoiseFactor { get; set; }

        public RiskTierBalance()
        {
        }

        public RiskTierBalance(double normalDailyRange, double newsMultiplier, double maxClamp, double intradayNoiseFactor)
        {
            NormalDailyRange = normalDailyRange;
            NewsMultiplier = newsMultiplier;
            MaxClamp = maxClamp;
            IntradayNoiseFactor = intradayNoiseFactor;
        }
    }

    public sealed class MarketBalanceSettings
    {
        public RiskTierBalance SafeTier { get; set; } = new RiskTierBalance(0.015d, 0.80d, 0.04d, 0.004d);
        public RiskTierBalance SteadyTier { get; set; } = new RiskTierBalance(0.030d, 1.00d, 0.06d, 0.008d);
        public RiskTierBalance RiskyTier { get; set; } = new RiskTierBalance(0.070d, 1.50d, 0.10d, 0.015d);

        public double MorningNewsBaseMin { get; set; } = 0.02d;
        public double MorningNewsBaseMax { get; set; } = 0.03d;
        public double BreakingNewsBaseMin { get; set; } = 0.02d;
        public double BreakingNewsBaseMax { get; set; } = 0.05d;

        public double FadeProbability { get; set; } = 0.20d;
        public double FadeReversalFactor { get; set; } = 0.50d;
        public double GapRatioMin { get; set; } = 0.35d;
        public double GapRatioMax { get; set; } = 0.55d;
        public double FadeOpenGapRatio { get; set; } = 0.30d;

        public double BreakingProbStart { get; set; } = 0.30d;
        public double BreakingProbStep { get; set; } = 0.20d;
        public double BreakingProbMax { get; set; } = 1.00d;
        public int MaxBreakingNewsPerDay { get; set; } = 1;
        public int MaxBreakingNewsPerWeek { get; set; } = 3;

        public double BaseTimeScale { get; set; } = 61200.0d / 900.0d; // 68.0 in-game seconds per real second
        public double InGameSecondsPerTick { get; set; } = 68.0d;
        public int FamilyMoodBoostOnPassTime { get; set; } = 5;
        public double CursorSensitivity { get; set; } = 1.0d;

        public double StartingCash { get; set; } = 5000.00d;
        public double StartingLoan { get; set; } = 10000.00d;
        public int StartingFamilyMood { get; set; } = 75;

        // Household Survival & Demo Loop Settings (GDD v2.0 §7–§8, §11)
        public double MonthlyBillPercentMin { get; set; } = 0.02d;
        public double MonthlyBillPercentMax { get; set; } = 0.04d;
        public double MonthlyBillMinUsd { get; set; } = 50.00d;
        public double MonthlyBillMaxUsd { get; set; } = 100.00d;
        public int MaxMissedBillsBeforeDefeat { get; set; } = 2;

        public double MonthlyLoanInterestRate { get; set; } = 0.04d;
        public int MaxMissedEmisBeforeDefeat { get; set; } = 4;

        public int DailyMoodDecay { get; set; } = 3;
        public int MissedBillMoodPenalty { get; set; } = 8;
        public int MissedEmiMoodPenalty { get; set; } = 10;
        public int DefaultGiftMoodBoost { get; set; } = 8;
        public int MoodCollapseThreshold { get; set; } = 10;
        public int MaxFamilyTimePerMemberPerDay { get; set; } = 1;
        public int FamilyTimeMinutesPerAction { get; set; } = 60;

        // 60-Day Pre-Sim & Dual-Layer Catalyst News (SDD v1.3 §3.4, §4.1-4.3)
        public int PreSimTradingDays { get; set; } = 60;
        public int HistoricalBlurbCountMin { get; set; } = 2;
        public int HistoricalBlurbCountMax { get; set; } = 3;

        public double CatalystMorningProbability { get; set; } = 0.65d;
        public double CatalystBreakingProbability { get; set; } = 0.60d;
        public bool GuaranteeDay1Catalyst { get; set; } = true;
        public double CatalystMaterialityK { get; set; } = 0.14d;
        public double CatalystNegativeAsymmetry { get; set; } = 1.20d;
        public double CatalystVarianceMin { get; set; } = 0.90d;
        public double CatalystVarianceMax { get; set; } = 1.10d;
        public double CatalystStandardClamp { get; set; } = 0.20d;
        public double CatalystExtremeClamp { get; set; } = 0.35d;
        public double CatalystGapRatioMin { get; set; } = 0.15d;
        public double CatalystGapRatioMax { get; set; } = 0.25d;
        public double CatalystFadeProbability { get; set; } = 0.08d;
        public double CatalystFadeOpenGapRatio { get; set; } = 0.18d;
        public double CatalystFollowThroughFactor { get; set; } = 0.20d;
        public double CatalystFollowThroughMinAbs { get; set; } = 0.04d;
        public double CatalystBaseGovtContract { get; set; } = 0.04d;
        public double CatalystBaseMajorDeal { get; set; } = 0.025d;
        public double CatalystBaseEarnings { get; set; } = 0.03d;
        public double CatalystBaseLawsuitOrRecall { get; set; } = 0.035d;

        // Sprint 3B-2: Family Evening Rules & Wife SpikeAndFade Tips (SDD v1.3 §§4.4, 8.1-8.2)
        public int OnboardingTipMaxDay { get; set; } = 3;
        public double OnboardingTipMinPrice { get; set; } = 30.0d;
        public double OnboardingTipMaxPrice { get; set; } = 50.0d;
        public double TipTargetGainUsd { get; set; } = 3.10d;
        public int TipClimbMinMinutes { get; set; } = 60;
        public int TipClimbMaxMinutes { get; set; } = 90;
        public int TipPeakHoldMinutes { get; set; } = 15;
        public int TipFadeMinutes { get; set; } = 75;
        public int WifeTipMinMood { get; set; } = 80;
        public double WifeHighMoodTipChance { get; set; } = 0.35d;
        public int WifeTipCooldownTradingDays { get; set; } = 2;

        public int SpendTimeWithWifeMinutes { get; set; } = 120;
        public int SpendTimeWithWifeMoodBoost { get; set; } = 12;
        public int SpendTimeWithWifeFatherBoost { get; set; } = 4;
        public int PlayWithDaughterDayMinutes { get; set; } = 60;
        public int PlayWithDaughterEveningMinutes { get; set; } = 120;
        public int PlayWithDaughterMoodBoost { get; set; } = 5;
        public int PlayWithDaughterFatherBoost { get; set; } = 3;
        public double EveningFamilyTimeCutoffSeconds { get; set; } = 59400.0d; // 4:30 PM
        public double EveningFamilyTimeStartSeconds { get; set; } = 61200.0d;  // 5:00 PM
        public int EveningFamilyTimeMinBoost { get; set; } = 1;
        public int EveningFamilyTimeMaxBoost { get; set; } = 2;

        // Sprint 3B-3: Daughter <55% Interruption (SDD v1.3 §§6.2, 7.2, 8.3)
        public int DaughterInterruptMoodThreshold { get; set; } = 55;
        public int DaughterInterruptRepeatMinutes { get; set; } = 45;
        public double DaughterToyCostUsd { get; set; } = 25.00d;
        public int DaughterToyMoodBoost { get; set; } = 10;
        public double DaughterToyCalmHours { get; set; } = 24.0d;
        public int DaughterHugTimeMinutes { get; set; } = 5;
        public int DaughterHugMoodBoost { get; set; } = 0;
        public double DaughterHugCalmHours { get; set; } = 2.0d;
        public int DaughterPlayInterruptTimeMinutes { get; set; } = 60;
        public int DaughterPlayInterruptMoodBoost { get; set; } = 5;
        public double DaughterPlayInterruptCalmHours { get; set; } = 18.0d;

        // Sprint 3C-1: Multi-Headline News Manager (SDD v1.4 §§4.1-4.3)
        public double MacroDailyChance { get; set; } = 0.60d;
        public double MacroMinImpact { get; set; } = 0.008d;
        public double MacroMaxImpact { get; set; } = 0.015d;
        public int SectorDailyMinCount { get; set; } = 1;
        public int SectorDailyMaxCount { get; set; } = 2;
        public int CompanyCatalystWeeklyMin { get; set; } = 1;
        public int CompanyCatalystWeeklyMax { get; set; } = 2;
        public double CompanyCatalystDailyChance { get; set; } = 0.30d;
        public double BreakingCompanyCatalystChance { get; set; } = 0.25d;

        // Sprint 3C-2: 1/Day Quality Time (SDD v1.4 §8.3)
        public int QualityTimeTradingHours { get; set; } = 1;
        public int QualityTimeNonTradingHours { get; set; } = 3;

        public RiskTierBalance GetTierBalance(RiskTier tier)
        {
            switch (tier)
            {
                case RiskTier.Safe: return SafeTier;
                case RiskTier.Steady: return SteadyTier;
                case RiskTier.Risky: return RiskyTier;
                default: return SteadyTier;
            }
        }

        public static MarketBalanceSettings CreateDefault()
        {
            return new MarketBalanceSettings();
        }
    }

    public struct HourlyPricePoint
    {
        public int Hour;
        public double Price;

        public HourlyPricePoint(int hour, double price)
        {
            Hour = hour;
            Price = price;
        }
    }

    public struct IntradayPricePoint
    {
        public double InGameSeconds;
        public double Price;

        public IntradayPricePoint(double inGameSeconds, double price)
        {
            InGameSeconds = inGameSeconds;
            Price = price;
        }
    }

    public struct DailyClosingPrice
    {
        public int DayNumber;
        public string DateIso;
        public double ClosePrice;

        public DailyClosingPrice(int dayNumber, string dateIso, double closePrice)
        {
            DayNumber = dayNumber;
            DateIso = dateIso ?? string.Empty;
            ClosePrice = closePrice;
        }
    }

    public sealed class CompanyRuntimeState
    {
        public CompanyDefinition Definition { get; }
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
        public ChartArchetype ChartArchetype { get; set; } = ChartArchetype.SteadyBlueChip;

        public List<HourlyPricePoint> TodayHourlyPoints { get; set; } = new List<HourlyPricePoint>(7);
        public List<IntradayPricePoint> TodayIntradayPoints { get; set; } = new List<IntradayPricePoint>(128);
        public List<DailyClosingPrice> DailyClosingHistory { get; set; } = new List<DailyClosingPrice>();
        public List<string> HistoricalNewsBlurbs { get; set; } = new List<string>(3);

        public double TodayChangeUsd => MathUtil.Round2(CurrentPrice - PreviousClose);

        public double TodayChangePercent => PreviousClose > 0.0d
            ? MathUtil.Round2(((CurrentPrice - PreviousClose) / PreviousClose) * 100.0d)
            : 0.00d;

        /// <summary>
        /// Percentage return over the most recent 30 trading days of closing history.
        /// </summary>
        public double Get30DayTrendPercent()
        {
            if (DailyClosingHistory == null || DailyClosingHistory.Count < 2)
            {
                return PreviousClose > 0.0d
                    ? MathUtil.Round2(((CurrentPrice - PreviousClose) / PreviousClose) * 100.0d)
                    : 0.0d;
            }

            int endIdx = DailyClosingHistory.Count - 1;
            int startIdx = Math.Max(0, endIdx - 30);
            double startPrice = DailyClosingHistory[startIdx].ClosePrice;
            double endPrice = DailyClosingHistory[endIdx].ClosePrice;
            if (startPrice <= 0.0d) return 0.0d;
            return MathUtil.Round2(((endPrice - startPrice) / startPrice) * 100.0d);
        }

        /// <summary>
        /// Computes low and high closing prices across up to the last 60 trading days.
        /// </summary>
        public bool TryGet60DayRange(out double low, out double high)
        {
            low = 0.0d;
            high = 0.0d;
            if (DailyClosingHistory == null || DailyClosingHistory.Count == 0)
            {
                low = Math.Min(PreviousClose, CurrentPrice);
                high = Math.Max(PreviousClose, CurrentPrice);
                return low > 0.0d;
            }

            int startIdx = Math.Max(0, DailyClosingHistory.Count - 60);
            double minP = double.MaxValue;
            double maxP = double.MinValue;
            for (int i = startIdx; i < DailyClosingHistory.Count; i++)
            {
                double p = DailyClosingHistory[i].ClosePrice;
                if (p <= 0.0d) continue;
                if (p < minP) minP = p;
                if (p > maxP) maxP = p;
            }

            if (minP == double.MaxValue || maxP == double.MinValue)
            {
                return false;
            }

            low = minP;
            high = maxP;
            return true;
        }

        public CompanyRuntimeState(CompanyDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            double start = MathUtil.EnforcePriceFloor(definition.InitialSharePrice);
            PreviousClose = start;
            OpenPrice = start;
            CurrentPrice = start;
            TargetPrice = start;
        }
    }
}
