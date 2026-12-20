using System;
using StockSim.Core.Market;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    public sealed class CompanyRowView : MonoBehaviour
    {
        [SerializeField] private Image backgroundImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text tickerText;
        [SerializeField] private TMP_Text sectorText;
        [SerializeField] private Image riskBadgeImage;
        [SerializeField] private TMP_Text riskBadgeText;
        [SerializeField] private TMP_Text capSizeText;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private TMP_Text changePctText;
        [SerializeField] private TMP_Text dividendText;
        [SerializeField] private Button infoButton;
        [SerializeField] private Button tradeButton;

        public string CompanyId { get; private set; }
        public string CompanyName { get; private set; }
        public string Ticker { get; private set; }
        public MarketSector Sector { get; private set; }
        public Button InfoButton => infoButton;
        public Button TradeButton => tradeButton;

        public void BindStatic(
            CompanyRuntimeState state,
            bool isAlternateRow,
            Action<string> onInfoClicked,
            Action<string> onTradeClicked)
        {
            if (state == null) return;
            CompanyDefinition def = state.Definition;
            CompanyId = def.CompanyId;
            CompanyName = def.CompanyName;
            Ticker = def.Ticker;
            Sector = def.Sector;

            if (backgroundImage != null)
            {
                backgroundImage.color = isAlternateRow ? InvestorProTheme.CardRowOdd : InvestorProTheme.CardRowEven;
            }
            if (nameText != null) nameText.text = def.CompanyName;
            if (tickerText != null) tickerText.text = def.Ticker;
            if (sectorText != null) sectorText.text = def.Sector.ToDisplayName();

            InvestorProTheme.GetRiskBadgeColors(def.RiskTier, out Color badgeBg, out Color badgeFg);
            if (riskBadgeImage != null) riskBadgeImage.color = badgeBg;
            if (riskBadgeText != null)
            {
                riskBadgeText.text = def.RiskTier.ToString();
                riskBadgeText.color = badgeFg;
            }

            if (capSizeText != null) capSizeText.text = InvestorProTheme.FormatMarketCap(def.MarketCapitalizationUsd);

            if (dividendText != null)
            {
                if (def.RiskTier == RiskTier.Safe && def.MonthlyDividendPerShare > 0.0d)
                {
                    dividendText.text = $"{InvestorProTheme.FormatCurrency(def.MonthlyDividendPerShare)}/mo";
                    dividendText.color = InvestorProTheme.PositiveGreen;
                }
                else
                {
                    dividendText.text = "-";
                    dividendText.color = InvestorProTheme.TextSubtle;
                }
            }

            string capturedId = def.CompanyId;
            if (infoButton != null)
            {
                infoButton.onClick.RemoveAllListeners();
                infoButton.onClick.AddListener(() => onInfoClicked?.Invoke(capturedId));
            }
            if (tradeButton != null)
            {
                tradeButton.onClick.RemoveAllListeners();
                tradeButton.onClick.AddListener(() => onTradeClicked?.Invoke(capturedId));
            }

            RefreshLive(state);
        }

        public void RefreshLive(CompanyRuntimeState state)
        {
            if (state == null) return;

            if (priceText != null)
            {
                priceText.text = InvestorProTheme.FormatCurrency(state.CurrentPrice);
            }
            if (changePctText != null)
            {
                double pct = state.TodayChangePercent;
                changePctText.text = InvestorProTheme.FormatSignedPercent(pct);
                changePctText.color = InvestorProTheme.GetDeltaColor(pct);
            }
        }
    }
}
