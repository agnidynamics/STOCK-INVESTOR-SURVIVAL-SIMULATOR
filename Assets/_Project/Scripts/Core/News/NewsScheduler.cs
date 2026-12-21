using System;
using System.Collections.Generic;
using System.Globalization;
using StockSim.Core.Clock;
using StockSim.Core.Market;

namespace StockSim.Core.News
{
    public sealed class NewsSchedulerSnapshot
    {
        public List<string> MorningPoolIds { get; set; } = new List<string>();
        public List<string> BreakingPoolIds { get; set; } = new List<string>();
        public List<string> MorningCatalystPoolIds { get; set; } = new List<string>();
        public List<string> BreakingCatalystPoolIds { get; set; } = new List<string>();
        public double CurrentBreakingNewsProbability { get; set; }
        public int BreakingNewsCountThisWeek { get; set; }
        public string CurrentMorningNewsId { get; set; } = string.Empty;
        public bool HasScheduledBreakingToday { get; set; }
        public string ScheduledBreakingNewsId { get; set; } = string.Empty;
        public double ScheduledBreakingTriggerSeconds { get; set; } = -1.0d;
        public bool BreakingTriggeredToday { get; set; }
        public List<string> TodayDisplayedNewsIds { get; set; } = new List<string>();
        public string LastCatalystCompanyId { get; set; } = string.Empty;
        public NewsEntryData CurrentMorningDynamicEntry { get; set; }
        public NewsEntryData ScheduledBreakingDynamicEntry { get; set; }
    }

    public sealed class NewsScheduler
    {
        private readonly MarketBalanceSettings _settings;
        private readonly IRandomSource _rng;
        private readonly List<NewsEntryData> _sourceMorning;
        private readonly List<NewsEntryData> _sourceBreaking;
        private readonly Dictionary<string, NewsEntryData> _lookupById;

        private readonly List<CompanyCatalystTemplate> _morningCatalysts = new List<CompanyCatalystTemplate>();
        private readonly List<CompanyCatalystTemplate> _breakingCatalysts = new List<CompanyCatalystTemplate>();
        private readonly Dictionary<string, CompanyCatalystTemplate> _catalystById = new Dictionary<string, CompanyCatalystTemplate>(StringComparer.Ordinal);
        private readonly List<CompanyDefinition> _companies = new List<CompanyDefinition>();
        private readonly Dictionary<string, NewsEntryData> _dynamicEntriesById = new Dictionary<string, NewsEntryData>(StringComparer.Ordinal);

        private List<string> _morningPoolIds = new List<string>();
        private List<string> _breakingPoolIds = new List<string>();
        private List<string> _morningCatalystPoolIds = new List<string>();
        private List<string> _breakingCatalystPoolIds = new List<string>();
        private string _lastCatalystCompanyId = string.Empty;

        public double CurrentBreakingNewsProbability { get; private set; }
        public int BreakingNewsCountThisWeek { get; private set; }
        public string CurrentMorningNewsId { get; private set; } = string.Empty;
        public bool HasScheduledBreakingToday { get; private set; }
        public string ScheduledBreakingNewsId { get; private set; } = string.Empty;
        public double ScheduledBreakingTriggerSeconds { get; private set; } = -1.0d;
        public bool BreakingTriggeredToday { get; private set; }
        public List<string> TodayDisplayedNewsIds { get; private set; } = new List<string>();

        public NewsScheduler(
            MarketBalanceSettings settings,
            IRandomSource rng,
            IReadOnlyList<NewsEntryData> morningEntries,
            IReadOnlyList<NewsEntryData> breakingEntries,
            IReadOnlyList<CompanyCatalystTemplate> catalystTemplates = null,
            IReadOnlyList<CompanyDefinition> companies = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));

            _sourceMorning = morningEntries != null ? new List<NewsEntryData>(morningEntries) : new List<NewsEntryData>();
            _sourceBreaking = breakingEntries != null ? new List<NewsEntryData>(breakingEntries) : new List<NewsEntryData>();
            _lookupById = new Dictionary<string, NewsEntryData>(_sourceMorning.Count + _sourceBreaking.Count, StringComparer.Ordinal);

            for (int i = 0; i < _sourceMorning.Count; i++)
            {
                if (_sourceMorning[i] != null) _lookupById[_sourceMorning[i].NewsId] = _sourceMorning[i];
            }
            for (int i = 0; i < _sourceBreaking.Count; i++)
            {
                if (_sourceBreaking[i] != null) _lookupById[_sourceBreaking[i].NewsId] = _sourceBreaking[i];
            }

            if (companies != null)
            {
                for (int i = 0; i < companies.Count; i++)
                {
                    if (companies[i] != null) _companies.Add(companies[i]);
                }
            }

            if (catalystTemplates != null)
            {
                for (int i = 0; i < catalystTemplates.Count; i++)
                {
                    CompanyCatalystTemplate tpl = catalystTemplates[i];
                    if (tpl == null || string.IsNullOrEmpty(tpl.TemplateId)) continue;
                    _catalystById[tpl.TemplateId] = tpl;
                    if (tpl.NewsType == NewsType.Morning) _morningCatalysts.Add(tpl);
                    else _breakingCatalysts.Add(tpl);
                }
            }

            RefillPool(_morningPoolIds, _sourceMorning);
            RefillPool(_breakingPoolIds, _sourceBreaking);
            RefillCatalystPool(_morningCatalystPoolIds, _morningCatalysts);
            RefillCatalystPool(_breakingCatalystPoolIds, _breakingCatalysts);
            CurrentBreakingNewsProbability = _settings.BreakingProbStart;
            BreakingNewsCountThisWeek = 0;
        }

        public NewsEntryData GetEntryById(string newsId)
        {
            if (string.IsNullOrEmpty(newsId)) return null;
            if (_dynamicEntriesById.TryGetValue(newsId, out NewsEntryData dyn)) return dyn;
            return _lookupById.TryGetValue(newsId, out NewsEntryData entry) ? entry : null;
        }

        public NewsEntryData OnNewDay(DateTime date, bool isWeekday)
        {
            return OnNewDay(date, isWeekday, dayNumber: 0);
        }

        public NewsEntryData OnNewDay(DateTime date, bool isWeekday, int dayNumber)
        {
            if (!isWeekday)
            {
                // Weekends: no news roll, probability and weekly count remain unchanged.
                HasScheduledBreakingToday = false;
                ScheduledBreakingNewsId = string.Empty;
                ScheduledBreakingTriggerSeconds = -1.0d;
                BreakingTriggeredToday = false;
                return null;
            }

            // Monday resets weekly cap counter, NEVER resets probability.
            if (date.DayOfWeek == DayOfWeek.Monday)
            {
                BreakingNewsCountThisWeek = 0;
            }

            TodayDisplayedNewsIds.Clear();

            // Select 1 Morning News entry (Layer B company catalyst or Layer A macro)
            NewsEntryData morning = null;
            bool canRunMorningCatalyst = _morningCatalysts.Count > 0 && _companies.Count > 0;
            if (canRunMorningCatalyst)
            {
                bool forceDay1 = dayNumber == 1 && _settings.GuaranteeDay1Catalyst;
                if (forceDay1 || _rng.NextDouble() < _settings.CatalystMorningProbability)
                {
                    morning = GenerateCatalystNews(_morningCatalystPoolIds, _morningCatalysts, dayNumber, avoidCompanyId: null);
                }
            }

            if (morning == null)
            {
                morning = DrawFromPool(_morningPoolIds, _sourceMorning);
            }

            CurrentMorningNewsId = morning != null ? morning.NewsId : string.Empty;
            if (!string.IsNullOrEmpty(CurrentMorningNewsId))
            {
                TodayDisplayedNewsIds.Add(CurrentMorningNewsId);
            }

            // Roll Breaking News once at start of day (max 1/day, max 3/week)
            HasScheduledBreakingToday = false;
            ScheduledBreakingNewsId = string.Empty;
            ScheduledBreakingTriggerSeconds = -1.0d;
            BreakingTriggeredToday = false;

            bool hasAnyBreakingSource = _sourceBreaking.Count > 0 || (_breakingCatalysts.Count > 0 && _companies.Count > 0);
            if (_settings.MaxBreakingNewsPerDay > 0
                && BreakingNewsCountThisWeek < _settings.MaxBreakingNewsPerWeek
                && hasAnyBreakingSource)
            {
                double roll = _rng.NextDouble();
                if (roll < CurrentBreakingNewsProbability)
                {
                    NewsEntryData breaking = null;
                    if (_breakingCatalysts.Count > 0 && _companies.Count > 0
                        && (_sourceBreaking.Count == 0 || _rng.NextDouble() < _settings.CatalystBreakingProbability))
                    {
                        string morningTarget = morning != null && morning.IsCompanyCatalyst ? morning.TargetCompanyId : null;
                        breaking = GenerateCatalystNews(_breakingCatalystPoolIds, _breakingCatalysts, dayNumber, morningTarget);
                    }
                    if (breaking == null)
                    {
                        breaking = DrawFromPool(_breakingPoolIds, _sourceBreaking);
                    }

                    if (breaking != null)
                    {
                        HasScheduledBreakingToday = true;
                        ScheduledBreakingNewsId = breaking.NewsId;
                        ScheduledBreakingTriggerSeconds = MathUtil.Round2(
                            _rng.NextRange(GameClock.MarketOpenSeconds, GameClock.BreakingWindowEndSeconds));
                        BreakingNewsCountThisWeek++;
                        CurrentBreakingNewsProbability = _settings.BreakingProbStart;
                    }
                }
                else
                {
                    CurrentBreakingNewsProbability = Math.Min(
                        _settings.BreakingProbMax,
                        Math.Round(CurrentBreakingNewsProbability + _settings.BreakingProbStep, 4, MidpointRounding.AwayFromZero));
                }
            }

            return morning;
        }

        private NewsEntryData GenerateCatalystNews(
            List<string> poolIds,
            List<CompanyCatalystTemplate> sourceTemplates,
            int dayNumber,
            string avoidCompanyId)
        {
            if (sourceTemplates.Count == 0 || _companies.Count == 0) return null;
            if (poolIds.Count == 0) RefillCatalystPool(poolIds, sourceTemplates);
            if (poolIds.Count == 0) return null;

            int idx = _rng.NextInt(0, poolIds.Count);
            string tplId = poolIds[idx];
            poolIds.RemoveAt(idx);
            if (!_catalystById.TryGetValue(tplId, out CompanyCatalystTemplate tpl) || tpl == null)
            {
                return null;
            }

            var eligible = new List<CompanyDefinition>(_companies.Count);
            for (int i = 0; i < _companies.Count; i++)
            {
                CompanyDefinition c = _companies[i];
                if (tpl.EligibleSectors != null && tpl.EligibleSectors.Count > 0)
                {
                    bool matchesSector = false;
                    for (int s = 0; s < tpl.EligibleSectors.Count; s++)
                    {
                        if (tpl.EligibleSectors[s] == c.Sector)
                        {
                            matchesSector = true;
                            break;
                        }
                    }
                    if (!matchesSector) continue;
                }

                if (!string.IsNullOrEmpty(avoidCompanyId) && string.Equals(c.CompanyId, avoidCompanyId, StringComparison.Ordinal)) continue;
                if (!string.IsNullOrEmpty(_lastCatalystCompanyId) && string.Equals(c.CompanyId, _lastCatalystCompanyId, StringComparison.Ordinal)) continue;
                eligible.Add(c);
            }

            if (eligible.Count == 0)
            {
                for (int i = 0; i < _companies.Count; i++)
                {
                    CompanyDefinition c = _companies[i];
                    if (string.Equals(c.CompanyId, avoidCompanyId, StringComparison.Ordinal)) continue;
                    eligible.Add(c);
                }
            }
            if (eligible.Count == 0) eligible.Add(_companies[0]);

            CompanyDefinition picked = eligible[_rng.NextInt(0, eligible.Count)];
            _lastCatalystCompanyId = picked.CompanyId;

            double minDeal = Math.Max(50_000_000.0d, tpl.DealValueMinUsd);
            double maxDeal = Math.Max(minDeal, tpl.DealValueMaxUsd);
            double rawDeal = _rng.NextRange(minDeal, maxDeal);
            // Quantize cleanly to nearest $100M above $1B, or $50M below $1B
            double step = rawDeal >= 1_000_000_000.0d ? 100_000_000.0d : 50_000_000.0d;
            double dealValue = Math.Round(rawDeal / step, MidpointRounding.AwayFromZero) * step;
            string dealFormatted = CatalystCalculator.FormatDealCurrency(dealValue);
            string sectorDisplay = picked.Sector.ToDisplayName();

            string headline = SubstitutePlaceholders(tpl.HeadlineTemplate, picked, sectorDisplay, dealFormatted);
            string body = SubstitutePlaceholders(tpl.BodyTemplate, picked, sectorDisplay, dealFormatted);
            string concreteId = string.Format(
                CultureInfo.InvariantCulture,
                "{0}_D{1}_{2}_{3}",
                tpl.TemplateId,
                Math.Max(1, dayNumber),
                picked.CompanyId,
                _dynamicEntriesById.Count + 1);

            var entry = new NewsEntryData(
                concreteId,
                headline,
                body,
                tpl.NewsType,
                positiveSectors: null,
                negativeSectors: null,
                isCompanyCatalyst: true,
                catalystType: tpl.CatalystType,
                targetCompanyId: picked.CompanyId,
                targetCompanyName: picked.CompanyName,
                targetTicker: picked.Ticker,
                targetSector: picked.Sector,
                dealValueUsd: dealValue,
                isPositiveCatalyst: tpl.IsPositive,
                isExtremeCatalyst: tpl.IsExtreme);

            _dynamicEntriesById[entry.NewsId] = entry;
            return entry;
        }

        private static string SubstitutePlaceholders(string template, CompanyDefinition company, string sectorDisplay, string dealFormatted)
        {
            if (string.IsNullOrEmpty(template)) return string.Empty;
            return template
                .Replace("{Company}", company.CompanyName)
                .Replace("{Ticker}", company.Ticker)
                .Replace("{Sector}", sectorDisplay)
                .Replace("{DealFormatted}", dealFormatted);
        }

        public double? GetPendingBreakingTriggerSeconds()
        {
            if (HasScheduledBreakingToday && !BreakingTriggeredToday && ScheduledBreakingTriggerSeconds >= 0.0d)
            {
                return ScheduledBreakingTriggerSeconds;
            }
            return null;
        }

        public NewsEntryData TryTriggerScheduledBreakingNews(double currentInGameSeconds)
        {
            if (!HasScheduledBreakingToday || BreakingTriggeredToday)
            {
                return null;
            }

            if (currentInGameSeconds >= ScheduledBreakingTriggerSeconds - 1e-7d)
            {
                BreakingTriggeredToday = true;
                if (!string.IsNullOrEmpty(ScheduledBreakingNewsId))
                {
                    TodayDisplayedNewsIds.Add(ScheduledBreakingNewsId);
                    return GetEntryById(ScheduledBreakingNewsId);
                }
            }

            return null;
        }

        private NewsEntryData DrawFromPool(List<string> pool, List<NewsEntryData> source)
        {
            if (source.Count == 0) return null;
            if (pool.Count == 0)
            {
                RefillPool(pool, source);
            }

            int idx = _rng.NextInt(0, pool.Count);
            string id = pool[idx];
            pool.RemoveAt(idx);
            return GetEntryById(id);
        }

        private static void RefillPool(List<string> pool, List<NewsEntryData> source)
        {
            pool.Clear();
            for (int i = 0; i < source.Count; i++)
            {
                if (source[i] != null && !string.IsNullOrEmpty(source[i].NewsId))
                {
                    pool.Add(source[i].NewsId);
                }
            }
        }

        private static void RefillCatalystPool(List<string> pool, List<CompanyCatalystTemplate> source)
        {
            pool.Clear();
            for (int i = 0; i < source.Count; i++)
            {
                if (source[i] != null && !string.IsNullOrEmpty(source[i].TemplateId))
                {
                    pool.Add(source[i].TemplateId);
                }
            }
        }

        public NewsSchedulerSnapshot CreateSnapshot()
        {
            _dynamicEntriesById.TryGetValue(CurrentMorningNewsId ?? string.Empty, out NewsEntryData morningDyn);
            _dynamicEntriesById.TryGetValue(ScheduledBreakingNewsId ?? string.Empty, out NewsEntryData breakingDyn);

            return new NewsSchedulerSnapshot
            {
                MorningPoolIds = new List<string>(_morningPoolIds),
                BreakingPoolIds = new List<string>(_breakingPoolIds),
                MorningCatalystPoolIds = new List<string>(_morningCatalystPoolIds),
                BreakingCatalystPoolIds = new List<string>(_breakingCatalystPoolIds),
                CurrentBreakingNewsProbability = CurrentBreakingNewsProbability,
                BreakingNewsCountThisWeek = BreakingNewsCountThisWeek,
                CurrentMorningNewsId = CurrentMorningNewsId ?? string.Empty,
                HasScheduledBreakingToday = HasScheduledBreakingToday,
                ScheduledBreakingNewsId = ScheduledBreakingNewsId ?? string.Empty,
                ScheduledBreakingTriggerSeconds = ScheduledBreakingTriggerSeconds,
                BreakingTriggeredToday = BreakingTriggeredToday,
                TodayDisplayedNewsIds = new List<string>(TodayDisplayedNewsIds),
                LastCatalystCompanyId = _lastCatalystCompanyId ?? string.Empty,
                CurrentMorningDynamicEntry = morningDyn,
                ScheduledBreakingDynamicEntry = breakingDyn
            };
        }

        public void RestoreSnapshot(NewsSchedulerSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

            _morningPoolIds = new List<string>(snapshot.MorningPoolIds ?? new List<string>());
            _breakingPoolIds = new List<string>(snapshot.BreakingPoolIds ?? new List<string>());
            _morningCatalystPoolIds = snapshot.MorningCatalystPoolIds != null && snapshot.MorningCatalystPoolIds.Count > 0
                ? new List<string>(snapshot.MorningCatalystPoolIds)
                : new List<string>();
            if (_morningCatalystPoolIds.Count == 0 && _morningCatalysts.Count > 0)
            {
                RefillCatalystPool(_morningCatalystPoolIds, _morningCatalysts);
            }

            _breakingCatalystPoolIds = snapshot.BreakingCatalystPoolIds != null && snapshot.BreakingCatalystPoolIds.Count > 0
                ? new List<string>(snapshot.BreakingCatalystPoolIds)
                : new List<string>();
            if (_breakingCatalystPoolIds.Count == 0 && _breakingCatalysts.Count > 0)
            {
                RefillCatalystPool(_breakingCatalystPoolIds, _breakingCatalysts);
            }

            CurrentBreakingNewsProbability = snapshot.CurrentBreakingNewsProbability;
            BreakingNewsCountThisWeek = snapshot.BreakingNewsCountThisWeek;
            CurrentMorningNewsId = snapshot.CurrentMorningNewsId ?? string.Empty;
            HasScheduledBreakingToday = snapshot.HasScheduledBreakingToday;
            ScheduledBreakingNewsId = snapshot.ScheduledBreakingNewsId ?? string.Empty;
            ScheduledBreakingTriggerSeconds = snapshot.ScheduledBreakingTriggerSeconds;
            BreakingTriggeredToday = snapshot.BreakingTriggeredToday;
            TodayDisplayedNewsIds = new List<string>(snapshot.TodayDisplayedNewsIds ?? new List<string>());
            _lastCatalystCompanyId = snapshot.LastCatalystCompanyId ?? string.Empty;

            _dynamicEntriesById.Clear();
            if (snapshot.CurrentMorningDynamicEntry != null && !string.IsNullOrEmpty(snapshot.CurrentMorningDynamicEntry.NewsId))
            {
                _dynamicEntriesById[snapshot.CurrentMorningDynamicEntry.NewsId] = snapshot.CurrentMorningDynamicEntry;
            }
            if (snapshot.ScheduledBreakingDynamicEntry != null && !string.IsNullOrEmpty(snapshot.ScheduledBreakingDynamicEntry.NewsId))
            {
                _dynamicEntriesById[snapshot.ScheduledBreakingDynamicEntry.NewsId] = snapshot.ScheduledBreakingDynamicEntry;
            }
        }
    }
}
