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
    public sealed class TodaysNewsTabView : MonoBehaviour
    {
        [Header("Containers")]
        [SerializeField] private GameObject weekdayContainer;
        [SerializeField] private GameObject weekendPanel;

        [Header("Morning News Card")]
        [SerializeField] private TMP_Text morningTimestampText;
        [SerializeField] private TMP_Text morningHeadlineText;
        [SerializeField] private TMP_Text morningBodyText;
        [SerializeField] private Transform morningPillsContainer;
        [SerializeField] private Button viewMorningStockButton;

        [Header("Breaking News Card")]
        [SerializeField] private GameObject breakingEmptyState;
        [SerializeField] private GameObject breakingContentState;
        [SerializeField] private TMP_Text breakingTimestampText;
        [SerializeField] private TMP_Text breakingHeadlineText;
        [SerializeField] private TMP_Text breakingBodyText;
        [SerializeField] private Transform breakingPillsContainer;
        [SerializeField] private Button viewBreakingStockButton;

        [Header("Shared Pill Template (Inactive)")]
        [SerializeField] private GameObject sectorPillTemplate;

        private readonly List<GameObject> _morningPills = new List<GameObject>();
        private readonly List<GameObject> _breakingPills = new List<GameObject>();
        private MarketSessionController _session;
        private Action<string> _onViewStockClicked;

        public void Bind(MarketSessionController session, Action<string> onViewStockClicked = null)
        {
            Unbind();
            _session = session;
            _onViewStockClicked = onViewStockClicked;

            if (_session != null)
            {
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
                _session.OnMorningNewsPublished -= HandleMorningNews;
                _session.OnBreakingNewsPublished -= HandleBreakingNews;
                _session.OnClockUpdated -= RefreshWeekendState;
            }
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

            // Morning News
            NewsApplicationResult morning = _session.CurrentMorningNews;
            if (morning?.Entry != null)
            {
                if (morningTimestampText != null) morningTimestampText.text = "Today, 6:00 AM  |  Morning News";
                if (morningHeadlineText != null) morningHeadlineText.text = morning.Entry.Headline;
                if (morningBodyText != null) morningBodyText.text = morning.Entry.Body;
                RebuildSectorPills(morningPillsContainer, _morningPills, morning.Entry);
                BindViewStockButton(viewMorningStockButton, morning.Entry);
            }
            else
            {
                if (morningTimestampText != null) morningTimestampText.text = "Today, 6:00 AM  |  Morning News";
                if (morningHeadlineText != null) morningHeadlineText.text = "No Morning News available.";
                if (morningBodyText != null) morningBodyText.text = string.Empty;
                ClearPills(_morningPills);
                BindViewStockButton(viewMorningStockButton, null);
            }

            // Breaking News
            NewsApplicationResult breaking = _session.CurrentBreakingNews;
            bool hasBreaking = breaking?.Entry != null;
            if (breakingEmptyState != null) breakingEmptyState.SetActive(!hasBreaking);
            if (breakingContentState != null) breakingContentState.SetActive(hasBreaking);

            if (hasBreaking)
            {
                string timeLabel = _session.CurrentBreakingNewsTriggerSeconds >= 0.0d
                    ? MarketSessionController.FormatInGameTime(_session.CurrentBreakingNewsTriggerSeconds)
                    : "Mid-Day";
                if (breakingTimestampText != null) breakingTimestampText.text = $"Today, {timeLabel}  |  Breaking News";
                if (breakingHeadlineText != null) breakingHeadlineText.text = breaking.Entry.Headline;
                if (breakingBodyText != null) breakingBodyText.text = breaking.Entry.Body;
                RebuildSectorPills(breakingPillsContainer, _breakingPills, breaking.Entry);
                BindViewStockButton(viewBreakingStockButton, breaking.Entry);
            }
            else
            {
                ClearPills(_breakingPills);
                BindViewStockButton(viewBreakingStockButton, null);
            }
        }

        private void BindViewStockButton(Button button, NewsEntryData entry)
        {
            if (button == null) return;
            bool show = entry != null && entry.IsCompanyCatalyst && !string.IsNullOrEmpty(entry.TargetCompanyId);
            button.gameObject.SetActive(show);
            button.onClick.RemoveAllListeners();
            if (show)
            {
                string targetId = entry.TargetCompanyId;
                button.onClick.AddListener(() => _onViewStockClicked?.Invoke(targetId));
            }
        }

        private void RebuildSectorPills(Transform container, List<GameObject> spawnedList, NewsEntryData entry)
        {
            ClearPills(spawnedList);
            if (container == null || sectorPillTemplate == null || entry == null) return;

            if (entry.IsCompanyCatalyst && !string.IsNullOrEmpty(entry.TargetTicker))
            {
                SpawnCompanyCatalystPill(container, spawnedList, entry.TargetTicker, entry.TargetSector, entry.IsPositiveCatalyst);
                return;
            }

            for (int i = 0; i < entry.PositiveSectors.Count; i++)
            {
                SpawnPill(container, spawnedList, entry.PositiveSectors[i], isPositive: true);
            }
            for (int i = 0; i < entry.NegativeSectors.Count; i++)
            {
                SpawnPill(container, spawnedList, entry.NegativeSectors[i], isPositive: false);
            }
        }

        private void SpawnCompanyCatalystPill(
            Transform container,
            List<GameObject> spawnedList,
            string ticker,
            MarketSector sector,
            bool isPositive)
        {
            GameObject pill = Instantiate(sectorPillTemplate, container);
            pill.SetActive(true);
            spawnedList.Add(pill);

            Image bg = pill.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = isPositive ? InvestorProTheme.PositivePillBg : InvestorProTheme.NegativePillBg;
            }

            TMP_Text label = pill.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                string sign = isPositive ? "+" : "-";
                label.text = $"{sign} {ticker} ({sector.ToDisplayName()})";
                label.color = isPositive ? InvestorProTheme.PositiveGreen : InvestorProTheme.NegativeRed;
            }
        }

        private void SpawnPill(Transform container, List<GameObject> spawnedList, MarketSector sector, bool isPositive)
        {
            GameObject pill = Instantiate(sectorPillTemplate, container);
            pill.SetActive(true);
            spawnedList.Add(pill);

            Image bg = pill.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = isPositive ? InvestorProTheme.PositivePillBg : InvestorProTheme.NegativePillBg;
            }

            TMP_Text label = pill.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.text = isPositive
                    ? $"+ {sector.ToDisplayName()}  (Positive)"
                    : $"- {sector.ToDisplayName()}  (Negative)";
                label.color = isPositive ? InvestorProTheme.PositiveGreen : InvestorProTheme.NegativeRed;
            }
        }

        private static void ClearPills(List<GameObject> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) Destroy(list[i]);
            }
            list.Clear();
        }
    }
}
