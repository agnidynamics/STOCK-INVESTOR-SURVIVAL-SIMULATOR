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

        public IReadOnlyList<CompanyRuntimeState> Companies => _companies;
        public IReadOnlyDictionary<string, CompanyRuntimeState> CompaniesById => _byId;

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
            var outcomesBySector = new Dictionary<MarketSector, SectorNewsOutcome>();
            var outcomeList = new List<SectorNewsOutcome>();

            if (morningNews != null)
            {
                RollSectorOutcomes(
                    morningNews.PositiveSectors,
                    +1,
                    _settings.MorningNewsBaseMin,
                    _settings.MorningNewsBaseMax,
                    includeGapRatio: true,
                    outcomesBySector,
                    outcomeList);
                RollSectorOutcomes(
                    morningNews.NegativeSectors,
                    -1,
                    _settings.MorningNewsBaseMin,
                    _settings.MorningNewsBaseMax,
                    includeGapRatio: true,
                    outcomesBySector,
                    outcomeList);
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

                RiskTierBalance tier = _settings.GetTierBalance(state.Definition.RiskTier);

                if (outcomesBySector.TryGetValue(state.Definition.Sector, out SectorNewsOutcome outcome))
                {
                    double rawImpact = outcome.HeadlineSign * outcome.BaseMagnitude * tier.NewsMultiplier;
                    double eventTargetImpact = !outcome.IsFade
                        ? rawImpact
                        : -rawImpact * _settings.FadeReversalFactor;

                    double clampedNetImpact = MathUtil.Clamp(eventTargetImpact, -tier.MaxClamp, tier.MaxClamp);

                    state.AffectedByMorningNews = true;
                    state.MorningFadeOccurred = outcome.IsFade;
                    state.HasNewsImpactToday = true;
                    state.AccumulatedNewsTargetImpact = eventTargetImpact;
                    state.TargetPrice = MathUtil.EnforcePriceFloor(state.PreviousClose * (1.0d + clampedNetImpact));

                    if (!outcome.IsFade)
                    {
                        state.OpenPrice = MathUtil.EnforcePriceFloor(
                            state.PreviousClose * (1.0d + clampedNetImpact * outcome.OpeningGapRatio));
                    }
                    else
                    {
                        state.OpenPrice = MathUtil.EnforcePriceFloor(
                            state.PreviousClose * (1.0d + rawImpact * _settings.FadeOpenGapRatio));
                    }
                }
                else
                {
                    // Unaffected companies: no opening gap, pure normal daily drift.
                    double normalImpact = _rng.NextRange(-tier.NormalDailyRange, tier.NormalDailyRange);
                    state.OpenPrice = state.PreviousClose;
                    state.TargetPrice = MathUtil.EnforcePriceFloor(state.PreviousClose * (1.0d + normalImpact));
                }
            }

            return new NewsApplicationResult(morningNews, outcomeList);
        }

        public NewsApplicationResult ApplyBreakingNews(NewsEntryData breakingNews)
        {
            var outcomesBySector = new Dictionary<MarketSector, SectorNewsOutcome>();
            var outcomeList = new List<SectorNewsOutcome>();

            if (breakingNews == null)
            {
                return new NewsApplicationResult(null, outcomeList);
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

                double clampedNetImpact = MathUtil.Clamp(state.AccumulatedNewsTargetImpact, -tier.MaxClamp, tier.MaxClamp);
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
