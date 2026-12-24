using System;
using System.Collections.Generic;
using StockSim.Core.Market;
using StockSim.Core.News;
using UnityEngine;

namespace StockSim.Data
{
    [Serializable]
    public sealed class NewsEntry
    {
        [SerializeField] private string newsId;
        [SerializeField] private string headline;
        [SerializeField, TextArea(3, 5)] private string body;
        [SerializeField] private NewsType newsType;
        [SerializeField] private List<MarketSector> positiveSectors = new List<MarketSector>();
        [SerializeField] private List<MarketSector> negativeSectors = new List<MarketSector>();

        public string NewsId => newsId;
        public string Headline => headline;
        public string Body => body;
        public NewsType NewsType => newsType;
        public IReadOnlyList<MarketSector> PositiveSectors => positiveSectors;
        public IReadOnlyList<MarketSector> NegativeSectors => negativeSectors;

        public NewsEntry(
            string newsId,
            string headline,
            string body,
            NewsType newsType,
            List<MarketSector> positiveSectors,
            List<MarketSector> negativeSectors)
        {
            this.newsId = newsId;
            this.headline = headline;
            this.body = body;
            this.newsType = newsType;
            this.positiveSectors = positiveSectors ?? new List<MarketSector>();
            this.negativeSectors = negativeSectors ?? new List<MarketSector>();
        }

        public NewsEntryData ToCoreData()
        {
            return new NewsEntryData(newsId, headline, body, newsType, positiveSectors, negativeSectors);
        }
    }

    [Serializable]
    public sealed class CompanyCatalystTemplateEntry
    {
        [SerializeField] private string templateId;
        [SerializeField] private NewsType newsType;
        [SerializeField] private CatalystType catalystType;
        [SerializeField] private bool isPositive = true;
        [SerializeField] private bool isExtreme;
        [SerializeField] private double dealValueMinUsd = 1_000_000_000d;
        [SerializeField] private double dealValueMaxUsd = 4_000_000_000d;
        [SerializeField] private List<MarketSector> eligibleSectors = new List<MarketSector>();
        [SerializeField] private string headlineTemplate;
        [SerializeField, TextArea(2, 4)] private string bodyTemplate;

        public string TemplateId => templateId;
        public NewsType NewsType => newsType;
        public CatalystType CatalystType => catalystType;
        public bool IsPositive => isPositive;
        public bool IsExtreme => isExtreme;
        public double DealValueMinUsd => dealValueMinUsd;
        public double DealValueMaxUsd => dealValueMaxUsd;
        public IReadOnlyList<MarketSector> EligibleSectors => eligibleSectors;
        public string HeadlineTemplate => headlineTemplate;
        public string BodyTemplate => bodyTemplate;

        public CompanyCatalystTemplateEntry() { }

        public CompanyCatalystTemplateEntry(
            string templateId,
            NewsType newsType,
            CatalystType catalystType,
            bool isPositive,
            bool isExtreme,
            double dealValueMinUsd,
            double dealValueMaxUsd,
            List<MarketSector> eligibleSectors,
            string headlineTemplate,
            string bodyTemplate)
        {
            this.templateId = templateId;
            this.newsType = newsType;
            this.catalystType = catalystType;
            this.isPositive = isPositive;
            this.isExtreme = isExtreme;
            this.dealValueMinUsd = dealValueMinUsd;
            this.dealValueMaxUsd = dealValueMaxUsd;
            this.eligibleSectors = eligibleSectors ?? new List<MarketSector>();
            this.headlineTemplate = headlineTemplate;
            this.bodyTemplate = bodyTemplate;
        }

        public CompanyCatalystTemplate ToCoreTemplate()
        {
            return new CompanyCatalystTemplate(
                templateId,
                newsType,
                catalystType,
                isPositive,
                isExtreme,
                dealValueMinUsd,
                dealValueMaxUsd,
                eligibleSectors,
                headlineTemplate,
                bodyTemplate);
        }
    }

    [Serializable]
    public sealed class MacroNewsEntry
    {
        [SerializeField] private string newsId;
        [SerializeField] private string headline;
        [SerializeField, TextArea(2, 4)] private string body;
        [SerializeField] private bool isPositive = true;

        public string NewsId => newsId;
        public string Headline => headline;
        public string Body => body;
        public bool IsPositive => isPositive;

        public MacroNewsEntry() { }

        public MacroNewsEntry(string newsId, string headline, string body, bool isPositive)
        {
            this.newsId = newsId;
            this.headline = headline;
            this.body = body;
            this.isPositive = isPositive;
        }

        public NewsEntryData ToCoreData()
        {
            return NewsEntryData.CreateMacro(newsId, headline, body, isPositive);
        }
    }

    [CreateAssetMenu(fileName = "NewsDatabase", menuName = "StockSim/Data/News Database")]
    public sealed class NewsDatabase : ScriptableObject
    {
        [SerializeField] private List<NewsEntry> morningNews = new List<NewsEntry>();
        [SerializeField] private List<NewsEntry> breakingNews = new List<NewsEntry>();
        [SerializeField] private List<CompanyCatalystTemplateEntry> catalystTemplates = new List<CompanyCatalystTemplateEntry>();
        [SerializeField] private List<MacroNewsEntry> macroNews = new List<MacroNewsEntry>();

        public IReadOnlyList<NewsEntry> MorningNews => morningNews;
        public IReadOnlyList<NewsEntry> BreakingNews => breakingNews;
        public IReadOnlyList<CompanyCatalystTemplateEntry> CatalystTemplates => catalystTemplates;
        public IReadOnlyList<MacroNewsEntry> MacroNews => macroNews;

        public void SetEntries(List<NewsEntry> morning, List<NewsEntry> breaking)
        {
            morningNews = morning ?? new List<NewsEntry>();
            breakingNews = breaking ?? new List<NewsEntry>();
        }

        public void SetCatalystTemplates(List<CompanyCatalystTemplateEntry> templates)
        {
            catalystTemplates = templates ?? new List<CompanyCatalystTemplateEntry>();
        }

        public void PopulateDefaultMacroNews()
        {
            macroNews = new List<MacroNewsEntry>
            {
                // Positive US Economy Stories (7)
                new MacroNewsEntry("MACRO_P01", "US GDP growth tops analyst forecasts in latest report", "Broad business investment and resilient services demand lifted national economic output across all sectors.", true),
                new MacroNewsEntry("MACRO_P02", "Federal Reserve signals steady rate path with dovish tone", "Policymakers hinted at supportive credit conditions ahead, boosting investor appetite across equity markets.", true),
                new MacroNewsEntry("MACRO_P03", "CPI inflation cools sharply on easing energy and freight costs", "Lower input inflation improved profit margin expectations for both industrial producers and consumer firms.", true),
                new MacroNewsEntry("MACRO_P04", "US consumer spending surges ahead of seasonal expectations", "Household retail outlays strengthened broadly as wage gains and employment confidence stayed firm.", true),
                new MacroNewsEntry("MACRO_P05", "Manufacturing index rebounds into clear expansion territory", "Factory orders and industrial utilization climbed higher, signaling healthier demand across the broader economy.", true),
                new MacroNewsEntry("MACRO_P06", "Nonfarm payroll additions beat consensus with low jobless claims", "Strong labor market momentum underpinned steady earnings sentiment for domestic equities.", true),
                new MacroNewsEntry("MACRO_P07", "Treasury yields ease as productivity data accelerates", "Moderating borrowing costs and rising worker output lifted valuations across large and small cap stocks.", true),

                // Negative US Economy Stories (7)
                new MacroNewsEntry("MACRO_N01", "US GDP estimate revised lower on weaker capital spending", "Slower business equipment orders dampened broad economic growth expectations across Wall Street.", false),
                new MacroNewsEntry("MACRO_N02", "Federal Reserve warns interest rates may stay elevated longer", "Tighter monetary policy rhetoric weighed on risk appetite and equity multiples market-wide.", false),
                new MacroNewsEntry("MACRO_N03", "CPI inflation spike surprises traders on sticky service costs", "Hotter consumer price pressures raised concern over squeezing corporate margins and household budgets.", false),
                new MacroNewsEntry("MACRO_N04", "Retail consumer spending slumps as credit delinquencies edge up", "Pullbacks in discretionary household purchases clouded revenue forecasts across major sectors.", false),
                new MacroNewsEntry("MACRO_N05", "Manufacturing activity contracts for second straight month", "Softening industrial orders and export slowdowns pressured sentiment across cyclical and defensive stocks.", false),
                new MacroNewsEntry("MACRO_N06", "Jobless claims jump unexpectedly amid corporate hiring freeze", "Cooling labor figures sparked broader caution over near-term demand and consumer confidence.", false),
                new MacroNewsEntry("MACRO_N07", "Global shipping disruptions stoke broader cost pressures", "Rising container rates and port delays added fresh macro headwinds across domestic supply chains.", false)
            };
        }

        public void PopulateDefaultCatalystTemplates()
        {
            catalystTemplates = new List<CompanyCatalystTemplateEntry>
            {
                // Morning Positive Catalysts
                new CompanyCatalystTemplateEntry(
                    "CAT_M_01", NewsType.Morning, CatalystType.GovtContract, true, false,
                    2_500_000_000d, 6_000_000_000d,
                    new List<MarketSector> { MarketSector.Defense, MarketSector.Technology, MarketSector.Energy },
                    "US Government awards {DealFormatted} multi-year contract to {Company} ({Ticker})",
                    "Federal procurement officials finalized a {DealFormatted} multi-year {Sector} agreement with {Company} ({Ticker}), expanding its long-term revenue backlog."),
                new CompanyCatalystTemplateEntry(
                    "CAT_M_02", NewsType.Morning, CatalystType.MajorDeal, true, false,
                    1_200_000_000d, 4_500_000_000d,
                    new List<MarketSector> { MarketSector.Technology, MarketSector.Telecommunications, MarketSector.Automotive },
                    "{Company} ({Ticker}) signs {DealFormatted} global supply partnership",
                    "{Company} ({Ticker}) announced a {DealFormatted} commercial distribution agreement across major international {Sector} accounts."),
                new CompanyCatalystTemplateEntry(
                    "CAT_M_03", NewsType.Morning, CatalystType.Earnings, true, false,
                    600_000_000d, 2_400_000_000d,
                    new List<MarketSector>(),
                    "{Company} ({Ticker}) beats quarterly forecast by {DealFormatted} in net bookings",
                    "Stronger customer demand pushed {Company} ({Ticker}) quarterly {Sector} bookings {DealFormatted} ahead of consensus estimates."),
                new CompanyCatalystTemplateEntry(
                    "CAT_M_04", NewsType.Morning, CatalystType.MajorDeal, true, false,
                    900_000_000d, 3_500_000_000d,
                    new List<MarketSector> { MarketSector.Healthcare, MarketSector.Chemicals, MarketSector.ConsumerGoods },
                    "{Company} ({Ticker}) secures {DealFormatted} flagship product distribution deal",
                    "Hospital and retail buyers committed {DealFormatted} in multi-year volume orders from {Company} ({Ticker}) within {Sector} markets."),
                new CompanyCatalystTemplateEntry(
                    "CAT_M_05", NewsType.Morning, CatalystType.GovtContract, true, true,
                    4_000_000_000d, 8_000_000_000d,
                    new List<MarketSector> { MarketSector.Defense, MarketSector.Energy },
                    "Pentagon clears {DealFormatted} next-gen program for {Company} ({Ticker})",
                    "Defense and infrastructure planners cleared a landmark {DealFormatted} modernization award to {Company} ({Ticker}) in the {Sector} division."),

                // Morning Negative Catalysts
                new CompanyCatalystTemplateEntry(
                    "CAT_M_06", NewsType.Morning, CatalystType.LawsuitOrRecall, false, false,
                    800_000_000d, 3_200_000_000d,
                    new List<MarketSector> { MarketSector.Automotive, MarketSector.Healthcare, MarketSector.ConsumerGoods },
                    "{Company} ({Ticker}) faces {DealFormatted} product recall liability",
                    "Quality inspectors flagged component defects at {Company} ({Ticker}), creating an estimated {DealFormatted} remediation cost across {Sector} units."),
                new CompanyCatalystTemplateEntry(
                    "CAT_M_07", NewsType.Morning, CatalystType.LawsuitOrRecall, false, false,
                    1_000_000_000d, 3_800_000_000d,
                    new List<MarketSector> { MarketSector.Finance, MarketSector.Technology, MarketSector.Telecommunications },
                    "Regulators levy {DealFormatted} compliance penalty against {Company} ({Ticker})",
                    "Authorities issued a {DealFormatted} enforcement settlement targeting {Company} ({Ticker}) data and {Sector} reporting controls."),
                new CompanyCatalystTemplateEntry(
                    "CAT_M_08", NewsType.Morning, CatalystType.Earnings, false, false,
                    500_000_000d, 2_200_000_000d,
                    new List<MarketSector>(),
                    "{Company} ({Ticker}) slashes guidance citing {DealFormatted} order shortfall",
                    "Management at {Company} ({Ticker}) warned investors of a {DealFormatted} delayed order backlog across its {Sector} portfolio."),
                new CompanyCatalystTemplateEntry(
                    "CAT_M_09", NewsType.Morning, CatalystType.MajorDeal, false, false,
                    1_200_000_000d, 4_000_000_000d,
                    new List<MarketSector> { MarketSector.Defense, MarketSector.Energy, MarketSector.RealEstate },
                    "{Company} ({Ticker}) loses {DealFormatted} renewal bid to rival consortium",
                    "Key anchor clients declined to renew a {DealFormatted} {Sector} service contract previously operated by {Company} ({Ticker})."),

                // Breaking Catalysts (Mid-day 10:00 AM - 1:00 PM)
                new CompanyCatalystTemplateEntry(
                    "CAT_B_01", NewsType.Breaking, CatalystType.MajorDeal, true, false,
                    1_500_000_000d, 4_800_000_000d,
                    new List<MarketSector>(),
                    "URGENT: {Company} ({Ticker}) inks {DealFormatted} enterprise buyout contract",
                    "Mid-session filings confirmed {Company} ({Ticker}) secured an unexpected {DealFormatted} {Sector} commercial contract effective immediately."),
                new CompanyCatalystTemplateEntry(
                    "CAT_B_02", NewsType.Breaking, CatalystType.GovtContract, true, false,
                    2_000_000_000d, 5_500_000_000d,
                    new List<MarketSector> { MarketSector.Defense, MarketSector.Technology, MarketSector.Healthcare },
                    "FLASH: Federal agency awards {DealFormatted} emergency contract to {Company} ({Ticker})",
                    "Washington officials announced an accelerated {DealFormatted} {Sector} award for {Company} ({Ticker}) during midday trading."),
                new CompanyCatalystTemplateEntry(
                    "CAT_B_03", NewsType.Breaking, CatalystType.Earnings, true, true,
                    1_800_000_000d, 5_000_000_000d,
                    new List<MarketSector>(),
                    "FLASH: {Company} ({Ticker}) unveils {DealFormatted} share buyback and profit raise",
                    "Board directors at {Company} ({Ticker}) authorized a {DealFormatted} capital return plan alongside higher {Sector} margin guidance."),
                new CompanyCatalystTemplateEntry(
                    "CAT_B_04", NewsType.Breaking, CatalystType.LawsuitOrRecall, false, false,
                    1_000_000_000d, 3_600_000_000d,
                    new List<MarketSector>(),
                    "ALERT: Federal court orders {DealFormatted} antitrust fine on {Company} ({Ticker})",
                    "A mid-day ruling imposed a {DealFormatted} penalty on {Company} ({Ticker}), pressuring {Sector} sentiment across the trading floor."),
                new CompanyCatalystTemplateEntry(
                    "CAT_B_05", NewsType.Breaking, CatalystType.LawsuitOrRecall, false, true,
                    2_200_000_000d, 6_000_000_000d,
                    new List<MarketSector> { MarketSector.Automotive, MarketSector.Chemicals, MarketSector.Energy },
                    "URGENT: Operations halt at {Company} ({Ticker}) flags {DealFormatted} exposure",
                    "Safety regulators ordered temporary shutdowns at key {Company} ({Ticker}) {Sector} facilities representing {DealFormatted} in annual output."),
                new CompanyCatalystTemplateEntry(
                    "CAT_B_06", NewsType.Breaking, CatalystType.Earnings, false, false,
                    700_000_000d, 2_500_000_000d,
                    new List<MarketSector>(),
                    "ALERT: {Company} ({Ticker}) CFO flags {DealFormatted} margin write-down",
                    "An unscheduled filing from {Company} ({Ticker}) revealed a {DealFormatted} {Sector} inventory impairment for the current quarter.")
            };
        }

        public List<NewsEntryData> ToCoreMorningEntries()
        {
            var result = new List<NewsEntryData>(morningNews.Count);
            for (int i = 0; i < morningNews.Count; i++)
            {
                if (morningNews[i] != null) result.Add(morningNews[i].ToCoreData());
            }
            return result;
        }

        public List<NewsEntryData> ToCoreBreakingEntries()
        {
            var result = new List<NewsEntryData>(breakingNews.Count);
            for (int i = 0; i < breakingNews.Count; i++)
            {
                if (breakingNews[i] != null) result.Add(breakingNews[i].ToCoreData());
            }
            return result;
        }

        public List<CompanyCatalystTemplate> ToCoreCatalystTemplates()
        {
            var result = new List<CompanyCatalystTemplate>(catalystTemplates.Count);
            for (int i = 0; i < catalystTemplates.Count; i++)
            {
                if (catalystTemplates[i] != null) result.Add(catalystTemplates[i].ToCoreTemplate());
            }
            return result;
        }

        public List<NewsEntryData> ToCoreMacroEntries()
        {
            var result = new List<NewsEntryData>(macroNews.Count);
            for (int i = 0; i < macroNews.Count; i++)
            {
                if (macroNews[i] != null) result.Add(macroNews[i].ToCoreData());
            }
            return result;
        }
    }
}
