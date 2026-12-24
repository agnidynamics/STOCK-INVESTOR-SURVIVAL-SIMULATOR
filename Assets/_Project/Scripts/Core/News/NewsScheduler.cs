using System;
using System.Collections.Generic;
using System.Globalization;
using StockSim.Core.Clock;
using StockSim.Core.Market;

namespace StockSim.Core.News
{
    public sealed class NewsSchedulerSnapshot
    {
        public List<string> MacroPoolIds { get; set; } = new List<string>();
        public List<string> MorningPoolIds { get; set; } = new List<string>();
        public List<string> BreakingPoolIds { get; set; } = new List<string>();
        public List<string> MorningCatalystPoolIds { get; set; } = new List<string>();
        public List<string> BreakingCatalystPoolIds { get; set; } = new List<string>();
        public double CurrentBreakingNewsProbability { get; set; }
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
        public NewsEntryData CurrentMorningDynamicEntry { get; set; }
        public NewsEntryData ScheduledBreakingDynamicEntry { get; set; }
        public List<NewsEntryData> DynamicNewsEntries { get; set; } = new List<NewsEntryData>();
    }

    public sealed class NewsScheduler
    {
        private readonly MarketBalanceSettings _settings;
        private readonly IRandomSource _rng;
        private readonly List<NewsEntryData> _sourceMacro;
        private readonly List<NewsEntryData> _sourceMorning;
        private readonly List<NewsEntryData> _sourceBreaking;
        private readonly Dictionary<string, NewsEntryData> _lookupById;

        private readonly List<CompanyCatalystTemplate> _morningCatalysts = new List<CompanyCatalystTemplate>();
        private readonly List<CompanyCatalystTemplate> _breakingCatalysts = new List<CompanyCatalystTemplate>();
        private readonly Dictionary<string, CompanyCatalystTemplate> _catalystById = new Dictionary<string, CompanyCatalystTemplate>(StringComparer.Ordinal);
        private readonly List<CompanyDefinition> _companies = new List<CompanyDefinition>();
        private readonly Dictionary<string, NewsEntryData> _dynamicEntriesById = new Dictionary<string, NewsEntryData>(StringComparer.Ordinal);

        private List<string> _macroPoolIds = new List<string>();
        private List<string> _morningPoolIds = new List<string>();
        private List<string> _breakingPoolIds = new List<string>();
        private List<string> _morningCatalystPoolIds = new List<string>();
        private List<string> _breakingCatalystPoolIds = new List<string>();
        private string _lastCatalystCompanyId = string.Empty;

        public double CurrentBreakingNewsProbability { get; private set; }
        public int BreakingNewsCountThisWeek { get; private set; }
        public int WeeklyCompanyCatalystCount { get; private set; }
        public int WeeklyCompanyCatalystBudget { get; private set; }
        public string CurrentMorningNewsId { get; private set; } = string.Empty;
        public List<string> CurrentMorningNewsIds { get; private set; } = new List<string>();
        public List<string> TriggeredBreakingNewsIds { get; private set; } = new List<string>();
        public List<double> TriggeredBreakingNewsSeconds { get; private set; } = new List<double>();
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
            IReadOnlyList<CompanyDefinition> companies = null,
            IReadOnlyList<NewsEntryData> macroEntries = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));

            _sourceMacro = macroEntries != null ? new List<NewsEntryData>(macroEntries) : new List<NewsEntryData>();
            _sourceMorning = morningEntries != null ? new List<NewsEntryData>(morningEntries) : new List<NewsEntryData>();
            _sourceBreaking = breakingEntries != null ? new List<NewsEntryData>(breakingEntries) : new List<NewsEntryData>();
            _lookupById = new Dictionary<string, NewsEntryData>(_sourceMacro.Count + _sourceMorning.Count + _sourceBreaking.Count, StringComparer.Ordinal);

            for (int i = 0; i < _sourceMacro.Count; i++)
            {
                if (_sourceMacro[i] != null) _lookupById[_sourceMacro[i].NewsId] = _sourceMacro[i];
            }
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

            RefillPool(_macroPoolIds, _sourceMacro);
            RefillPool(_morningPoolIds, _sourceMorning);
            RefillPool(_breakingPoolIds, _sourceBreaking);
            RefillCatalystPool(_morningCatalystPoolIds, _morningCatalysts);
            RefillCatalystPool(_breakingCatalystPoolIds, _breakingCatalysts);
            CurrentBreakingNewsProbability = _settings.BreakingProbStart;
            BreakingNewsCountThisWeek = 0;
            WeeklyCompanyCatalystCount = 0;
            WeeklyCompanyCatalystBudget = RollWeeklyCatalystBudget();
        }

        private int RollWeeklyCatalystBudget()
        {
            int min = Math.Max(0, _settings.CompanyCatalystWeeklyMin);
            int max = Math.Max(min, _settings.CompanyCatalystWeeklyMax);
            return min == max ? min : _rng.NextInt(min, max + 1);
        }

        public NewsEntryData GetEntryById(string newsId)
        {
            if (string.IsNullOrEmpty(newsId)) return null;
            if (_dynamicEntriesById.TryGetValue(newsId, out NewsEntryData dyn)) return dyn;
            return _lookupById.TryGetValue(newsId, out NewsEntryData entry) ? entry : null;
        }

        public IReadOnlyList<NewsEntryData> GetCurrentMorningNewsEntries()
        {
            var result = new List<NewsEntryData>(CurrentMorningNewsIds.Count);
            for (int i = 0; i < CurrentMorningNewsIds.Count; i++)
            {
                NewsEntryData entry = GetEntryById(CurrentMorningNewsIds[i]);
                if (entry != null) result.Add(entry);
            }
            if (result.Count == 0 && !string.IsNullOrEmpty(CurrentMorningNewsId))
            {
                NewsEntryData fallback = GetEntryById(CurrentMorningNewsId);
                if (fallback != null) result.Add(fallback);
            }
            return result;
        }

        public List<(NewsEntryData Entry, double TriggerSeconds)> GetTriggeredBreakingNewsEntries()
        {
            var result = new List<(NewsEntryData, double)>(TriggeredBreakingNewsIds.Count);
            for (int i = 0; i < TriggeredBreakingNewsIds.Count; i++)
            {
                NewsEntryData entry = GetEntryById(TriggeredBreakingNewsIds[i]);
                if (entry == null) continue;
                double sec = i < TriggeredBreakingNewsSeconds.Count ? TriggeredBreakingNewsSeconds[i] : ScheduledBreakingTriggerSeconds;
                result.Add((entry, sec));
            }
            if (result.Count == 0 && BreakingTriggeredToday && !string.IsNullOrEmpty(ScheduledBreakingNewsId))
            {
                NewsEntryData fallback = GetEntryById(ScheduledBreakingNewsId);
                if (fallback != null) result.Add((fallback, ScheduledBreakingTriggerSeconds));
            }
            return result;
        }

        public NewsEntryData OnNewDay(DateTime date, bool isWeekday)
        {
            return OnNewDay(date, isWeekday, dayNumber: 0);
        }

        public NewsEntryData OnNewDay(DateTime date, bool isWeekday, int dayNumber)
        {
            IReadOnlyList<NewsEntryData> items = OnNewDayMulti(date, isWeekday, dayNumber);
            return items.Count > 0 ? items[0] : null;
        }

        public IReadOnlyList<NewsEntryData> OnNewDayMulti(DateTime date, bool isWeekday, int dayNumber)
        {
            if (!isWeekday)
            {
                HasScheduledBreakingToday = false;
                ScheduledBreakingNewsId = string.Empty;
                ScheduledBreakingTriggerSeconds = -1.0d;
                BreakingTriggeredToday = false;
                TriggeredBreakingNewsIds.Clear();
                TriggeredBreakingNewsSeconds.Clear();
                return Array.Empty<NewsEntryData>();
            }

            // Monday resets weekly cap counters & rolls fresh weekly company catalyst budget (NEVER resets Breaking probability).
            if (date.DayOfWeek == DayOfWeek.Monday)
            {
                BreakingNewsCountThisWeek = 0;
                WeeklyCompanyCatalystCount = 0;
                WeeklyCompanyCatalystBudget = RollWeeklyCatalystBudget();
            }
            else if (WeeklyCompanyCatalystBudget < _settings.CompanyCatalystWeeklyMin)
            {
                WeeklyCompanyCatalystBudget = RollWeeklyCatalystBudget();
            }

            TodayDisplayedNewsIds.Clear();
            CurrentMorningNewsIds.Clear();
            TriggeredBreakingNewsIds.Clear();
            TriggeredBreakingNewsSeconds.Clear();
            _dynamicEntriesById.Clear();

            var morningItems = new List<NewsEntryData>(4);

            // Tier 1: Macro Economy News (0-1/day, ~60% chance)
            if (_sourceMacro.Count > 0 && _rng.NextDouble() < _settings.MacroDailyChance)
            {
                NewsEntryData macro = DrawFromPool(_macroPoolIds, _sourceMacro);
                if (macro != null) morningItems.Add(macro);
            }

            // Tier 2: Sector News (1-2/day, ALWAYS at least 1/day, non-overlapping sectors when 2)
            int sectorMin = Math.Max(1, _settings.SectorDailyMinCount);
            int sectorMax = Math.Max(sectorMin, _settings.SectorDailyMaxCount);
            int sectorCount = sectorMin == sectorMax ? sectorMin : _rng.NextInt(sectorMin, sectorMax + 1);
            var usedSectors = new HashSet<MarketSector>();

            for (int i = 0; i < sectorCount; i++)
            {
                NewsEntryData sectorNews = DrawNonOverlappingSectorNews(_morningPoolIds, _sourceMorning, usedSectors);
                if (sectorNews == null) break;
                morningItems.Add(sectorNews);
                RecordUsedSectors(sectorNews, usedSectors);
            }

            // Tier 3: Company-Specific Dollar Catalyst (RARE: 1-2 per Mon-Fri week)
            NewsEntryData morningCatalyst = null;
            bool canRunMorningCatalyst = _morningCatalysts.Count > 0 && _companies.Count > 0;
            if (canRunMorningCatalyst && WeeklyCompanyCatalystCount < WeeklyCompanyCatalystBudget)
            {
                bool fridayCatchUp = date.DayOfWeek == DayOfWeek.Friday && WeeklyCompanyCatalystCount < _settings.CompanyCatalystWeeklyMin;
                bool rollHit = _rng.NextDouble() < _settings.CompanyCatalystDailyChance;
                if (fridayCatchUp || rollHit)
                {
                    morningCatalyst = GenerateCatalystNews(_morningCatalystPoolIds, _morningCatalysts, dayNumber, avoidCompanyId: null);
                    if (morningCatalyst != null)
                    {
                        morningItems.Add(morningCatalyst);
                        WeeklyCompanyCatalystCount++;
                    }
                }
            }

            // Guarantee 2-4 headlines on every trading morning when source pool allows
            if (morningItems.Count < 2 && _sourceMorning.Count >= 2)
            {
                NewsEntryData extraSector = DrawNonOverlappingSectorNews(_morningPoolIds, _sourceMorning, usedSectors);
                if (extraSector != null)
                {
                    morningItems.Add(extraSector);
                    RecordUsedSectors(extraSector, usedSectors);
                }
            }

            for (int i = 0; i < morningItems.Count; i++)
            {
                string id = morningItems[i].NewsId;
                if (!string.IsNullOrEmpty(id))
                {
                    CurrentMorningNewsIds.Add(id);
                    TodayDisplayedNewsIds.Add(id);
                }
            }

            CurrentMorningNewsId = CurrentMorningNewsIds.Count > 0 ? CurrentMorningNewsIds[0] : string.Empty;

            // Roll Breaking News once at start of day (max 1/day, max 3/week) — primarily sector bulletins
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
                    bool canRollBreakingCatalyst = _breakingCatalysts.Count > 0
                        && _companies.Count > 0
                        && WeeklyCompanyCatalystCount < WeeklyCompanyCatalystBudget;

                    if (canRollBreakingCatalyst
                        && (_sourceBreaking.Count == 0 || _rng.NextDouble() < _settings.BreakingCompanyCatalystChance))
                    {
                        string morningTarget = morningCatalyst != null ? morningCatalyst.TargetCompanyId : null;
                        breaking = GenerateCatalystNews(_breakingCatalystPoolIds, _breakingCatalysts, dayNumber, morningTarget);
                        if (breaking != null)
                        {
                            WeeklyCompanyCatalystCount++;
                        }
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

            return morningItems;
        }

        private NewsEntryData DrawNonOverlappingSectorNews(List<string> pool, List<NewsEntryData> source, HashSet<MarketSector> usedSectors)
        {
            if (source.Count == 0) return null;
            if (pool.Count == 0) RefillPool(pool, source);
            if (pool.Count == 0) return null;

            if (usedSectors != null && usedSectors.Count > 0)
            {
                var disjointIndices = new List<int>(pool.Count);
                for (int i = 0; i < pool.Count; i++)
                {
                    NewsEntryData candidate = GetEntryById(pool[i]);
                    if (candidate == null) continue;
                    if (!HasSectorOverlap(candidate, usedSectors))
                    {
                        disjointIndices.Add(i);
                    }
                }

                if (disjointIndices.Count > 0)
                {
                    int chosenPoolIdx = disjointIndices[_rng.NextInt(0, disjointIndices.Count)];
                    string chosenId = pool[chosenPoolIdx];
                    pool.RemoveAt(chosenPoolIdx);
                    return GetEntryById(chosenId);
                }
            }

            return DrawFromPool(pool, source);
        }

        private static bool HasSectorOverlap(NewsEntryData entry, HashSet<MarketSector> used)
        {
            if (entry.PositiveSectors != null)
            {
                for (int i = 0; i < entry.PositiveSectors.Count; i++)
                {
                    if (used.Contains(entry.PositiveSectors[i])) return true;
                }
            }
            if (entry.NegativeSectors != null)
            {
                for (int i = 0; i < entry.NegativeSectors.Count; i++)
                {
                    if (used.Contains(entry.NegativeSectors[i])) return true;
                }
            }
            return false;
        }

        private static void RecordUsedSectors(NewsEntryData entry, HashSet<MarketSector> used)
        {
            if (entry.PositiveSectors != null)
            {
                for (int i = 0; i < entry.PositiveSectors.Count; i++) used.Add(entry.PositiveSectors[i]);
            }
            if (entry.NegativeSectors != null)
            {
                for (int i = 0; i < entry.NegativeSectors.Count; i++) used.Add(entry.NegativeSectors[i]);
            }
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
                isExtremeCatalyst: tpl.IsExtreme,
                tier: NewsTier.Company,
                isPositiveMacro: tpl.IsPositive);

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
                    TriggeredBreakingNewsIds.Add(ScheduledBreakingNewsId);
                    TriggeredBreakingNewsSeconds.Add(currentInGameSeconds);
                    return GetEntryById(ScheduledBreakingNewsId);
                }
            }

            return null;
        }

        private NewsEntryData DrawFromPool(List<string> pool, List<NewsEntryData> source)
        {
            if (source.Count == 0) return null;
            if (pool.Count == 0) RefillPool(pool, source);
            if (pool.Count == 0) return null;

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

            var allDynamic = new List<NewsEntryData>(_dynamicEntriesById.Values);

            return new NewsSchedulerSnapshot
            {
                MacroPoolIds = new List<string>(_macroPoolIds),
                MorningPoolIds = new List<string>(_morningPoolIds),
                BreakingPoolIds = new List<string>(_breakingPoolIds),
                MorningCatalystPoolIds = new List<string>(_morningCatalystPoolIds),
                BreakingCatalystPoolIds = new List<string>(_breakingCatalystPoolIds),
                CurrentBreakingNewsProbability = CurrentBreakingNewsProbability,
                BreakingNewsCountThisWeek = BreakingNewsCountThisWeek,
                WeeklyCompanyCatalystCount = WeeklyCompanyCatalystCount,
                WeeklyCompanyCatalystBudget = WeeklyCompanyCatalystBudget,
                CurrentMorningNewsId = CurrentMorningNewsId ?? string.Empty,
                CurrentMorningNewsIds = new List<string>(CurrentMorningNewsIds),
                TriggeredBreakingNewsIds = new List<string>(TriggeredBreakingNewsIds),
                TriggeredBreakingNewsSeconds = new List<double>(TriggeredBreakingNewsSeconds),
                HasScheduledBreakingToday = HasScheduledBreakingToday,
                ScheduledBreakingNewsId = ScheduledBreakingNewsId ?? string.Empty,
                ScheduledBreakingTriggerSeconds = ScheduledBreakingTriggerSeconds,
                BreakingTriggeredToday = BreakingTriggeredToday,
                TodayDisplayedNewsIds = new List<string>(TodayDisplayedNewsIds),
                LastCatalystCompanyId = _lastCatalystCompanyId ?? string.Empty,
                CurrentMorningDynamicEntry = morningDyn,
                ScheduledBreakingDynamicEntry = breakingDyn,
                DynamicNewsEntries = allDynamic
            };
        }

        public void RestoreSnapshot(NewsSchedulerSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

            _macroPoolIds = snapshot.MacroPoolIds != null && snapshot.MacroPoolIds.Count > 0
                ? new List<string>(snapshot.MacroPoolIds)
                : new List<string>();
            if (_macroPoolIds.Count == 0 && _sourceMacro.Count > 0)
            {
                RefillPool(_macroPoolIds, _sourceMacro);
            }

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
            WeeklyCompanyCatalystCount = Math.Max(0, snapshot.WeeklyCompanyCatalystCount);
            WeeklyCompanyCatalystBudget = snapshot.WeeklyCompanyCatalystBudget >= _settings.CompanyCatalystWeeklyMin
                ? snapshot.WeeklyCompanyCatalystBudget
                : Math.Max(1, _settings.CompanyCatalystWeeklyMin);

            CurrentMorningNewsId = snapshot.CurrentMorningNewsId ?? string.Empty;
            if (snapshot.CurrentMorningNewsIds != null && snapshot.CurrentMorningNewsIds.Count > 0)
            {
                CurrentMorningNewsIds = new List<string>(snapshot.CurrentMorningNewsIds);
            }
            else if (!string.IsNullOrEmpty(CurrentMorningNewsId))
            {
                CurrentMorningNewsIds = new List<string> { CurrentMorningNewsId };
            }
            else
            {
                CurrentMorningNewsIds = new List<string>();
            }

            HasScheduledBreakingToday = snapshot.HasScheduledBreakingToday;
            ScheduledBreakingNewsId = snapshot.ScheduledBreakingNewsId ?? string.Empty;
            ScheduledBreakingTriggerSeconds = snapshot.ScheduledBreakingTriggerSeconds;
            BreakingTriggeredToday = snapshot.BreakingTriggeredToday;

            if (snapshot.TriggeredBreakingNewsIds != null && snapshot.TriggeredBreakingNewsIds.Count > 0)
            {
                TriggeredBreakingNewsIds = new List<string>(snapshot.TriggeredBreakingNewsIds);
                TriggeredBreakingNewsSeconds = new List<double>(snapshot.TriggeredBreakingNewsSeconds ?? new List<double>());
            }
            else if (BreakingTriggeredToday && !string.IsNullOrEmpty(ScheduledBreakingNewsId))
            {
                TriggeredBreakingNewsIds = new List<string> { ScheduledBreakingNewsId };
                TriggeredBreakingNewsSeconds = new List<double> { ScheduledBreakingTriggerSeconds };
            }
            else
            {
                TriggeredBreakingNewsIds = new List<string>();
                TriggeredBreakingNewsSeconds = new List<double>();
            }

            TodayDisplayedNewsIds = new List<string>(snapshot.TodayDisplayedNewsIds ?? new List<string>());
            _lastCatalystCompanyId = snapshot.LastCatalystCompanyId ?? string.Empty;

            _dynamicEntriesById.Clear();
            if (snapshot.DynamicNewsEntries != null)
            {
                for (int i = 0; i < snapshot.DynamicNewsEntries.Count; i++)
                {
                    NewsEntryData dyn = snapshot.DynamicNewsEntries[i];
                    if (dyn != null && !string.IsNullOrEmpty(dyn.NewsId))
                    {
                        _dynamicEntriesById[dyn.NewsId] = dyn;
                    }
                }
            }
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
