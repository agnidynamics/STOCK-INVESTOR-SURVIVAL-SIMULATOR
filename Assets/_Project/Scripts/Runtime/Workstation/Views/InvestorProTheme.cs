using System.Globalization;
using StockSim.Core.Market;
using UnityEngine;

namespace StockSim.Runtime.Workstation.Views
{
    /// <summary>
    /// Visual palette and formatting helpers derived strictly from the InvestorPro concept art.
    /// </summary>
    public static class InvestorProTheme
    {
        public static readonly Color BgDeepNavy = Hex("#0B1526");
        public static readonly Color BarNavy = Hex("#08101E");
        public static readonly Color CardSlate = Hex("#11223A");
        public static readonly Color CardSlateAlt = Hex("#152A47");
        public static readonly Color CardRowEven = Hex("#0F1E33");
        public static readonly Color CardRowOdd = Hex("#13253E");
        public static readonly Color BorderSubtle = Hex("#213B61");

        public static readonly Color AccentCyan = Hex("#1E88E5");
        public static readonly Color AccentCyanBright = Hex("#38B6FF");
        public static readonly Color TabInactive = Hex("#142640");
        public static readonly Color TabActive = Hex("#1B4D7E");

        public static readonly Color ChipInactive = Hex("#13243C");
        public static readonly Color ChipActive = Hex("#1C5B96");

        public static readonly Color TextPrimary = Hex("#F2F6FC");
        public static readonly Color TextMuted = Hex("#8FA8C8");
        public static readonly Color TextSubtle = Hex("#6B84A6");
        public static readonly Color ChartYAxisLabel = Hex("#B2C7E0");

        public static readonly Color PositiveGreen = Hex("#2EE58C");
        public static readonly Color PositivePillBg = Hex("#123A2C");
        public static readonly Color NegativeRed = Hex("#F25C66");
        public static readonly Color NegativePillBg = Hex("#471C26");
        public static readonly Color WarningAmber = Hex("#F5B73B");
        public static readonly Color NeutralSlate = Hex("#9BB0CA");

        public static readonly Color BadgeSafeBg = Hex("#153A63");
        public static readonly Color BadgeSafeText = Hex("#7CC4FF");
        public static readonly Color BadgeSteadyBg = Hex("#4A3714");
        public static readonly Color BadgeSteadyText = Hex("#F6C95E");
        public static readonly Color BadgeRiskyBg = Hex("#4E1B24");
        public static readonly Color BadgeRiskyText = Hex("#FF858D");

        public static readonly Color BuyGreenBg = Hex("#168F57");
        public static readonly Color SellRedBg = Hex("#C63B48");
        public static readonly Color InfoBtnBg = Hex("#1A3556");
        public static readonly Color ModalBackdrop = new Color(0.016f, 0.039f, 0.078f, 0.78f);
        public static readonly Color GraphGridLine = new Color(0.32f, 0.45f, 0.62f, 0.18f);
        public static readonly Color GraphRefLine = new Color(0.75f, 0.84f, 0.95f, 0.50f);

        public static string FormatMarketCap(double marketCapUsd)
        {
            if (marketCapUsd >= 1_000_000_000_000d)
                return string.Format(CultureInfo.InvariantCulture, "${0:0.##}T", marketCapUsd / 1_000_000_000_000d);
            if (marketCapUsd >= 1_000_000_000d)
                return string.Format(CultureInfo.InvariantCulture, "${0:0.##}B", marketCapUsd / 1_000_000_000d);
            if (marketCapUsd >= 1_000_000d)
                return string.Format(CultureInfo.InvariantCulture, "${0:0.##}M", marketCapUsd / 1_000_000d);
            return FormatCurrency(marketCapUsd);
        }

        public static string FormatCurrency(double amount)
        {
            return amount < 0.0d
                ? string.Format(CultureInfo.InvariantCulture, "-${0:N2}", -amount)
                : string.Format(CultureInfo.InvariantCulture, "${0:N2}", amount);
        }

        public static string FormatSignedCurrency(double amount)
        {
            if (amount > 0.0001d) return string.Format(CultureInfo.InvariantCulture, "+${0:N2}", amount);
            if (amount < -0.0001d) return string.Format(CultureInfo.InvariantCulture, "-${0:N2}", -amount);
            return "$0.00";
        }

        public static string FormatSignedPercent(double percent)
        {
            if (percent > 0.0001d) return string.Format(CultureInfo.InvariantCulture, "+{0:0.00}%", percent);
            if (percent < -0.0001d) return string.Format(CultureInfo.InvariantCulture, "{0:0.00}%", percent);
            return "0.00%";
        }

        public static string FormatSizeCategory(CompanySizeCategory size)
        {
            switch (size)
            {
                case CompanySizeCategory.LargeCap: return "Large Cap";
                case CompanySizeCategory.MidCap: return "Mid Cap";
                case CompanySizeCategory.SmallCap: return "Small Cap";
                case CompanySizeCategory.MicroCap: return "Micro Cap";
                default: return size.ToString();
            }
        }

        public static Color GetDeltaColor(double value)
        {
            if (value > 0.0001d) return PositiveGreen;
            if (value < -0.0001d) return NegativeRed;
            return NeutralSlate;
        }

        public static void GetRiskBadgeColors(RiskTier tier, out Color bg, out Color fg)
        {
            switch (tier)
            {
                case RiskTier.Safe:
                    bg = BadgeSafeBg;
                    fg = BadgeSafeText;
                    break;
                case RiskTier.Steady:
                    bg = BadgeSteadyBg;
                    fg = BadgeSteadyText;
                    break;
                case RiskTier.Risky:
                    bg = BadgeRiskyBg;
                    fg = BadgeRiskyText;
                    break;
                default:
                    bg = BadgeSteadyBg;
                    fg = BadgeSteadyText;
                    break;
            }
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
