using System;
using System.Collections.Generic;
using StockSim.Core.Market;
using StockSim.Core.News;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    /// <summary>
    /// Reusable card view for scrollable multi-headline Morning Edition and Live Breaking News feeds.
    /// Displays [ECONOMY] / [SECTOR] / [COMPANY] badge, headline, 1-sentence summary, sector/ticker pills,
    /// View Stock (Company cards), and Filter Sector (Sector cards). Strictly ASCII, zero % spoilers.
    /// </summary>
    public sealed class NewsCardItemView : MonoBehaviour
    {
        [Header("Badge & Header")]
        [SerializeField] private Image accentBar;
        [SerializeField] private Image tierBadgeImage;
        [SerializeField] private TMP_Text tierBadgeText;
        [SerializeField] private TMP_Text timestampText;

        [Header("Content")]
        [SerializeField] private TMP_Text headlineText;
        [SerializeField] private TMP_Text bodyText;

        [Header("Pills & Actions")]
        [SerializeField] private Transform pillsContainer;
        [SerializeField] private Button viewStockButton;
        [SerializeField] private Button filterSectorButton;
        [SerializeField] private TMP_Text filterSectorLabel;

        private readonly List<GameObject> _spawnedPills = new List<GameObject>();

        public void Bind(
            NewsEntryData entry,
            string timestampLabel,
            GameObject pillTemplate,
            Action<string> onViewStockClicked,
            Action<MarketSector> onFilterSectorClicked)
        {
            ClearPills();
            if (entry == null) return;

            // Color-coded tier badge: [ECONOMY], [SECTOR], [COMPANY] (amber/gold highlight)
            Color badgeBg;
            Color badgeFg;
            Color accentColor;
            string badgeLabel;

            switch (entry.Tier)
            {
                case NewsTier.Macro:
                    badgeBg = new Color(0.11f, 0.24f, 0.34f, 1.0f);
                    badgeFg = InvestorProTheme.AccentCyanBright;
                    accentColor = InvestorProTheme.AccentCyanBright;
                    badgeLabel = "[ECONOMY]";
                    break;
                case NewsTier.Company:
                    badgeBg = new Color(0.32f, 0.23f, 0.06f, 1.0f);
                    badgeFg = new Color(1.00f, 0.78f, 0.22f, 1.0f);
                    accentColor = new Color(1.00f, 0.78f, 0.22f, 1.0f);
                    badgeLabel = "[COMPANY]";
                    break;
                default:
                    badgeBg = InvestorProTheme.BadgeSafeBg;
                    badgeFg = InvestorProTheme.BadgeSafeText;
                    accentColor = entry.NewsType == NewsType.Breaking
                        ? InvestorProTheme.WarningAmber
                        : InvestorProTheme.PositiveGreen;
                    badgeLabel = "[SECTOR]";
                    break;
            }

            if (accentBar != null) accentBar.color = accentColor;
            if (tierBadgeImage != null) tierBadgeImage.color = badgeBg;
            if (tierBadgeText != null)
            {
                tierBadgeText.text = badgeLabel;
                tierBadgeText.color = badgeFg;
            }
            if (timestampText != null) timestampText.text = timestampLabel ?? string.Empty;
            if (headlineText != null) headlineText.text = entry.Headline;
            if (bodyText != null) bodyText.text = entry.Body;

            // Pills (zero % spoilers)
            if (pillsContainer != null && pillTemplate != null)
            {
                if (entry.Tier == NewsTier.Macro)
                {
                    SpawnCustomPill(
                        pillTemplate,
                        entry.IsPositiveMacro ? "+ Broad Market" : "- Broad Market",
                        entry.IsPositiveMacro);
                }
                else if (entry.IsCompanyCatalyst && !string.IsNullOrEmpty(entry.TargetTicker))
                {
                    string sign = entry.IsPositiveCatalyst ? "+" : "-";
                    SpawnCustomPill(
                        pillTemplate,
                        $"{sign} {entry.TargetTicker} ({entry.TargetSector.ToDisplayName()})",
                        entry.IsPositiveCatalyst);
                }
                else
                {
                    for (int i = 0; i < entry.PositiveSectors.Count; i++)
                    {
                        SpawnCustomPill(pillTemplate, $"+ {entry.PositiveSectors[i].ToDisplayName()}", true);
                    }
                    for (int i = 0; i < entry.NegativeSectors.Count; i++)
                    {
                        SpawnCustomPill(pillTemplate, $"- {entry.NegativeSectors[i].ToDisplayName()}", false);
                    }
                }
            }

            // View Stock button (Company cards only)
            if (viewStockButton != null)
            {
                bool showView = entry.IsCompanyCatalyst && !string.IsNullOrEmpty(entry.TargetCompanyId);
                viewStockButton.gameObject.SetActive(showView);
                viewStockButton.onClick.RemoveAllListeners();
                if (showView)
                {
                    string targetId = entry.TargetCompanyId;
                    viewStockButton.onClick.AddListener(() => onViewStockClicked?.Invoke(targetId));
                }
            }

            // Filter Sector button (Sector cards only)
            if (filterSectorButton != null)
            {
                bool hasSector = entry.Tier == NewsTier.Sector
                    && (entry.PositiveSectors.Count > 0 || entry.NegativeSectors.Count > 0);
                filterSectorButton.gameObject.SetActive(hasSector);
                filterSectorButton.onClick.RemoveAllListeners();
                if (hasSector)
                {
                    MarketSector primarySector = entry.PositiveSectors.Count > 0
                        ? entry.PositiveSectors[0]
                        : entry.NegativeSectors[0];
                    if (filterSectorLabel != null)
                    {
                        filterSectorLabel.text = "Filter Sector";
                    }
                    filterSectorButton.onClick.AddListener(() => onFilterSectorClicked?.Invoke(primarySector));
                }
            }
        }

        private void SpawnCustomPill(GameObject template, string labelText, bool isPositive)
        {
            GameObject pill = Instantiate(template, pillsContainer);
            pill.SetActive(true);
            _spawnedPills.Add(pill);

            Image bg = pill.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = isPositive ? InvestorProTheme.PositivePillBg : InvestorProTheme.NegativePillBg;
            }

            TMP_Text lbl = pill.GetComponentInChildren<TMP_Text>();
            if (lbl != null)
            {
                lbl.text = labelText;
                lbl.color = isPositive ? InvestorProTheme.PositiveGreen : InvestorProTheme.NegativeRed;
            }
        }

        private void ClearPills()
        {
            for (int i = 0; i < _spawnedPills.Count; i++)
            {
                if (_spawnedPills[i] != null) Destroy(_spawnedPills[i]);
            }
            _spawnedPills.Clear();
        }
    }
}
