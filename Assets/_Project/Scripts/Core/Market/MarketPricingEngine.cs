using System;
using System.Collections.Generic;
using StockSim.Core.Clock;
using StockSim.Core.News;

namespace StockSim.Core.Market
{
    public sealed class MarketPricingEngine
    {
        private readonly MarketBalanceSettings _settings;
        private readonly IRandomSource _rng;
        private readonly List<CompanyRuntimeState> _companies = new List<CompanyRuntimeState>();
        private readonly Dictionary<string, CompanyRuntimeState> _byId = new Dictionary<string, CompanyRuntimeState>(StringComparer.Ordinal);
        private ActiveSpikeAndFadeTip _activeSpikeAndFadeTip;

        public IReadOnlyList<CompanyRuntimeState> Companies => _companies;
        public IReadOnlyDictionary<string, CompanyRuntimeState> CompaniesById => _byId;
        public ActiveSpikeAndFadeTip ActiveSpikeAndFadeTip => _activeSpikeAndFadeTip;

        public void SetActiveSpikeAndFadeTip(ActiveSpikeAndFadeTip tip)
        {
            _activeSpikeAndFadeTip = tip;
            if (tip != null && tip.HasTriggered)
            {
                CompanyRuntimeState target = GetCompany(tip.CompanyId);
                if (target != null)
                {
                    target.TargetPrice = MathUtil.EnforcePriceFloor(
                        MathUtil.Round2(tip.EvaluateCurvePrice(GameClock.MarketCloseSeconds)));
                }
            }
        }

        public void ClearActiveSpikeAndFadeTip()
        {
            _activeSpikeAndFadeTip = null;
        }

        public MarketPricingEngine(MarketBalanceSettings settings, IRandomSource rng)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        public void Initialize(IReadOnlyList<CompanyDefinition> definitions)
        {
            _companies.Clear();
            _byId.Clear();

            if (definitions == null) return;

            for (int i = 0; i < definitions.Count; i++)
            {
                CompanyDefinition def = definitions[i];
                if (def == null) continue;
                var state = new CompanyRuntimeState(def);
                _companies.Add(state);
                _byId[def.CompanyId] = state;
            }
        }

        public CompanyRuntimeState GetCompany(string companyId)
        {
            if (string.IsNullOrEmpty(companyId)) return null;
            return _byId.TryGetValue(companyId, out CompanyRuntimeState state) ? state : null;
        }

        public NewsApplicationResult PrepareTradingDay(NewsEntryData morningNews, bool promotePreviousClose)
        {
            if (morningNews == null)
            {
                List<NewsApplicationResult> empty = PrepareTradingDayMulti(null, promotePreviousClose);
                return empty.Count > 0 ? empty[0] : new NewsApplicationResult(null, new List<SectorNewsOutcome>());
            }

            List<NewsApplicationResult> results = PrepareTradingDayMulti(new[] { morningNews }, promotePreviousClose);
            return results.Count > 0 ? results[0] : new NewsApplicationResult(morningNews, new List<SectorNewsOutcome>());
        }

        public List<NewsApplicationResult> PrepareTradingDayMulti(IReadOnlyList<NewsEntryData> morningNewsItems, bool promotePreviousClose)
        {
            _activeSpikeAndFadeTip = null;
            var results = new List<NewsApplicationResult>();
            var sectorOutcomesBySector = new Dictionary<MarketSector, SectorNewsOutcome>();
            var catalystByCompanyId = new Dictionary<string, NewsEntryData>(StringComparer.Ordinal);

            bool hasMacro = false;
            int macroSign = 1;
            double macroBaseMagnitude = 0.0d;
            double macroGapRatio = 0.0d;
            bool macroIsFade = false;

            if (morningNewsItems != null)
            {
                for (int i = 0; i < morningNewsItems.Count; i++)
                {
                    NewsEntryData item = morningNewsItems[i];
                    if (item == null) continue;

                    if (item.Tier == NewsTier.Macro)
                    {
                        if (!hasMacro)
                        {
                            hasMacro = true;
                            macroSign = item.IsPositiveMacro ? 1 : -1;
                            macroBaseMagnitude = _rng.NextRange(_settings.MacroMinImpact, _settings.MacroMaxImpact);
                            macroIsFade = _rng.NextDouble() < _settings.FadeProbability;
                            macroGapRatio = _rng.NextRange(_settings.GapRatioMin, _settings.GapRatioMax);
                        }
                        results.Add(new NewsApplicationResult(item, new List<SectorNewsOutcome>()));
                    }
                    else if (item.IsCompanyCatalyst && !string.IsNullOrEmpty(item.TargetCompanyId))
                    {
                        catalystByCompanyId[item.TargetCompanyId] = item;
                        results.Add(new NewsApplicationResult(item, new List<SectorNewsOutcome>()));
                    }
                    else
                    {
                        var itemOutcomes = new List<SectorNewsOutcome>();
                        RollSectorOutcomes(
                            item.PositiveSectors,
                            +1,
                            _settings.MorningNewsBaseMin,
                            _settings.MorningNewsBaseMax,
                            includeGapRatio: true,
                            sectorOutcomesBySector,
                            itemOutcomes);
                        RollSectorOutcomes(
                            item.NegativeSectors,
                            -1,
                            _settings.MorningNewsBaseMin,
                            _settings.MorningNewsBaseMax,
                            includeGapRatio: true,
                            sectorOutcomesBySector,
                            itemOutcomes);
                        results.Add(new NewsApplicationResult(item, itemOutcomes));
                    }
                }
            }

            for (int i = 0; i < _companies.Count; i++)
            {
                CompanyRuntimeState state = _companies[i];
                if (promotePreviousClose)
                {
                    state.PreviousClose = state.CurrentPrice;
                }

                state.TodayHourlyPoints.Clear();
                state.TodayIntradayPoints.Clear();
                state.AffectedByMorningNews = false;
                state.MorningFadeOccurred = false;
                state.HasNewsImpactToday = false;
                state.AccumulatedNewsTargetImpact = 0.0d;
                state.HasCatalystOverrideToday = false;
                state.ActiveCatalystClamp = 0.0d;

                double pendingFollowThrough = state.PendingFollowThroughImpact;
                state.PendingFollowThroughImpact = 0.0d;

                RiskTierBalance tier = _settings.GetTierBalance(state.Definition.RiskTier);

                double macroRaw = 0.0d;
                double macroEventImpact = 0.0d;
                double macroOpenImpact = 0.0d;
                if (hasMacro)
                {
                    macroRaw = macroSign * macroBaseMagnitude * tier.NewsMultiplier;
                    macroEventImpact = !macroIsFade ? macroRaw : -macroRaw * _settings.FadeReversalFactor;
                    macroOpenImpact = !macroIsFade ? macroEventImpact * macroGapRatio : macroRaw * _settings.FadeOpenGapRatio;
                }

                bool hasSectorHit = sectorOutcomesBySector.TryGetValue(state.Definition.Sector, out SectorNewsOutcome sectorOutcome);
                double sectorRaw = 0.0d;
                double sectorEventImpact = 0.0d;
                double sectorOpenImpact = 0.0d;
                if (hasSectorHit)
                {
                    sectorRaw = sectorOutcome.HeadlineSign * sectorOutcome.BaseMagnitude * tier.NewsMultiplier;
                    sectorEventImpact = !sectorOutcome.IsFade ? sectorRaw : -sectorRaw * _settings.FadeReversalFactor;
                    sectorOpenImpact = !sectorOutcome.IsFade ? sectorEventImpact * sectorOutcome.OpeningGapRatio : sectorRaw * _settings.FadeOpenGapRatio;
                }

                if (catalystByCompanyId.TryGetValue(state.Definition.CompanyId, out NewsEntryData catalyst))
                {
                    double variance = _rng.NextRange(_settings.CatalystVarianceMin, _settings.CatalystVarianceMax);
                    double day1Target = CatalystCalculator.CalculateDay1TargetPercent(
                        catalyst.CatalystType,
                        catalyst.DealValueUsd,
                        state.Definition.MarketCapitalizationUsd,
                        catalyst.IsPositiveCatalyst,
                        catalyst.IsExtremeCatalyst,
                        variance,
                        _settings);
                    bool isFade = _rng.NextDouble() < _settings.CatalystFadeProbability;
                    double gapRatio = _rng.NextRange(_settings.CatalystGapRatioMin, _settings.CatalystGapRatioMax);
                    double catalystClamp = catalyst.IsExtremeCatalyst
                        ? _settings.CatalystExtremeClamp
                        : _settings.CatalystStandardClamp;

                    double catalystImpact = !isFade ? day1Target : -day1Target * _settings.FadeReversalFactor;
                    double catalystOpenImpact = !isFade ? catalystImpact * gapRatio : day1Target * _settings.CatalystFadeOpenGapRatio;

                    // Combine Macro + Sector + Company Catalyst; catalyst clamp overrides sector RiskTier clamp!
                    double combinedTarget = catalystImpact + macroEventImpact + sectorEventImpact + pendingFollowThrough;
                    double clampedNetImpact = MathUtil.Clamp(combinedTarget, -catalystClamp, catalystClamp);

                    state.AffectedByMorningNews = true;
                    state.MorningFadeOccurred = isFade;
                    state.HasNewsImpactToday = true;
                    state.HasCatalystOverrideToday = true;
                    state.ActiveCatalystClamp = catalystClamp;
                    state.AccumulatedNewsTargetImpact = combinedTarget;
                    state.TargetPrice = MathUtil.EnforcePriceFloor(state.PreviousClose * (1.0d + clampedNetImpact));
                    state.OpenPrice = MathUtil.EnforcePriceFloor(
                        state.PreviousClose * (1.0d + MathUtil.Clamp(catalystOpenImpact + macroOpenImpact * 0.5d + sectorOpenImpact * 0.5d, -catalystClamp, catalystClamp)));

                    if (!isFade && Math.Abs(day1Target) >= _settings.CatalystFollowThroughMinAbs)
                    {
                        double clampedDay1 = MathUtil.Clamp(day1Target, -catalystClamp, catalystClamp);
                        state.PendingFollowThroughImpact = clampedDay1 * _settings.CatalystFollowThroughFactor;
                    }
                }
                else if (hasSectorHit || hasMacro)
                {
                    // Macro + Sector stacking clamped strictly by RiskTier.MaxClamp (with follow-through support)
                    double combinedImpact = macroEventImpact + sectorEventImpact + pendingFollowThrough;
                    double effectiveClamp = Math.Abs(pendingFollowThrough) > 1e-6d
                        ? Math.Max(tier.MaxClamp, Math.Abs(pendingFollowThrough) + tier.MaxClamp * 0.5d)
                        : tier.MaxClamp;
                    double clampedNetImpact = MathUtil.Clamp(combinedImpact, -effectiveClamp, effectiveClamp);

                    // Preserve exact historical OpenPrice formula when only a single sector story hits (zero macro)
                    double openDelta;
                    if (!hasMacro && hasSectorHit)
                    {
                        openDelta = !sectorOutcome.IsFade
                            ? clampedNetImpact * sectorOutcome.OpeningGapRatio
                            : sectorRaw * _settings.FadeOpenGapRatio;
                    }
                    else
                    {
                        openDelta = MathUtil.Clamp(macroOpenImpact + sectorOpenImpact, -effectiveClamp, effectiveClamp);
                    }

                    state.AffectedByMorningNews = hasSectorHit || hasMacro;
                    state.MorningFadeOccurred = hasSectorHit ? sectorOutcome.IsFade : macroIsFade;
                    state.HasNewsImpactToday = true;
                    state.AccumulatedNewsTargetImpact = combinedImpact;
                    state.TargetPrice = MathUtil.EnforcePriceFloor(state.PreviousClose * (1.0d + clampedNetImpact));
                    state.OpenPrice = MathUtil.EnforcePriceFloor(state.PreviousClose * (1.0d + openDelta));
                }
                else
                {
                    double normalImpact = _rng.NextRange(-tier.NormalDailyRange, tier.NormalDailyRange);
                    if (Math.Abs(pendingFollowThrough) > 1e-6d)
                    {
                        double combined = pendingFollowThrough + normalImpact * 0.35d;
                        double followClamp = Math.Max(tier.MaxClamp, Math.Abs(pendingFollowThrough) * 1.25d);
                        double netFollow = MathUtil.Clamp(combined, -followClamp, followClamp);
                        state.HasNewsImpactToday = true;
                        state.AccumulatedNewsTargetImpact = netFollow;
                        state.OpenPrice = state.PreviousClose;
                        state.TargetPrice = MathUtil.EnforcePriceFloor(state.PreviousClose * (1.0d + netFollow));
                    }
                    else
                    {
                        state.OpenPrice = state.PreviousClose;
                        state.TargetPrice = MathUtil.EnforcePriceFloor(state.PreviousClose * (1.0d + normalImpact));
                    }
                }
            }

            return results;
        }

        public NewsApplicationResult ApplyBreakingNews(NewsEntryData breakingNews)
        {
            var outcomesBySector = new Dictionary<MarketSector, SectorNewsOutcome>();
            var outcomeList = new List<SectorNewsOutcome>();

            if (breakingNews == null)
            {
                return new NewsApplicationResult(null, outcomeList);
            }

            if (breakingNews.IsCompanyCatalyst && !string.IsNullOrEmpty(breakingNews.TargetCompanyId))
            {
                CompanyRuntimeState target = GetCompany(breakingNews.TargetCompanyId);
                if (target != null)
                {
                    double variance = _rng.NextRange(_settings.CatalystVarianceMin, _settings.CatalystVarianceMax);
                    double day1Target = CatalystCalculator.CalculateDay1TargetPercent(
                        breakingNews.CatalystType,
                        breakingNews.DealValueUsd,
                        target.Definition.MarketCapitalizationUsd,
                        breakingNews.IsPositiveCatalyst,
                        breakingNews.IsExtremeCatalyst,
                        variance,
                        _settings);
                    bool isFade = _rng.NextDouble() < _settings.CatalystFadeProbability;
                    double breakingImpact = !isFade
                        ? day1Target
                        : -day1Target * _settings.FadeReversalFactor;
                    double catalystClamp = breakingNews.IsExtremeCatalyst
                        ? _settings.CatalystExtremeClamp
                        : _settings.CatalystStandardClamp;

                    target.AccumulatedNewsTargetImpact += breakingImpact;
                    target.HasNewsImpactToday = true;
                    target.HasCatalystOverrideToday = true;
                    target.ActiveCatalystClamp = Math.Max(target.ActiveCatalystClamp, catalystClamp);

                    double clampedNet = MathUtil.Clamp(
                        target.AccumulatedNewsTargetImpact,
                        -target.ActiveCatalystClamp,
                        target.ActiveCatalystClamp);
                    target.TargetPrice = MathUtil.EnforcePriceFloor(target.PreviousClose * (1.0d + clampedNet));

                    if (!isFade && Math.Abs(day1Target) >= _settings.CatalystFollowThroughMinAbs)
                    {
                        double clampedBreakingOnly = MathUtil.Clamp(day1Target, -catalystClamp, catalystClamp);
                        target.PendingFollowThroughImpact += clampedBreakingOnly * _settings.CatalystFollowThroughFactor;
                    }
                }

                return new NewsApplicationResult(breakingNews, outcomeList);
            }

            RollSectorOutcomes(
                breakingNews.PositiveSectors,
                +1,
                _settings.BreakingNewsBaseMin,
                _settings.BreakingNewsBaseMax,
                includeGapRatio: false,
                outcomesBySector,
                outcomeList);
            RollSectorOutcomes(
                breakingNews.NegativeSectors,
                -1,
                _settings.BreakingNewsBaseMin,
                _settings.BreakingNewsBaseMax,
                includeGapRatio: false,
                outcomesBySector,
                outcomeList);

            for (int i = 0; i < _companies.Count; i++)
            {
                CompanyRuntimeState state = _companies[i];
                if (!outcomesBySector.TryGetValue(state.Definition.Sector, out SectorNewsOutcome outcome))
                {
                    continue; // Unaffected sectors keep existing TargetPrice unchanged.
                }

                RiskTierBalance tier = _settings.GetTierBalance(state.Definition.RiskTier);
                double rawImpact = outcome.HeadlineSign * outcome.BaseMagnitude * tier.NewsMultiplier;
                double breakingImpact = !outcome.IsFade
                    ? rawImpact
                    : -rawImpact * _settings.FadeReversalFactor;

                // Combine morning news impact (if any) + breaking news impact relative to PreviousClose.
                state.AccumulatedNewsTargetImpact += breakingImpact;
                state.HasNewsImpactToday = true;

                double effectiveClamp = state.HasCatalystOverrideToday
                    ? Math.Max(tier.MaxClamp, state.ActiveCatalystClamp)
                    : tier.MaxClamp;
                double clampedNetImpact = MathUtil.Clamp(state.AccumulatedNewsTargetImpact, -effectiveClamp, effectiveClamp);
                state.TargetPrice = MathUtil.EnforcePriceFloor(state.PreviousClose * (1.0d + clampedNetImpact));
            }

            return new NewsApplicationResult(breakingNews, outcomeList);
        }

        public void OnMarketOpen()
        {
            for (int i = 0; i < _companies.Count; i++)
            {
                CompanyRuntimeState state = _companies[i];
                state.CurrentPrice = state.OpenPrice;
                state.TodayIntradayPoints.Clear();
                state.TodayIntradayPoints.Add(new IntradayPricePoint(GameClock.MarketOpenSeconds, state.OpenPrice));
            }
        }

        public void StepPricingTick(double currentInGameSeconds)
        {
            StepPricingTick(currentInGameSeconds, 1.0d);
        }

        public void StepPricingTick(double currentInGameSeconds, double speedMultiplier)
        {
            double clampedSec = MathUtil.Clamp(currentInGameSeconds, GameClock.MarketOpenSeconds, GameClock.MarketCloseSeconds);
            double t = MathUtil.Clamp01(
                (currentInGameSeconds - GameClock.MarketOpenSeconds) / GameClock.MarketDurationSeconds);

            if (t >= 1.0d)
            {
                for (int i = 0; i < _companies.Count; i++)
                {
                    CompanyRuntimeState state = _companies[i];
                    state.CurrentPrice = state.TargetPrice;
                    AppendIntradayPoint(state, GameClock.MarketCloseSeconds, state.CurrentPrice);
                }
                return;
            }

            double effectiveTickSeconds = Math.Max(1.0d, _settings.InGameSecondsPerTick * Math.Max(1.0d, speedMultiplier));
            int ticksRemaining = Math.Max(
                1,
                (int)Math.Ceiling((GameClock.MarketCloseSeconds - currentInGameSeconds) / effectiveTickSeconds));

            for (int i = 0; i < _companies.Count; i++)
            {
                CompanyRuntimeState state = _companies[i];
                if (_activeSpikeAndFadeTip != null
                    && _activeSpikeAndFadeTip.HasTriggered
                    && clampedSec >= _activeSpikeAndFadeTip.TriggerSeconds - 1e-7d
                    && string.Equals(state.Definition.CompanyId, _activeSpikeAndFadeTip.CompanyId, StringComparison.Ordinal))
                {
                    double curvePrice = _activeSpikeAndFadeTip.EvaluateCurvePrice(clampedSec);
                    state.CurrentPrice = MathUtil.EnforcePriceFloor(MathUtil.Round2(curvePrice));
                    AppendIntradayPoint(state, clampedSec, state.CurrentPrice);
                    continue;
                }

                RiskTierBalance tier = _settings.GetTierBalance(state.Definition.RiskTier);

                double drift = (state.TargetPrice - state.CurrentPrice) / ticksRemaining;
                double noiseAmp = state.CurrentPrice * tier.IntradayNoiseFactor * (1.0d - t);
                double noise = _rng.NextRange(-noiseAmp, noiseAmp);

                state.CurrentPrice = MathUtil.EnforcePriceFloor(state.CurrentPrice + drift + noise);
                AppendIntradayPoint(state, clampedSec, state.CurrentPrice);
            }
        }

        public void RecordHourlyPoint(int hour)
        {
            for (int i = 0; i < _companies.Count; i++)
            {
                CompanyRuntimeState state = _companies[i];
                bool exists = false;
                for (int j = 0; j < state.TodayHourlyPoints.Count; j++)
                {
                    if (state.TodayHourlyPoints[j].Hour == hour)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    state.TodayHourlyPoints.Add(new HourlyPricePoint(hour, state.CurrentPrice));
                }
            }
        }

        public void OnMarketClose(int dayNumber, string dateIso)
        {
            for (int i = 0; i < _companies.Count; i++)
            {
                CompanyRuntimeState state = _companies[i];
                state.CurrentPrice = state.TargetPrice;
                AppendIntradayPoint(state, GameClock.MarketCloseSeconds, state.TargetPrice);
                state.DailyClosingHistory.Add(new DailyClosingPrice(dayNumber, dateIso, state.CurrentPrice));
            }
            _activeSpikeAndFadeTip = null;
        }

        private static void AppendIntradayPoint(CompanyRuntimeState state, double inGameSeconds, double price)
        {
            List<IntradayPricePoint> list = state.TodayIntradayPoints;
            if (list.Count == 0)
            {
                list.Add(new IntradayPricePoint(GameClock.MarketOpenSeconds, state.OpenPrice));
            }

            if (inGameSeconds <= GameClock.MarketOpenSeconds + 1e-3d)
            {
                // Never overwrite the 10:00 AM OpenPrice anchor.
                return;
            }

            IntradayPricePoint last = list[list.Count - 1];
            if (Math.Abs(inGameSeconds - last.InGameSeconds) <= 1e-3d)
            {
                list[list.Count - 1] = new IntradayPricePoint(last.InGameSeconds, price);
            }
            else if (inGameSeconds > last.InGameSeconds)
            {
                list.Add(new IntradayPricePoint(inGameSeconds, price));
            }
        }

        private void RollSectorOutcomes(
            IReadOnlyList<MarketSector> sectors,
            int headlineSign,
            double minBase,
            double maxBase,
            bool includeGapRatio,
            Dictionary<MarketSector, SectorNewsOutcome> bySector,
            List<SectorNewsOutcome> list)
        {
            if (sectors == null) return;

            for (int i = 0; i < sectors.Count; i++)
            {
                MarketSector sector = sectors[i];
                if (bySector.ContainsKey(sector)) continue;

                double baseMag = _rng.NextRange(minBase, maxBase);
                bool isFade = _rng.NextDouble() < _settings.FadeProbability;
                double gapRatio = includeGapRatio
                    ? _rng.NextRange(_settings.GapRatioMin, _settings.GapRatioMax)
                    : 0.0d;

                var outcome = new SectorNewsOutcome(sector, headlineSign, baseMag, isFade, gapRatio);
                bySector[sector] = outcome;
                list.Add(outcome);
            }
        }
    }
}
