using System;
using System.Collections.Generic;
using StockSim.Core.Clock;
using StockSim.Core.Market;

namespace StockSim.Core.News
{
    public sealed class NewsSchedulerSnapshot
    {
        public List<string> MorningPoolIds { get; set; } = new List<string>();
        public List<string> BreakingPoolIds { get; set; } = new List<string>();
        public double CurrentBreakingNewsProbability { get; set; }
        public int BreakingNewsCountThisWeek { get; set; }
        public string CurrentMorningNewsId { get; set; } = string.Empty;
        public bool HasScheduledBreakingToday { get; set; }
        public string ScheduledBreakingNewsId { get; set; } = string.Empty;
        public double ScheduledBreakingTriggerSeconds { get; set; } = -1.0d;
        public bool BreakingTriggeredToday { get; set; }
        public List<string> TodayDisplayedNewsIds { get; set; } = new List<string>();
    }

    public sealed class NewsScheduler
    {
        private readonly MarketBalanceSettings _settings;
        private readonly IRandomSource _rng;
        private readonly List<NewsEntryData> _sourceMorning;
        private readonly List<NewsEntryData> _sourceBreaking;
        private readonly Dictionary<string, NewsEntryData> _lookupById;

        private List<string> _morningPoolIds = new List<string>();
        private List<string> _breakingPoolIds = new List<string>();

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
            IReadOnlyList<NewsEntryData> breakingEntries)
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

            RefillPool(_morningPoolIds, _sourceMorning);
            RefillPool(_breakingPoolIds, _sourceBreaking);
            CurrentBreakingNewsProbability = _settings.BreakingProbStart;
            BreakingNewsCountThisWeek = 0;
        }

        public NewsEntryData GetEntryById(string newsId)
        {
            if (string.IsNullOrEmpty(newsId)) return null;
            return _lookupById.TryGetValue(newsId, out NewsEntryData entry) ? entry : null;
        }

        public NewsEntryData OnNewDay(DateTime date, bool isWeekday)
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

            // Select 1 Morning News entry from no-repeat pool
            NewsEntryData morning = DrawFromPool(_morningPoolIds, _sourceMorning);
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

            if (_settings.MaxBreakingNewsPerDay > 0
                && BreakingNewsCountThisWeek < _settings.MaxBreakingNewsPerWeek
                && _sourceBreaking.Count > 0)
            {
                double roll = _rng.NextDouble();
                if (roll < CurrentBreakingNewsProbability)
                {
                    NewsEntryData breaking = DrawFromPool(_breakingPoolIds, _sourceBreaking);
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

        public NewsSchedulerSnapshot CreateSnapshot()
        {
            return new NewsSchedulerSnapshot
            {
                MorningPoolIds = new List<string>(_morningPoolIds),
                BreakingPoolIds = new List<string>(_breakingPoolIds),
                CurrentBreakingNewsProbability = CurrentBreakingNewsProbability,
                BreakingNewsCountThisWeek = BreakingNewsCountThisWeek,
                CurrentMorningNewsId = CurrentMorningNewsId ?? string.Empty,
                HasScheduledBreakingToday = HasScheduledBreakingToday,
                ScheduledBreakingNewsId = ScheduledBreakingNewsId ?? string.Empty,
                ScheduledBreakingTriggerSeconds = ScheduledBreakingTriggerSeconds,
                BreakingTriggeredToday = BreakingTriggeredToday,
                TodayDisplayedNewsIds = new List<string>(TodayDisplayedNewsIds)
            };
        }

        public void RestoreSnapshot(NewsSchedulerSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

            _morningPoolIds = new List<string>(snapshot.MorningPoolIds ?? new List<string>());
            _breakingPoolIds = new List<string>(snapshot.BreakingPoolIds ?? new List<string>());
            CurrentBreakingNewsProbability = snapshot.CurrentBreakingNewsProbability;
            BreakingNewsCountThisWeek = snapshot.BreakingNewsCountThisWeek;
            CurrentMorningNewsId = snapshot.CurrentMorningNewsId ?? string.Empty;
            HasScheduledBreakingToday = snapshot.HasScheduledBreakingToday;
            ScheduledBreakingNewsId = snapshot.ScheduledBreakingNewsId ?? string.Empty;
            ScheduledBreakingTriggerSeconds = snapshot.ScheduledBreakingTriggerSeconds;
            BreakingTriggeredToday = snapshot.BreakingTriggeredToday;
            TodayDisplayedNewsIds = new List<string>(snapshot.TodayDisplayedNewsIds ?? new List<string>());
        }
    }
}
