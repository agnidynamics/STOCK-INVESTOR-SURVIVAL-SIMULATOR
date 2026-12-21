using System;
using System.Collections.Generic;
using System.Globalization;

namespace StockSim.Core.Market
{
    /// <summary>
    /// Pre-simulates 60 trading days of realistic closing history and dated historical blurbs
    /// before Day 1 6:00 AM so Lifetime charts and company research metrics are immediately populated.
    /// </summary>
    public static class HistoricalMarketPreSimulator
    {
        private static readonly string[] PositiveReasons =
        {
            "Strong enterprise contract renewals boosted revenue visibility",
            "Quarterly earnings beat consensus expectations on firmer margins",
            "Management raised full-year shipment and backlog guidance",
            "Major institutional buyers accumulated shares after investor briefing",
            "New product rollout exceeded initial commercial adoption targets",
            "Cost efficiency measures lifted operating margin ahead of schedule"
        };

        private static readonly string[] NegativeReasons =
        {
            "Q1 supply bottleneck weighed on quarterly gross margins",
            "Delayed client procurement pushed milestone billing into next quarter",
            "Heightened input cost inflation pressured near-term profit outlook",
            "Analyst downgrade cited slower short-term unit volume growth",
            "Regulatory review extended commercialization timelines",
            "Profit-taking followed elevated multi-week valuation multiples"
        };

        public static void PreSimulate(
            IReadOnlyList<CompanyRuntimeState> companies,
            MarketBalanceSettings settings,
            DateTime day1Date,
            ulong seed)
        {
            if (companies == null || companies.Count == 0 || settings == null) return;
            int totalDays = settings.PreSimTradingDays;
            if (totalDays <= 0) return;

            ulong safeSeed = seed != 0UL ? seed : 7UL;
            var rng = new SeededRandomSource(safeSeed ^ 0x51A7F00D9E3779B9UL);

            // Build chronological list of `totalDays` weekday trading dates strictly before Day 1.
            var dates = new List<DateTime>(totalDays);
            DateTime cursor = day1Date.Date.AddDays(-1);
            while (dates.Count < totalDays)
            {
                if (cursor.DayOfWeek != DayOfWeek.Saturday && cursor.DayOfWeek != DayOfWeek.Sunday)
                {
                    dates.Add(cursor);
                }
                cursor = cursor.AddDays(-1);
            }
            dates.Reverse();

            // Assign deterministic archetypes per company tier.
            var steadyOrRiskyIndices = new List<int>(companies.Count);
            var safeIndices = new List<int>(companies.Count);
            for (int i = 0; i < companies.Count; i++)
            {
                if (companies[i].Definition.RiskTier == RiskTier.Safe)
                {
                    safeIndices.Add(i);
                }
                else
                {
                    steadyOrRiskyIndices.Add(i);
                }
            }

            Shuffle(safeIndices, rng);
            Shuffle(steadyOrRiskyIndices, rng);

            for (int k = 0; k < safeIndices.Count; k++)
            {
                CompanyRuntimeState state = companies[safeIndices[k]];
                ChartArchetype arch;
                int mod = k % 10;
                if (mod < 7) arch = ChartArchetype.SteadyBlueChip;
                else if (mod < 9) arch = ChartArchetype.RangeBound;
                else arch = ChartArchetype.OversoldPullback;
                SimulateCompany(state, arch, dates, settings, rng);
            }

            for (int k = 0; k < steadyOrRiskyIndices.Count; k++)
            {
                CompanyRuntimeState state = companies[steadyOrRiskyIndices[k]];
                ChartArchetype arch;
                switch (k % 7)
                {
                    case 0:
                    case 4:
                        arch = ChartArchetype.OversoldPullback;
                        break;
                    case 1:
                    case 5:
                        arch = ChartArchetype.OverheatedRunner;
                        break;
                    case 2:
                    case 6:
                        arch = ChartArchetype.RangeBound;
                        break;
                    default:
                        arch = ChartArchetype.SteadyBlueChip;
                        break;
                }
                SimulateCompany(state, arch, dates, settings, rng);
            }
        }

        private static void SimulateCompany(
            CompanyRuntimeState state,
            ChartArchetype archetype,
            List<DateTime> dates,
            MarketBalanceSettings settings,
            IRandomSource rng)
        {
            int n = dates.Count;
            double basePrice = MathUtil.EnforcePriceFloor(state.Definition.InitialSharePrice);
            double[] closes = new double[n];
            int midIdx = Math.Max(1, n - 31); // n - 1 - 30 = 29 when n = 60

            double tierVol = state.Definition.RiskTier == RiskTier.Safe
                ? 0.008d
                : (state.Definition.RiskTier == RiskTier.Steady ? 0.015d : 0.025d);

            // First leg: days [0 .. midIdx]
            double startAnchor = MathUtil.EnforcePriceFloor(basePrice * rng.NextRange(0.94d, 1.06d));
            closes[0] = MathUtil.Round2(startAnchor);

            double firstLegDailyDrift = archetype == ChartArchetype.SteadyBlueChip
                ? rng.NextRange(0.0005d, 0.0020d)
                : rng.NextRange(-0.0020d, 0.0025d);

            for (int d = 1; d <= midIdx; d++)
            {
                double stepRet = firstLegDailyDrift + rng.NextRange(-tierVol, tierVol);
                if (rng.NextDouble() < 0.08d)
                {
                    stepRet += rng.NextRange(-tierVol * 1.8d, tierVol * 1.8d);
                }
                closes[d] = MathUtil.EnforcePriceFloor(MathUtil.Round2(closes[d - 1] * (1.0d + stepRet)));
            }

            // Second leg (past 30 trading days): days [midIdx + 1 .. n - 1]
            int tailDays = n - 1 - midIdx;
            double desired30DReturn = GetDesired30DReturn(archetype, rng);
            double midPrice = closes[midIdx];
            double targetFinal = MathUtil.EnforcePriceFloor(midPrice * (1.0d + desired30DReturn));

            // Walk with controlled daily drift + organic volatility + mean-reversion toward targetFinal
            double cur = midPrice;
            for (int d = midIdx + 1; d < n; d++)
            {
                int remaining = Math.Max(1, n - d);
                double neededTotal = targetFinal / Math.Max(1.0d, cur);
                double perStepDrift = Math.Pow(Math.Max(0.25d, neededTotal), 1.0d / remaining) - 1.0d;

                double noise;
                if (archetype == ChartArchetype.RangeBound)
                {
                    double phase = ((double)(d - midIdx) / Math.Max(1, tailDays)) * Math.PI * 3.0d;
                    noise = Math.Sin(phase) * tierVol * 1.4d + rng.NextRange(-tierVol * 0.7d, tierVol * 0.7d);
                }
                else
                {
                    noise = rng.NextRange(-tierVol, tierVol);
                    if (rng.NextDouble() < 0.12d)
                    {
                        double signBias = archetype == ChartArchetype.OversoldPullback ? -1.0d
                            : (archetype == ChartArchetype.OverheatedRunner ? 1.0d : (rng.NextDouble() < 0.5d ? -1.0d : 1.0d));
                        noise += signBias * rng.NextRange(tierVol * 1.2d, tierVol * 2.4d);
                    }
                }

                // Taper noise on the final 2 steps so rounding lands cleanly inside the archetype band
                double taper = remaining <= 2 ? 0.15d : 1.0d;
                double rawNext = cur * (1.0d + perStepDrift + noise * taper);
                cur = MathUtil.EnforcePriceFloor(MathUtil.Round2(rawNext));
                closes[d] = cur;
            }

            // Guarantee final point respects OversoldPullback [-28%, -15%] & OverheatedRunner [+20%, +35%] bands
            if (archetype == ChartArchetype.OversoldPullback)
            {
                double minEnd = MathUtil.EnforcePriceFloor(MathUtil.Round2(midPrice * 0.72d));
                double maxEnd = MathUtil.EnforcePriceFloor(MathUtil.Round2(midPrice * 0.85d));
                closes[n - 1] = MathUtil.Round2(MathUtil.Clamp(closes[n - 1], minEnd, maxEnd));
            }
            else if (archetype == ChartArchetype.OverheatedRunner)
            {
                double minEnd = MathUtil.EnforcePriceFloor(MathUtil.Round2(midPrice * 1.20d));
                double maxEnd = MathUtil.EnforcePriceFloor(MathUtil.Round2(midPrice * 1.35d));
                closes[n - 1] = MathUtil.Round2(MathUtil.Clamp(closes[n - 1], minEnd, maxEnd));
            }

            state.ChartArchetype = archetype;
            state.DailyClosingHistory.Clear();
            for (int d = 0; d < n; d++)
            {
                int dayNum = d - (n - 1); // -59 .. 0
                string iso = dates[d].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                state.DailyClosingHistory.Add(new DailyClosingPrice(dayNum, iso, closes[d]));
            }

            double finalClose = closes[n - 1];
            state.PreviousClose = finalClose;
            state.OpenPrice = finalClose;
            state.CurrentPrice = finalClose;
            state.TargetPrice = finalClose;

            GenerateHistoricalBlurbs(state, dates, closes, settings, rng);
        }

        private static double GetDesired30DReturn(ChartArchetype archetype, IRandomSource rng)
        {
            switch (archetype)
            {
                case ChartArchetype.SteadyBlueChip:
                    return rng.NextRange(0.025d, 0.085d);
                case ChartArchetype.OversoldPullback:
                    return rng.NextRange(-0.265d, -0.160d);
                case ChartArchetype.OverheatedRunner:
                    return rng.NextRange(0.215d, 0.335d);
                case ChartArchetype.RangeBound:
                default:
                    return rng.NextRange(-0.045d, 0.045d);
            }
        }

        private static void GenerateHistoricalBlurbs(
            CompanyRuntimeState state,
            List<DateTime> dates,
            double[] closes,
            MarketBalanceSettings settings,
            IRandomSource rng)
        {
            state.HistoricalNewsBlurbs.Clear();
            int n = closes.Length;
            if (n < 5) return;

            int minBlurbs = Math.Max(1, settings.HistoricalBlurbCountMin);
            int maxBlurbs = Math.Max(minBlurbs, settings.HistoricalBlurbCountMax);
            int targetCount = rng.NextInt(minBlurbs, maxBlurbs + 1);

            // Rank candidate daily percentage swings (skip index 0)
            var candidates = new List<(int idx, double ret, double absRet)>(n - 1);
            for (int i = 1; i < n; i++)
            {
                double prev = closes[i - 1];
                if (prev <= 0.0d) continue;
                double ret = (closes[i] - prev) / prev;
                candidates.Add((i, ret, Math.Abs(ret)));
            }

            candidates.Sort((a, b) => b.absRet.CompareTo(a.absRet));

            var picked = new List<(int idx, double ret)>(targetCount);
            for (int i = 0; i < candidates.Count && picked.Count < targetCount; i++)
            {
                int idx = candidates[i].idx;
                bool tooClose = false;
                for (int j = 0; j < picked.Count; j++)
                {
                    if (Math.Abs(picked[j].idx - idx) < 6)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (!tooClose)
                {
                    picked.Add((idx, candidates[i].ret));
                }
            }

            // Fallback spacing if needed
            for (int i = 0; i < candidates.Count && picked.Count < targetCount; i++)
            {
                bool exists = false;
                for (int j = 0; j < picked.Count; j++)
                {
                    if (picked[j].idx == candidates[i].idx) { exists = true; break; }
                }
                if (!exists) picked.Add((candidates[i].idx, candidates[i].ret));
            }

            // Chronological order (oldest to newest)
            picked.Sort((a, b) => a.idx.CompareTo(b.idx));

            var usedPosReasons = new HashSet<int>();
            var usedNegReasons = new HashSet<int>();

            for (int i = 0; i < picked.Count; i++)
            {
                int idx = picked[i].idx;
                double pct = MathUtil.Round2(picked[i].ret * 100.0d);
                if (Math.Abs(pct) < 0.1d) pct = pct >= 0.0d ? 0.8d : -0.8d;

                string dateLabel = dates[idx].ToString("MMM dd", CultureInfo.InvariantCulture);
                string reason = pct >= 0.0d
                    ? PickUniqueReason(PositiveReasons, usedPosReasons, rng)
                    : PickUniqueReason(NegativeReasons, usedNegReasons, rng);
                string sign = pct >= 0.0d ? "+" : "";
                string blurb = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: {1} ({2}{3:0.0}%)",
                    dateLabel,
                    reason,
                    sign,
                    pct);
                state.HistoricalNewsBlurbs.Add(blurb);
            }
        }

        private static string PickUniqueReason(string[] pool, HashSet<int> used, IRandomSource rng)
        {
            if (used.Count >= pool.Length) used.Clear();
            int idx = rng.NextInt(0, pool.Length);
            for (int attempt = 0; attempt < pool.Length; attempt++)
            {
                int candidate = (idx + attempt) % pool.Length;
                if (used.Add(candidate))
                {
                    return pool[candidate];
                }
            }
            return pool[idx];
        }

        private static void Shuffle(List<int> list, IRandomSource rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                int tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
