using System;
using System.Collections.Generic;
using StockSim.Core.Clock;
using StockSim.Core.Market;

namespace StockSim.Core.News
{
    public sealed class ActiveSpikeAndFadeTip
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

        public double PeakPrice => MathUtil.EnforcePriceFloor(EntryPrice + TargetGainUsd);

        /// <summary>
        /// Deterministic SpikeAndFade curve:
        /// - Before TriggerSeconds: EntryPrice
        /// - Climb (60-90 min): smooth cosine ease from EntryPrice to EntryPrice + TargetGainUsd
        /// - Peak Hold (~15 min): holds cleanly at EntryPrice + TargetGainUsd
        /// - Fade: smooth cosine ease from peak back toward EntryPrice
        /// </summary>
        public double EvaluateCurvePrice(double currentInGameSeconds)
        {
            double entry = MathUtil.EnforcePriceFloor(EntryPrice);
            double peak = MathUtil.EnforcePriceFloor(entry + TargetGainUsd);
            double elapsed = currentInGameSeconds - TriggerSeconds;
            if (elapsed <= 0.0d)
            {
                return entry;
            }

            double climb = Math.Max(60.0d, ClimbDurationSeconds);
            double hold = Math.Max(0.0d, PeakHoldSeconds);
            double fade = Math.Max(60.0d, FadeDurationSeconds);

            if (elapsed <= climb)
            {
                double u = MathUtil.Clamp01(elapsed / climb);
                double eased = 0.5d - 0.5d * Math.Cos(Math.PI * u);
                return entry + (peak - entry) * eased;
            }

            if (elapsed <= climb + hold)
            {
                return peak;
            }

            double fadeElapsed = elapsed - (climb + hold);
            double fu = MathUtil.Clamp01(fadeElapsed / fade);
            double fadeEase = 0.5d - 0.5d * Math.Cos(Math.PI * fu);
            return peak - (peak - entry) * fadeEase;
        }
    }

    public sealed class WifeTipSchedulerSnapshot
    {
        public bool OnboardingTipTriggered { get; set; }
        public int OnboardingScheduledTradingDay { get; set; } = 1;
        public int TradingDaysElapsed { get; set; }
        public int CooldownTradingDaysRemaining { get; set; }
        public string TipRngState { get; set; } = "0";
        public ActiveSpikeAndFadeTip ScheduledTipToday { get; set; }
    }

    /// <summary>
    /// Independent RNG scheduler for Wife insider tips (SpikeAndFade intraday curve).
    /// Never shifts core market/news RNG sequences and never writes to Today's News.
    /// </summary>
    public sealed class WifeTipScheduler
    {
        private const double TipWindowStartSeconds = 36900.0d; // 10:15 AM
        private const double TipWindowEndSeconds = 48600.0d;   // 1:30 PM

        private readonly MarketBalanceSettings _settings;
        private readonly SeededRandomSource _tipRng;

        public bool OnboardingTipTriggered { get; private set; }
        public int OnboardingScheduledTradingDay { get; private set; }
        public int TradingDaysElapsed { get; private set; }
        public int CooldownTradingDaysRemaining { get; private set; }
        public ActiveSpikeAndFadeTip ScheduledTipToday { get; private set; }

        public WifeTipScheduler(MarketBalanceSettings settings, ulong baseSeed)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            ulong tipSeed = (baseSeed == 0UL ? 7UL : baseSeed) ^ 0x71F0E123456789ABUL;
            _tipRng = new SeededRandomSource(tipSeed);

            int maxDay = Math.Max(1, _settings.OnboardingTipMaxDay);
            OnboardingScheduledTradingDay = _tipRng.NextInt(1, maxDay + 1);
            TradingDaysElapsed = 0;
            CooldownTradingDaysRemaining = 0;
        }

        public void OnNewTradingDay(bool isWeekday, int wifeMood, IReadOnlyList<CompanyRuntimeState> companies)
        {
            ScheduledTipToday = null;
            if (!isWeekday || companies == null || companies.Count == 0)
            {
                return;
            }

            TradingDaysElapsed++;

            bool shouldSchedule = false;
            if (!OnboardingTipTriggered && TradingDaysElapsed >= OnboardingScheduledTradingDay)
            {
                shouldSchedule = true;
            }
            else if (OnboardingTipTriggered)
            {
                if (CooldownTradingDaysRemaining > 0)
                {
                    CooldownTradingDaysRemaining--;
                }
                else if (wifeMood > _settings.WifeTipMinMood)
                {
                    shouldSchedule = _tipRng.NextDouble() < _settings.WifeHighMoodTipChance;
                }
            }

            if (!shouldSchedule)
            {
                return;
            }

            CompanyRuntimeState picked = PickTargetCompany(companies);
            if (picked == null)
            {
                return;
            }

            int climbMin = Math.Max(15, _settings.TipClimbMinMinutes);
            int climbMax = Math.Max(climbMin, _settings.TipClimbMaxMinutes);
            int climbMinutes = _tipRng.NextInt(climbMin, climbMax + 1);
            int holdMinutes = Math.Max(5, _settings.TipPeakHoldMinutes);
            int fadeMinutes = Math.Max(15, _settings.TipFadeMinutes);

            double climbSec = climbMinutes * 60.0d;
            double holdSec = holdMinutes * 60.0d;
            double fadeSec = fadeMinutes * 60.0d;

            // Ensure climb + peak finish comfortably before 4:00 PM market close
            double latestTrigger = Math.Max(TipWindowStartSeconds, GameClock.MarketCloseSeconds - climbSec - holdSec - 900.0d);
            double windowEnd = Math.Min(TipWindowEndSeconds, latestTrigger);
            double triggerSec = MathUtil.Round2(_tipRng.NextRange(TipWindowStartSeconds, Math.Max(TipWindowStartSeconds, windowEnd)));

            double gain = Math.Max(0.50d, _settings.TipTargetGainUsd);
            ScheduledTipToday = new ActiveSpikeAndFadeTip
            {
                CompanyId = picked.Definition.CompanyId,
                CompanyName = picked.Definition.CompanyName,
                Ticker = picked.Definition.Ticker,
                TriggerSeconds = triggerSec,
                HasTriggered = false,
                EntryPrice = picked.CurrentPrice,
                TargetGainUsd = gain,
                ClimbDurationSeconds = climbSec,
                PeakHoldSeconds = holdSec,
                FadeDurationSeconds = fadeSec,
                SpokenMessage = $"Honey, my friend told me - buy {picked.Definition.CompanyName} ({picked.Definition.Ticker}) now and sell when we hit an upside of $3 profit."
            };
        }

        public double? GetPendingTipTriggerSeconds()
        {
            if (ScheduledTipToday != null && !ScheduledTipToday.HasTriggered && ScheduledTipToday.TriggerSeconds >= 0.0d)
            {
                return ScheduledTipToday.TriggerSeconds;
            }
            return null;
        }

        public ActiveSpikeAndFadeTip TryTriggerScheduledTip(double currentInGameSeconds, MarketPricingEngine pricingEngine)
        {
            if (ScheduledTipToday == null || ScheduledTipToday.HasTriggered || pricingEngine == null)
            {
                return null;
            }

            if (currentInGameSeconds >= ScheduledTipToday.TriggerSeconds - 1e-7d)
            {
                CompanyRuntimeState target = pricingEngine.GetCompany(ScheduledTipToday.CompanyId);
                if (target == null)
                {
                    ScheduledTipToday = null;
                    return null;
                }

                ScheduledTipToday.EntryPrice = MathUtil.EnforcePriceFloor(target.CurrentPrice);
                ScheduledTipToday.TriggerSeconds = Math.Max(GameClock.MarketOpenSeconds, MathUtil.Round2(currentInGameSeconds));
                ScheduledTipToday.HasTriggered = true;

                OnboardingTipTriggered = true;
                CooldownTradingDaysRemaining = Math.Max(0, _settings.WifeTipCooldownTradingDays);

                pricingEngine.SetActiveSpikeAndFadeTip(ScheduledTipToday);
                return ScheduledTipToday;
            }

            return null;
        }

        /// <summary>
        /// Forces a specific tip immediately (useful for deterministic testing or scripted triggers).
        /// </summary>
        public ActiveSpikeAndFadeTip ScheduleImmediateTip(
            string companyId,
            double triggerSeconds,
            MarketPricingEngine pricingEngine,
            int climbMinutes = 75,
            int holdMinutes = 15,
            int fadeMinutes = 75)
        {
            CompanyRuntimeState target = pricingEngine?.GetCompany(companyId);
            if (target == null) return null;

            double gain = Math.Max(0.50d, _settings.TipTargetGainUsd);
            ScheduledTipToday = new ActiveSpikeAndFadeTip
            {
                CompanyId = target.Definition.CompanyId,
                CompanyName = target.Definition.CompanyName,
                Ticker = target.Definition.Ticker,
                TriggerSeconds = triggerSeconds,
                HasTriggered = false,
                EntryPrice = MathUtil.EnforcePriceFloor(target.CurrentPrice),
                TargetGainUsd = gain,
                ClimbDurationSeconds = Math.Max(60.0d, climbMinutes * 60.0d),
                PeakHoldSeconds = Math.Max(0.0d, holdMinutes * 60.0d),
                FadeDurationSeconds = Math.Max(60.0d, fadeMinutes * 60.0d),
                SpokenMessage = $"Honey, my friend told me - buy {target.Definition.CompanyName} ({target.Definition.Ticker}) now and sell when we hit an upside of $3 profit."
            };
            return ScheduledTipToday;
        }

        private CompanyRuntimeState PickTargetCompany(IReadOnlyList<CompanyRuntimeState> companies)
        {
            double minP = _settings.OnboardingTipMinPrice;
            double maxP = _settings.OnboardingTipMaxPrice;
            double midTarget = (minP + maxP) * 0.5d;

            var inBand = new List<CompanyRuntimeState>();
            CompanyRuntimeState closest = null;
            double bestDist = double.MaxValue;

            for (int i = 0; i < companies.Count; i++)
            {
                CompanyRuntimeState c = companies[i];
                if (c == null) continue;
                double p = c.PreviousClose > 0.0d ? c.PreviousClose : c.CurrentPrice;
                if (p >= minP && p <= maxP)
                {
                    inBand.Add(c);
                }

                double dist = Math.Abs(p - midTarget);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    closest = c;
                }
            }

            if (inBand.Count > 0)
            {
                return inBand[_tipRng.NextInt(0, inBand.Count)];
            }
            return closest;
        }

        public WifeTipSchedulerSnapshot CreateSnapshot()
        {
            return new WifeTipSchedulerSnapshot
            {
                OnboardingTipTriggered = OnboardingTipTriggered,
                OnboardingScheduledTradingDay = OnboardingScheduledTradingDay,
                TradingDaysElapsed = TradingDaysElapsed,
                CooldownTradingDaysRemaining = CooldownTradingDaysRemaining,
                TipRngState = _tipRng.State.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ScheduledTipToday = ScheduledTipToday == null
                    ? null
                    : new ActiveSpikeAndFadeTip
                    {
                        CompanyId = ScheduledTipToday.CompanyId,
                        CompanyName = ScheduledTipToday.CompanyName,
                        Ticker = ScheduledTipToday.Ticker,
                        TriggerSeconds = ScheduledTipToday.TriggerSeconds,
                        HasTriggered = ScheduledTipToday.HasTriggered,
                        EntryPrice = ScheduledTipToday.EntryPrice,
                        TargetGainUsd = ScheduledTipToday.TargetGainUsd,
                        ClimbDurationSeconds = ScheduledTipToday.ClimbDurationSeconds,
                        PeakHoldSeconds = ScheduledTipToday.PeakHoldSeconds,
                        FadeDurationSeconds = ScheduledTipToday.FadeDurationSeconds,
                        SpokenMessage = ScheduledTipToday.SpokenMessage
                    }
            };
        }

        public void RestoreSnapshot(WifeTipSchedulerSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            OnboardingTipTriggered = snapshot.OnboardingTipTriggered;
            OnboardingScheduledTradingDay = Math.Max(1, snapshot.OnboardingScheduledTradingDay);
            TradingDaysElapsed = Math.Max(0, snapshot.TradingDaysElapsed);
            CooldownTradingDaysRemaining = Math.Max(0, snapshot.CooldownTradingDaysRemaining);

            if (ulong.TryParse(snapshot.TipRngState, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out ulong state) && state != 0UL)
            {
                _tipRng.State = state;
            }

            ScheduledTipToday = snapshot.ScheduledTipToday == null
                ? null
                : new ActiveSpikeAndFadeTip
                {
                    CompanyId = snapshot.ScheduledTipToday.CompanyId ?? string.Empty,
                    CompanyName = snapshot.ScheduledTipToday.CompanyName ?? string.Empty,
                    Ticker = snapshot.ScheduledTipToday.Ticker ?? string.Empty,
                    TriggerSeconds = snapshot.ScheduledTipToday.TriggerSeconds,
                    HasTriggered = snapshot.ScheduledTipToday.HasTriggered,
                    EntryPrice = snapshot.ScheduledTipToday.EntryPrice,
                    TargetGainUsd = snapshot.ScheduledTipToday.TargetGainUsd,
                    ClimbDurationSeconds = snapshot.ScheduledTipToday.ClimbDurationSeconds,
                    PeakHoldSeconds = snapshot.ScheduledTipToday.PeakHoldSeconds,
                    FadeDurationSeconds = snapshot.ScheduledTipToday.FadeDurationSeconds,
                    SpokenMessage = snapshot.ScheduledTipToday.SpokenMessage ?? string.Empty
                };
        }
    }
}
