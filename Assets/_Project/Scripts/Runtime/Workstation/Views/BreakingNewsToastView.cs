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
    public sealed class BreakingNewsToastView : MonoBehaviour
    {
        [SerializeField] private TMP_Text badgeTimeText;
        [SerializeField] private TMP_Text headlineText;
        [SerializeField] private TMP_Text sectorsSummaryText;
        [SerializeField] private Button viewNewsButton;
        [SerializeField] private Button dismissButton;

        private Action _onViewClicked;

        public void Initialize(Action onViewClicked)
        {
            _onViewClicked = onViewClicked;

            if (viewNewsButton != null)
            {
                viewNewsButton.onClick.RemoveAllListeners();
                viewNewsButton.onClick.AddListener(() =>
                {
                    Hide();
                    _onViewClicked?.Invoke();
                });
            }

            if (dismissButton != null)
            {
                dismissButton.onClick.RemoveAllListeners();
                dismissButton.onClick.AddListener(Hide);
            }

            Hide();
        }

        public void Show(NewsApplicationResult result, double triggerSeconds)
        {
            if (result?.Entry == null) return;

            string timeStr = MarketSessionController.FormatInGameTime(triggerSeconds);
            if (badgeTimeText != null) badgeTimeText.text = $"BREAKING NEWS  |  {timeStr}";
            if (headlineText != null) headlineText.text = result.Entry.Headline;

            if (sectorsSummaryText != null)
            {
                if (result.Entry.IsCompanyCatalyst && !string.IsNullOrEmpty(result.Entry.TargetTicker))
                {
                    string dir = result.Entry.IsPositiveCatalyst ? "Positive Catalyst" : "Negative Catalyst";
                    sectorsSummaryText.text = $"Company: {result.Entry.TargetTicker} | {result.Entry.TargetSector.ToDisplayName()} ({dir})";
                }
                else
                {
                    var parts = new List<string>();
                    for (int i = 0; i < result.Entry.PositiveSectors.Count; i++)
                    {
                        parts.Add($"+{result.Entry.PositiveSectors[i].ToDisplayName()}");
                    }
                    for (int i = 0; i < result.Entry.NegativeSectors.Count; i++)
                    {
                        parts.Add($"-{result.Entry.NegativeSectors[i].ToDisplayName()}");
                    }
                    sectorsSummaryText.text = parts.Count > 0 ? $"Affected: {string.Join(", ", parts)}" : string.Empty;
                }
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
