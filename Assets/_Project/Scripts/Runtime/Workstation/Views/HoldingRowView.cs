using System;
using StockSim.Core.Portfolio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    public sealed class HoldingRowView : MonoBehaviour
    {
        [SerializeField] private Image backgroundImage;
        [SerializeField] private TMP_Text nameTickerText;
        [SerializeField] private Image riskBadgeImage;
        [SerializeField] private TMP_Text riskBadgeText;
        [SerializeField] private TMP_Text sharesText;
        [SerializeField] private TMP_Text avgCostText;
        [SerializeField] private TMP_Text livePriceText;
        [SerializeField] private TMP_Text marketValueText;
        [SerializeField] private TMP_Text unrealizedPnLText;
        [SerializeField] private TMP_Text stopLossText;
        [SerializeField] private Button stopLossButton;
        [SerializeField] private Button tradeButton;
        [SerializeField] private Button sellButton;
        [SerializeField] private CanvasGroup sellCanvasGroup;

        private bool _hasSellState;
        private bool _lastIsMarketOpen;

        public string CompanyId { get; private set; }
        public Button StopLossButton => stopLossButton;
        public Button TradeButton => tradeButton;
        public Button SellButton => sellButton;

        public void Bind(
            HoldingValuation v,
            bool isAlternateRow,
            bool isMarketOpen,
            Action<string> onTradeClicked,
            Action<string> onSellClicked,
            Action<string> onEditStopLossClicked = null)
        {
            if (v == null) return;
            CompanyId = v.CompanyId;
            _hasSellState = false;

            if (backgroundImage != null)
            {
                backgroundImage.color = isAlternateRow ? InvestorProTheme.CardRowOdd : InvestorProTheme.CardRowEven;
            }
            if (nameTickerText != null)
            {
                nameTickerText.text = $"{v.CompanyName}  <color=#38B6FF>({v.Ticker})</color>";
            }

            InvestorProTheme.GetRiskBadgeColors(v.RiskTier, out Color badgeBg, out Color badgeFg);
            if (riskBadgeImage != null) riskBadgeImage.color = badgeBg;
            if (riskBadgeText != null)
            {
                riskBadgeText.text = v.RiskTier.ToString();
                riskBadgeText.color = badgeFg;
            }

            string capturedId = v.CompanyId;
            if (tradeButton != null)
            {
                tradeButton.onClick.RemoveAllListeners();
                tradeButton.onClick.AddListener(() => onTradeClicked?.Invoke(capturedId));
            }
            if (sellButton != null)
            {
                sellButton.onClick.RemoveAllListeners();
                sellButton.onClick.AddListener(() => onSellClicked?.Invoke(capturedId));
            }
            if (stopLossButton != null)
            {
                stopLossButton.onClick.RemoveAllListeners();
                stopLossButton.onClick.AddListener(() => onEditStopLossClicked?.Invoke(capturedId));
            }

            RefreshLive(v, isMarketOpen);
        }

        public void RefreshLive(HoldingValuation v, bool isMarketOpen)
        {
            if (v == null) return;

            if (sharesText != null) sharesText.text = v.SharesOwned.ToString();
            if (avgCostText != null) avgCostText.text = InvestorProTheme.FormatCurrency(v.AveragePurchasePrice);
            if (livePriceText != null) livePriceText.text = InvestorProTheme.FormatCurrency(v.CurrentPrice);
            if (marketValueText != null) marketValueText.text = InvestorProTheme.FormatCurrency(v.CurrentMarketValue);
            if (unrealizedPnLText != null)
            {
                unrealizedPnLText.text = $"{InvestorProTheme.FormatSignedCurrency(v.UnrealizedPnLUsd)} ({InvestorProTheme.FormatSignedPercent(v.UnrealizedPnLPercent)})";
                unrealizedPnLText.color = InvestorProTheme.GetDeltaColor(v.UnrealizedPnLUsd);
            }
            if (stopLossText != null)
            {
                bool hasSl = v.StopLossPrice > 0.0d;
                stopLossText.text = hasSl ? InvestorProTheme.FormatCurrency(v.StopLossPrice) : "-";
                stopLossText.color = hasSl ? InvestorProTheme.WarningAmber : InvestorProTheme.TextSubtle;
            }

            if (!_hasSellState || isMarketOpen != _lastIsMarketOpen)
            {
                _lastIsMarketOpen = isMarketOpen;
                _hasSellState = true;

                if (sellButton != null)
                {
                    if (!isMarketOpen && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == sellButton.gameObject)
                    {
                        EventSystem.current.SetSelectedGameObject(null);
                    }
                    if (sellButton.interactable != isMarketOpen)
                    {
                        sellButton.interactable = isMarketOpen;
                    }
                }

                if (sellCanvasGroup != null)
                {
                    float targetAlpha = isMarketOpen ? 1.0f : 0.38f;
                    if (!Mathf.Approximately(sellCanvasGroup.alpha, targetAlpha))
                    {
                        sellCanvasGroup.alpha = targetAlpha;
                    }
                }
            }
        }
    }
}
