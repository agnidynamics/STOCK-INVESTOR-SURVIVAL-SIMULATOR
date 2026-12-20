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
        public int MaxMissedEmisBeforeDefeat { get; set; } = 2;

        public int DailyMoodDecay { get; set; } = 3;
        public int MissedBillMoodPenalty { get; set; } = 8;
        public int MissedEmiMoodPenalty { get; set; } = 10;
        public int DefaultGiftMoodBoost { get; set; } = 8;
        public int MoodCollapseThreshold { get; set; } = 10;
        public int MaxFamilyTimePerMemberPerDay { get; set; } = 1;
        public int FamilyTimeMinutesPerAction { get; set; } = 60;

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

        public List<HourlyPricePoint> TodayHourlyPoints { get; set; } = new List<HourlyPricePoint>(7);
        public List<IntradayPricePoint> TodayIntradayPoints { get; set; } = new List<IntradayPricePoint>(128);
        public List<DailyClosingPrice> DailyClosingHistory { get; set; } = new List<DailyClosingPrice>();

        public double TodayChangeUsd => MathUtil.Round2(CurrentPrice - PreviousClose);

        public double TodayChangePercent => PreviousClose > 0.0d
            ? MathUtil.Round2(((CurrentPrice - PreviousClose) / PreviousClose) * 100.0d)
            : 0.00d;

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
