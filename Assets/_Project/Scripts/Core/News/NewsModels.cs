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

    public sealed class NewsEntryData
    {
        public string NewsId { get; }
        public string Headline { get; }
        public string Body { get; }
        public NewsType NewsType { get; }
        public IReadOnlyList<MarketSector> PositiveSectors { get; }
        public IReadOnlyList<MarketSector> NegativeSectors { get; }

        public NewsEntryData(
            string newsId,
            string headline,
            string body,
            NewsType newsType,
            IEnumerable<MarketSector> positiveSectors,
            IEnumerable<MarketSector> negativeSectors)
        {
            NewsId = newsId ?? string.Empty;
            Headline = headline ?? string.Empty;
            Body = body ?? string.Empty;
            NewsType = newsType;
            PositiveSectors = positiveSectors != null ? new List<MarketSector>(positiveSectors) : new List<MarketSector>();
            NegativeSectors = negativeSectors != null ? new List<MarketSector>(negativeSectors) : new List<MarketSector>();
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
