using System;
using System.Collections.Generic;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Runtime.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    /// <summary>
    /// Tab 4 — Today's News View (SDD v1.4 §4).
    /// Displays scrollable multi-card Morning Edition (2-4 stories: [ECONOMY], [SECTOR], [COMPANY])
    /// and scrollable Live Breaking News feed. Strictly ASCII, zero % spoilers.
    /// </summary>
    public sealed class TodaysNewsTabView : MonoBehaviour
    {
        [Header("Containers")]
        [SerializeField] private GameObject weekdayContainer;
        [SerializeField] private GameObject weekendPanel;

        [Header("Morning Edition Scroll Feed")]
        [SerializeField] private TMP_Text morningCountLabel;
        [SerializeField] private Transform morningCardsContainer;
        [SerializeField] private GameObject morningEmptyState;

        [Header("Live Breaking News Scroll Feed")]
        [SerializeField] private TMP_Text breakingCountLabel;
        [SerializeField] private Transform breakingCardsContainer;
        [SerializeField] private GameObject breakingEmptyState;

        [Header("Shared Inactive Templates")]
        [SerializeField] private NewsCardItemView newsCardTemplate;
        [SerializeField] private GameObject sectorPillTemplate;

        private readonly List<NewsCardItemView> _morningCards = new List<NewsCardItemView>();
        private readonly List<NewsCardItemView> _breakingCards = new List<NewsCardItemView>();
        private MarketSessionController _session;
        private Action<string> _onViewStockClicked;
        private Action<MarketSector> _onFilterSectorClicked;

        public int VisibleMorningCardCount => _morningCards.Count;
        public int VisibleBreakingCardCount => _breakingCards.Count;

        public void Bind(
            MarketSessionController session,
            Action<string> onViewStockClicked = null,
            Action<MarketSector> onFilterSectorClicked = null)
        {
            Unbind();
            _session = session;
            _onViewStockClicked = onViewStockClicked;
            _onFilterSectorClicked = onFilterSectorClicked;

            if (_session != null)
            {
                _session.OnMorningNewsFeedPublished += HandleMorningNewsFeed;
                _session.OnMorningNewsPublished += HandleMorningNews;
                _session.OnBreakingNewsPublished += HandleBreakingNews;
                _session.OnClockUpdated += RefreshWeekendState;
            }

            RefreshAll();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_session != null)
            {
                _session.OnMorningNewsFeedPublished -= HandleMorningNewsFeed;
                _session.OnMorningNewsPublished -= HandleMorningNews;
                _session.OnBreakingNewsPublished -= HandleBreakingNews;
                _session.OnClockUpdated -= RefreshWeekendState;
            }
        }

        private void HandleMorningNewsFeed(IReadOnlyList<NewsApplicationResult> items)
        {
            RefreshAll();
        }

        private void HandleMorningNews(NewsApplicationResult result)
        {
            RefreshAll();
        }

        private void HandleBreakingNews(NewsApplicationResult result, double triggerSeconds)
        {
            RefreshAll();
        }

        public void RefreshWeekendState()
        {
            if (_session == null || !_session.IsInitialized) return;
            bool isWeekend = _session.Session.Clock.IsWeekend;
            if (weekendPanel != null) weekendPanel.SetActive(isWeekend);
            if (weekdayContainer != null) weekdayContainer.SetActive(!isWeekend);
        }

        public void RefreshAll()
        {
            if (_session == null || !_session.IsInitialized) return;
            RefreshWeekendState();

            // Morning Edition (multi-card scrollable feed)
            ClearCards(_morningCards);
            if (newsCardTemplate != null) newsCardTemplate.gameObject.SetActive(false);

            List<NewsApplicationResult> morningList = _session.CurrentMorningNewsItems;
            int morningCount = morningList != null ? morningList.Count : 0;
            if (morningEmptyState != null) morningEmptyState.SetActive(morningCount == 0);
            if (morningCountLabel != null)
            {
                morningCountLabel.text = morningCount == 1 ? "1 story" : $"{morningCount} stories";
            }

            if (morningCardsContainer != null && newsCardTemplate != null && morningList != null)
            {
                for (int i = 0; i < morningList.Count; i++)
                {
                    NewsEntryData entry = morningList[i]?.Entry;
                    if (entry == null) continue;
                    NewsCardItemView card = Instantiate(newsCardTemplate, morningCardsContainer);
                    card.name = $"MorningCard_{i + 1}_{entry.Tier}";
                    card.gameObject.SetActive(true);
                    card.Bind(entry, "Today, 6:00 AM", sectorPillTemplate, _onViewStockClicked, _onFilterSectorClicked);
                    _morningCards.Add(card);
                }
            }

            // Live Breaking News (multi-card scrollable feed)
            ClearCards(_breakingCards);
            var breakingList = _session.CurrentBreakingNewsItems;
            int breakingCount = breakingList != null ? breakingList.Count : 0;
            if (breakingEmptyState != null) breakingEmptyState.SetActive(breakingCount == 0);
            if (breakingCountLabel != null)
            {
                breakingCountLabel.text = breakingCount == 1 ? "1 bulletin" : $"{breakingCount} bulletins";
            }

            if (breakingCardsContainer != null && newsCardTemplate != null && breakingList != null)
            {
                for (int i = breakingList.Count - 1; i >= 0; i--)
                {
                    NewsEntryData entry = breakingList[i].Result?.Entry;
                    if (entry == null) continue;
                    double triggerSec = breakingList[i].TriggerSeconds;
                    string timeLabel = triggerSec >= 0.0d
                        ? $"Today, {MarketSessionController.FormatInGameTime(triggerSec)}  |  BREAKING"
                        : "Today  |  BREAKING";

                    NewsCardItemView card = Instantiate(newsCardTemplate, breakingCardsContainer);
                    card.name = $"BreakingCard_{i + 1}_{entry.Tier}";
                    card.gameObject.SetActive(true);
                    card.Bind(entry, timeLabel, sectorPillTemplate, _onViewStockClicked, _onFilterSectorClicked);
                    _breakingCards.Add(card);
                }
            }
        }

        private static void ClearCards(List<NewsCardItemView> cards)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null) Destroy(cards[i].gameObject);
            }
            cards.Clear();
        }
    }
}
