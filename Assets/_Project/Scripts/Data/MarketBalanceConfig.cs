using System;
using StockSim.Core.Market;
using UnityEngine;

namespace StockSim.Data
{
    [Serializable]
    public sealed class RiskTierBalanceData
    {
        public double normalDailyRange;
        public double newsMultiplier;
        public double maxClamp;
        public double intradayNoiseFactor;

        public RiskTierBalanceData(double normalDailyRange, double newsMultiplier, double maxClamp, double intradayNoiseFactor)
        {
            this.normalDailyRange = normalDailyRange;
            this.newsMultiplier = newsMultiplier;
            this.maxClamp = maxClamp;
            this.intradayNoiseFactor = intradayNoiseFactor;
        }

        public RiskTierBalance ToCore()
        {
            return new RiskTierBalance(normalDailyRange, newsMultiplier, maxClamp, intradayNoiseFactor);
        }
    }

    [CreateAssetMenu(fileName = "MarketBalanceConfig", menuName = "StockSim/Data/Market Balance Config")]
    public sealed class MarketBalanceConfig : ScriptableObject
    {
        [Header("Risk Tier Volatility & Multipliers (SDD v1.2 §3.4)")]
        [SerializeField] private RiskTierBalanceData safeTier = new RiskTierBalanceData(0.015d, 0.80d, 0.04d, 0.004d);
        [SerializeField] private RiskTierBalanceData steadyTier = new RiskTierBalanceData(0.030d, 1.00d, 0.06d, 0.008d);
        [SerializeField] private RiskTierBalanceData riskyTier = new RiskTierBalanceData(0.070d, 1.50d, 0.10d, 0.015d);

        [Header("News Impact, Fade & Opening Gaps (SDD v1.2 §5.4)")]
        [SerializeField] private double morningNewsBaseMin = 0.02d;
        [SerializeField] private double morningNewsBaseMax = 0.03d;
        [SerializeField] private double breakingNewsBaseMin = 0.02d;
        [SerializeField] private double breakingNewsBaseMax = 0.05d;
        [SerializeField] private double fadeProbability = 0.20d;
        [SerializeField] private double fadeReversalFactor = 0.50d;
        [SerializeField] private double gapRatioMin = 0.35d;
        [SerializeField] private double gapRatioMax = 0.55d;
        [SerializeField] private double fadeOpenGapRatio = 0.30d;

        [Header("Breaking News Schedule (SDD v1.2 §5.2)")]
        [SerializeField] private double breakingProbStart = 0.30d;
        [SerializeField] private double breakingProbStep = 0.20d;
        [SerializeField] private double breakingProbMax = 1.00d;
        [SerializeField] private int maxBreakingNewsPerDay = 1;
        [SerializeField] private int maxBreakingNewsPerWeek = 3;

        [Header("Time & Simulation (SDD v1.2 §6.3, §11.1)")]
        [SerializeField] private double baseTimeScale = 61200.0d / 900.0d;
        [SerializeField] private double inGameSecondsPerTick = 68.0d;
        [SerializeField] private int familyMoodBoostOnPassTime = 5;
        [SerializeField] private double cursorSensitivity = 1.0d;

        [Header("Starting Household Defaults")]
        [SerializeField] private double startingCash = 5000.00d;
        [SerializeField] private double startingLoan = 10000.00d;
        [SerializeField] private int startingFamilyMood = 75;

        [Header("Household Survival & Demo Loop (GDD v2.0 §7-§8, §11)")]
        [SerializeField] private double monthlyBillPercentMin = 0.02d;
        [SerializeField] private double monthlyBillPercentMax = 0.04d;
        [SerializeField] private double monthlyBillMinUsd = 50.00d;
        [SerializeField] private double monthlyBillMaxUsd = 100.00d;
        [SerializeField] private int maxMissedBillsBeforeDefeat = 2;
        [SerializeField] private double monthlyLoanInterestRate = 0.04d;
        [SerializeField] private int maxMissedEmisBeforeDefeat = 2;
        [SerializeField] private int dailyMoodDecay = 3;
        [SerializeField] private int missedBillMoodPenalty = 8;
        [SerializeField] private int missedEmiMoodPenalty = 10;
        [SerializeField] private int defaultGiftMoodBoost = 8;
        [SerializeField] private int moodCollapseThreshold = 10;
        [SerializeField] private int maxFamilyTimePerMemberPerDay = 1;
        [SerializeField] private int familyTimeMinutesPerAction = 60;

        [Header("60-Day Pre-Sim & Dual-Layer Catalyst News (SDD v1.3)")]
        [SerializeField] private int preSimTradingDays = 60;
        [SerializeField] private int historicalBlurbCountMin = 2;
        [SerializeField] private int historicalBlurbCountMax = 3;
        [SerializeField] private double catalystMorningProbability = 0.65d;
        [SerializeField] private double catalystBreakingProbability = 0.60d;
        [SerializeField] private bool guaranteeDay1Catalyst = true;
        [SerializeField] private double catalystMaterialityK = 0.14d;
        [SerializeField] private double catalystNegativeAsymmetry = 1.20d;
        [SerializeField] private double catalystVarianceMin = 0.90d;
        [SerializeField] private double catalystVarianceMax = 1.10d;
        [SerializeField] private double catalystStandardClamp = 0.20d;
        [SerializeField] private double catalystExtremeClamp = 0.35d;
        [SerializeField] private double catalystGapRatioMin = 0.15d;
        [SerializeField] private double catalystGapRatioMax = 0.25d;
        [SerializeField] private double catalystFadeProbability = 0.08d;
        [SerializeField] private double catalystFadeOpenGapRatio = 0.18d;
        [SerializeField] private double catalystFollowThroughFactor = 0.20d;
        [SerializeField] private double catalystFollowThroughMinAbs = 0.04d;
        [SerializeField] private double catalystBaseGovtContract = 0.04d;
        [SerializeField] private double catalystBaseMajorDeal = 0.025d;
        [SerializeField] private double catalystBaseEarnings = 0.03d;
        [SerializeField] private double catalystBaseLawsuitOrRecall = 0.035d;

        public RiskTierBalanceData SafeTier => safeTier;
        public RiskTierBalanceData SteadyTier => steadyTier;
        public RiskTierBalanceData RiskyTier => riskyTier;
        public double MorningNewsBaseMin => morningNewsBaseMin;
        public double MorningNewsBaseMax => morningNewsBaseMax;
        public double BreakingNewsBaseMin => breakingNewsBaseMin;
        public double BreakingNewsBaseMax => breakingNewsBaseMax;
        public double FadeProbability => fadeProbability;
        public double FadeReversalFactor => fadeReversalFactor;
        public double GapRatioMin => gapRatioMin;
        public double GapRatioMax => gapRatioMax;
        public double FadeOpenGapRatio => fadeOpenGapRatio;
        public double BreakingProbStart => breakingProbStart;
        public double BreakingProbStep => breakingProbStep;
        public double BreakingProbMax => breakingProbMax;
        public int MaxBreakingNewsPerDay => maxBreakingNewsPerDay;
        public int MaxBreakingNewsPerWeek => maxBreakingNewsPerWeek;
        public double BaseTimeScale => baseTimeScale;
        public double InGameSecondsPerTick => inGameSecondsPerTick;
        public int FamilyMoodBoostOnPassTime => familyMoodBoostOnPassTime;
        public double CursorSensitivity => cursorSensitivity;
        public double StartingCash => startingCash;
        public double StartingLoan => startingLoan;
        public int StartingFamilyMood => startingFamilyMood;
        public double MonthlyBillPercentMin => monthlyBillPercentMin;
        public double MonthlyBillPercentMax => monthlyBillPercentMax;
        public double MonthlyBillMinUsd => monthlyBillMinUsd;
        public double MonthlyBillMaxUsd => monthlyBillMaxUsd;
        public int MaxMissedBillsBeforeDefeat => maxMissedBillsBeforeDefeat;
        public double MonthlyLoanInterestRate => monthlyLoanInterestRate;
        public int MaxMissedEmisBeforeDefeat => maxMissedEmisBeforeDefeat;
        public int DailyMoodDecay => dailyMoodDecay;
        public int MissedBillMoodPenalty => missedBillMoodPenalty;
        public int MissedEmiMoodPenalty => missedEmiMoodPenalty;
        public int DefaultGiftMoodBoost => defaultGiftMoodBoost;
        public int MoodCollapseThreshold => moodCollapseThreshold;
        public int MaxFamilyTimePerMemberPerDay => maxFamilyTimePerMemberPerDay;
        public int FamilyTimeMinutesPerAction => familyTimeMinutesPerAction;
        public int PreSimTradingDays => preSimTradingDays;
        public int HistoricalBlurbCountMin => historicalBlurbCountMin;
        public int HistoricalBlurbCountMax => historicalBlurbCountMax;
        public double CatalystMorningProbability => catalystMorningProbability;
        public double CatalystBreakingProbability => catalystBreakingProbability;
        public bool GuaranteeDay1Catalyst => guaranteeDay1Catalyst;
        public double CatalystMaterialityK => catalystMaterialityK;
        public double CatalystNegativeAsymmetry => catalystNegativeAsymmetry;
        public double CatalystVarianceMin => catalystVarianceMin;
        public double CatalystVarianceMax => catalystVarianceMax;
        public double CatalystStandardClamp => catalystStandardClamp;
        public double CatalystExtremeClamp => catalystExtremeClamp;
        public double CatalystGapRatioMin => catalystGapRatioMin;
        public double CatalystGapRatioMax => catalystGapRatioMax;
        public double CatalystFadeProbability => catalystFadeProbability;
        public double CatalystFadeOpenGapRatio => catalystFadeOpenGapRatio;
        public double CatalystFollowThroughFactor => catalystFollowThroughFactor;
        public double CatalystFollowThroughMinAbs => catalystFollowThroughMinAbs;
        public double CatalystBaseGovtContract => catalystBaseGovtContract;
        public double CatalystBaseMajorDeal => catalystBaseMajorDeal;
        public double CatalystBaseEarnings => catalystBaseEarnings;
        public double CatalystBaseLawsuitOrRecall => catalystBaseLawsuitOrRecall;

        public void ApplySddDefaults()
        {
            safeTier = new RiskTierBalanceData(0.015d, 0.80d, 0.04d, 0.004d);
            steadyTier = new RiskTierBalanceData(0.030d, 1.00d, 0.06d, 0.008d);
            riskyTier = new RiskTierBalanceData(0.070d, 1.50d, 0.10d, 0.015d);
            morningNewsBaseMin = 0.02d;
            morningNewsBaseMax = 0.03d;
            breakingNewsBaseMin = 0.02d;
            breakingNewsBaseMax = 0.05d;
            fadeProbability = 0.20d;
            fadeReversalFactor = 0.50d;
            gapRatioMin = 0.35d;
            gapRatioMax = 0.55d;
            fadeOpenGapRatio = 0.30d;
            breakingProbStart = 0.30d;
            breakingProbStep = 0.20d;
            breakingProbMax = 1.00d;
            maxBreakingNewsPerDay = 1;
            maxBreakingNewsPerWeek = 3;
            baseTimeScale = 61200.0d / 900.0d;
            inGameSecondsPerTick = 68.0d;
            familyMoodBoostOnPassTime = 5;
            cursorSensitivity = 1.0d;
            startingCash = 5000.00d;
            startingLoan = 10000.00d;
            startingFamilyMood = 75;
            ApplySurvivalDefaults();
        }

        public void ApplySurvivalDefaults()
        {
            monthlyBillPercentMin = 0.02d;
            monthlyBillPercentMax = 0.04d;
            monthlyBillMinUsd = 50.00d;
            monthlyBillMaxUsd = 100.00d;
            maxMissedBillsBeforeDefeat = 2;
            monthlyLoanInterestRate = 0.04d;
            maxMissedEmisBeforeDefeat = 2;
            dailyMoodDecay = 3;
            missedBillMoodPenalty = 8;
            missedEmiMoodPenalty = 10;
            defaultGiftMoodBoost = 8;
            moodCollapseThreshold = 10;
            maxFamilyTimePerMemberPerDay = 1;
            familyTimeMinutesPerAction = 60;
            ApplyV13Defaults();
        }

        public void ApplyV13Defaults()
        {
            preSimTradingDays = 60;
            historicalBlurbCountMin = 2;
            historicalBlurbCountMax = 3;
            catalystMorningProbability = 0.65d;
            catalystBreakingProbability = 0.60d;
            guaranteeDay1Catalyst = true;
            catalystMaterialityK = 0.14d;
            catalystNegativeAsymmetry = 1.20d;
            catalystVarianceMin = 0.90d;
            catalystVarianceMax = 1.10d;
            catalystStandardClamp = 0.20d;
            catalystExtremeClamp = 0.35d;
            catalystGapRatioMin = 0.15d;
            catalystGapRatioMax = 0.25d;
            catalystFadeProbability = 0.08d;
            catalystFadeOpenGapRatio = 0.18d;
            catalystFollowThroughFactor = 0.20d;
            catalystFollowThroughMinAbs = 0.04d;
            catalystBaseGovtContract = 0.04d;
            catalystBaseMajorDeal = 0.025d;
            catalystBaseEarnings = 0.03d;
            catalystBaseLawsuitOrRecall = 0.035d;
        }

        public MarketBalanceSettings ToCoreSettings()
        {
            return new MarketBalanceSettings
            {
                SafeTier = safeTier.ToCore(),
                SteadyTier = steadyTier.ToCore(),
                RiskyTier = riskyTier.ToCore(),
                MorningNewsBaseMin = morningNewsBaseMin,
                MorningNewsBaseMax = morningNewsBaseMax,
                BreakingNewsBaseMin = breakingNewsBaseMin,
                BreakingNewsBaseMax = breakingNewsBaseMax,
                FadeProbability = fadeProbability,
                FadeReversalFactor = fadeReversalFactor,
                GapRatioMin = gapRatioMin,
                GapRatioMax = gapRatioMax,
                FadeOpenGapRatio = fadeOpenGapRatio,
                BreakingProbStart = breakingProbStart,
                BreakingProbStep = breakingProbStep,
                BreakingProbMax = breakingProbMax,
                MaxBreakingNewsPerDay = maxBreakingNewsPerDay,
                MaxBreakingNewsPerWeek = maxBreakingNewsPerWeek,
                BaseTimeScale = baseTimeScale,
                InGameSecondsPerTick = inGameSecondsPerTick,
                FamilyMoodBoostOnPassTime = familyMoodBoostOnPassTime,
                CursorSensitivity = cursorSensitivity,
                StartingCash = startingCash,
                StartingLoan = startingLoan,
                StartingFamilyMood = startingFamilyMood,
                MonthlyBillPercentMin = monthlyBillPercentMin,
                MonthlyBillPercentMax = monthlyBillPercentMax,
                MonthlyBillMinUsd = monthlyBillMinUsd,
                MonthlyBillMaxUsd = monthlyBillMaxUsd,
                MaxMissedBillsBeforeDefeat = maxMissedBillsBeforeDefeat,
                MonthlyLoanInterestRate = monthlyLoanInterestRate,
                MaxMissedEmisBeforeDefeat = maxMissedEmisBeforeDefeat,
                DailyMoodDecay = dailyMoodDecay,
                MissedBillMoodPenalty = missedBillMoodPenalty,
                MissedEmiMoodPenalty = missedEmiMoodPenalty,
                DefaultGiftMoodBoost = defaultGiftMoodBoost,
                MoodCollapseThreshold = moodCollapseThreshold,
                MaxFamilyTimePerMemberPerDay = maxFamilyTimePerMemberPerDay,
                FamilyTimeMinutesPerAction = familyTimeMinutesPerAction,
                PreSimTradingDays = preSimTradingDays,
                HistoricalBlurbCountMin = historicalBlurbCountMin,
                HistoricalBlurbCountMax = historicalBlurbCountMax,
                CatalystMorningProbability = catalystMorningProbability,
                CatalystBreakingProbability = catalystBreakingProbability,
                GuaranteeDay1Catalyst = guaranteeDay1Catalyst,
                CatalystMaterialityK = catalystMaterialityK,
                CatalystNegativeAsymmetry = catalystNegativeAsymmetry,
                CatalystVarianceMin = catalystVarianceMin,
                CatalystVarianceMax = catalystVarianceMax,
                CatalystStandardClamp = catalystStandardClamp,
                CatalystExtremeClamp = catalystExtremeClamp,
                CatalystGapRatioMin = catalystGapRatioMin,
                CatalystGapRatioMax = catalystGapRatioMax,
                CatalystFadeProbability = catalystFadeProbability,
                CatalystFadeOpenGapRatio = catalystFadeOpenGapRatio,
                CatalystFollowThroughFactor = catalystFollowThroughFactor,
                CatalystFollowThroughMinAbs = catalystFollowThroughMinAbs,
                CatalystBaseGovtContract = catalystBaseGovtContract,
                CatalystBaseMajorDeal = catalystBaseMajorDeal,
                CatalystBaseEarnings = catalystBaseEarnings,
                CatalystBaseLawsuitOrRecall = catalystBaseLawsuitOrRecall
            };
        }
    }
}
