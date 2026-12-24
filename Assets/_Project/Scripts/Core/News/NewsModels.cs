using System;
using System.Collections.Generic;
using StockSim.Core.Market;

namespace StockSim.Core.News
{
    public enum NewsType
    {
        Morning = 0,
        Breaking = 1
    }

    public enum NewsTier
    {
        Macro = 0,
        Sector = 1,
        Company = 2
    }

    public enum CatalystType
    {
        None = 0,
        GovtContract = 1,
        MajorDeal = 2,
        Earnings = 3,
        LawsuitOrRecall = 4
    }

    public sealed class CompanyCatalystTemplate
    {
        public string TemplateId { get; }
        public NewsType NewsType { get; }
        public CatalystType CatalystType { get; }
        public bool IsPositive { get; }
        public bool IsExtreme { get; }
        public double DealValueMinUsd { get; }
        public double DealValueMaxUsd { get; }
        public IReadOnlyList<MarketSector> EligibleSectors { get; }
        public string HeadlineTemplate { get; }
        public string BodyTemplate { get; }

        public CompanyCatalystTemplate(
            string templateId,
            NewsType newsType,
            CatalystType catalystType,
            bool isPositive,
            bool isExtreme,
            double dealValueMinUsd,
            double dealValueMaxUsd,
            IEnumerable<MarketSector> eligibleSectors,
            string headlineTemplate,
            string bodyTemplate)
        {
            TemplateId = templateId ?? string.Empty;
            NewsType = newsType;
            CatalystType = catalystType;
            IsPositive = isPositive;
            IsExtreme = isExtreme;
            DealValueMinUsd = dealValueMinUsd;
            DealValueMaxUsd = dealValueMaxUsd;
            EligibleSectors = eligibleSectors != null ? new List<MarketSector>(eligibleSectors) : new List<MarketSector>();
            HeadlineTemplate = headlineTemplate ?? string.Empty;
            BodyTemplate = bodyTemplate ?? string.Empty;
        }
    }

    public static class CatalystCalculator
    {
        public static double GetBaseSignal(CatalystType catalystType, MarketBalanceSettings settings)
        {
            switch (catalystType)
            {
                case CatalystType.GovtContract: return settings != null ? settings.CatalystBaseGovtContract : 0.04d;
                case CatalystType.MajorDeal: return settings != null ? settings.CatalystBaseMajorDeal : 0.025d;
                case CatalystType.Earnings: return settings != null ? settings.CatalystBaseEarnings : 0.03d;
                case CatalystType.LawsuitOrRecall: return settings != null ? settings.CatalystBaseLawsuitOrRecall : 0.035d;
                default: return 0.025d;
            }
        }

        public static double CalculateDay1TargetPercent(
            CatalystType catalystType,
            double dealValueUsd,
            double companyMarketCapUsd,
            bool isPositive,
            bool isExtreme,
            double variance,
            MarketBalanceSettings settings = null)
        {
            double k = settings != null ? settings.CatalystMaterialityK : 0.14d;
            double negAsym = settings != null ? settings.CatalystNegativeAsymmetry : 1.20d;
            double stdClamp = settings != null ? settings.CatalystStandardClamp : 0.20d;
            double extClamp = settings != null ? settings.CatalystExtremeClamp : 0.35d;

            double materiality = companyMarketCapUsd > 0.0d
                ? Math.Sqrt(Math.Max(0.0d, dealValueUsd / companyMarketCapUsd))
                : 0.0d;
            double baseSignal = GetBaseSignal(catalystType, settings);
            double asymmetry = isPositive ? 1.0d : negAsym;
            double sign = isPositive ? 1.0d : -1.0d;
            double rawCatalyst = sign * (baseSignal + k * materiality) * asymmetry * variance;
            double clampLimit = isExtreme ? extClamp : stdClamp;
            return MathUtil.Clamp(rawCatalyst, -clampLimit, clampLimit);
        }

        public static string FormatDealCurrency(double usd)
        {
            if (usd >= 1_000_000_000.0d)
            {
                double b = usd / 1_000_000_000.0d;
                return "$" + b.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "B";
            }
            if (usd >= 1_000_000.0d)
            {
                double m = usd / 1_000_000.0d;
                return "$" + m.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "M";
            }
            return "$" + Math.Round(usd).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    public sealed class NewsEntryData
    {
        public string NewsId { get; }
        public string Headline { get; }
        public string Body { get; }
        public NewsType NewsType { get; }
        public IReadOnlyList<MarketSector> PositiveSectors { get; }
        public IReadOnlyList<MarketSector> NegativeSectors { get; }

        public bool IsCompanyCatalyst { get; }
        public NewsTier Tier { get; }
        public bool IsPositiveMacro { get; }
        public CatalystType CatalystType { get; }
        public string TargetCompanyId { get; }
        public string TargetCompanyName { get; }
        public string TargetTicker { get; }
        public MarketSector TargetSector { get; }
        public double DealValueUsd { get; }
        public bool IsPositiveCatalyst { get; }
        public bool IsExtremeCatalyst { get; }

        public NewsEntryData(
            string newsId,
            string headline,
            string body,
            NewsType newsType,
            IEnumerable<MarketSector> positiveSectors,
            IEnumerable<MarketSector> negativeSectors)
            : this(newsId, headline, body, newsType, positiveSectors, negativeSectors,
                false, CatalystType.None, string.Empty, string.Empty, string.Empty,
                MarketSector.Technology, 0.0d, true, false, NewsTier.Sector, true)
        {
        }

        public NewsEntryData(
            string newsId,
            string headline,
            string body,
            NewsType newsType,
            IEnumerable<MarketSector> positiveSectors,
            IEnumerable<MarketSector> negativeSectors,
            bool isCompanyCatalyst,
            CatalystType catalystType,
            string targetCompanyId,
            string targetCompanyName,
            string targetTicker,
            MarketSector targetSector,
            double dealValueUsd,
            bool isPositiveCatalyst,
            bool isExtremeCatalyst,
            NewsTier? tier = null,
            bool isPositiveMacro = true)
        {
            NewsId = newsId ?? string.Empty;
            Headline = headline ?? string.Empty;
            Body = body ?? string.Empty;
            NewsType = newsType;
            PositiveSectors = positiveSectors != null ? new List<MarketSector>(positiveSectors) : new List<MarketSector>();
            NegativeSectors = negativeSectors != null ? new List<MarketSector>(negativeSectors) : new List<MarketSector>();
            IsCompanyCatalyst = isCompanyCatalyst;
            Tier = tier ?? (isCompanyCatalyst ? NewsTier.Company : NewsTier.Sector);
            IsPositiveMacro = isPositiveMacro;
            CatalystType = catalystType;
            TargetCompanyId = targetCompanyId ?? string.Empty;
            TargetCompanyName = targetCompanyName ?? string.Empty;
            TargetTicker = targetTicker ?? string.Empty;
            TargetSector = targetSector;
            DealValueUsd = dealValueUsd;
            IsPositiveCatalyst = isPositiveCatalyst;
            IsExtremeCatalyst = isExtremeCatalyst;
        }

        public static NewsEntryData CreateMacro(string newsId, string headline, string body, bool isPositive)
        {
            return new NewsEntryData(
                newsId,
                headline,
                body,
                NewsType.Morning,
                positiveSectors: null,
                negativeSectors: null,
                isCompanyCatalyst: false,
                catalystType: CatalystType.None,
                targetCompanyId: string.Empty,
                targetCompanyName: string.Empty,
                targetTicker: string.Empty,
                targetSector: MarketSector.Technology,
                dealValueUsd: 0.0d,
                isPositiveCatalyst: isPositive,
                isExtremeCatalyst: false,
                tier: NewsTier.Macro,
                isPositiveMacro: isPositive);
        }
    }

    public sealed class SectorNewsOutcome
    {
        public MarketSector Sector { get; }
        public int HeadlineSign { get; }
        public double BaseMagnitude { get; }
        public bool IsFade { get; }
        public double OpeningGapRatio { get; }

        public SectorNewsOutcome(
            MarketSector sector,
            int headlineSign,
            double baseMagnitude,
            bool isFade,
            double openingGapRatio)
        {
            Sector = sector;
            HeadlineSign = headlineSign >= 0 ? 1 : -1;
            BaseMagnitude = baseMagnitude;
            IsFade = isFade;
            OpeningGapRatio = openingGapRatio;
        }
    }

    public sealed class NewsApplicationResult
    {
        public NewsEntryData Entry { get; }
        public IReadOnlyList<SectorNewsOutcome> SectorOutcomes { get; }

        public NewsApplicationResult(NewsEntryData entry, List<SectorNewsOutcome> sectorOutcomes)
        {
            Entry = entry;
            SectorOutcomes = sectorOutcomes ?? new List<SectorNewsOutcome>();
        }
    }
}
