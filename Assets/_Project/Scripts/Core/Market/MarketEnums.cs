namespace StockSim.Core.Market
{
    public enum MarketSector
    {
        Technology = 0,
        Healthcare = 1,
        Finance = 2,
        Energy = 3,
        Automotive = 4,
        Defense = 5,
        ConsumerGoods = 6,
        Chemicals = 7,
        RealEstate = 8,
        Telecommunications = 9
    }

    public enum RiskTier
    {
        Safe = 0,
        Steady = 1,
        Risky = 2
    }

    public enum CompanySizeCategory
    {
        MicroCap = 0,
        SmallCap = 1,
        MidCap = 2,
        LargeCap = 3
    }

    public enum ChartArchetype
    {
        SteadyBlueChip = 0,
        OversoldPullback = 1,
        OverheatedRunner = 2,
        RangeBound = 3
    }

    public static class MarketSectorExtensions
    {
        public static string ToDisplayName(this MarketSector sector)
        {
            switch (sector)
            {
                case MarketSector.Defense: return "Defense";
                case MarketSector.ConsumerGoods: return "Consumer Goods";
                case MarketSector.RealEstate: return "Real Estate";
                default: return sector.ToString();
            }
        }

        public static bool TryParseSector(string raw, out MarketSector sector)
        {
            if (string.Equals(raw, "Defence", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "Defense", System.StringComparison.OrdinalIgnoreCase))
            {
                sector = MarketSector.Defense;
                return true;
            }
            return System.Enum.TryParse(raw, ignoreCase: true, out sector);
        }

        public static string ToIdPrefix(this MarketSector sector)
        {
            switch (sector)
            {
                case MarketSector.Technology: return "TECH";
                case MarketSector.Healthcare: return "HEALTH";
                case MarketSector.Finance: return "FIN";
                case MarketSector.Energy: return "ENG";
                case MarketSector.Automotive: return "AUTO";
                case MarketSector.Defense: return "DEF";
                case MarketSector.ConsumerGoods: return "CONS";
                case MarketSector.Chemicals: return "CHEM";
                case MarketSector.RealEstate: return "REAL";
                case MarketSector.Telecommunications: return "TELE";
                default: return "COMP";
            }
        }

        public static CompanySizeCategory DeriveSizeCategory(double marketCapUsd)
        {
            if (marketCapUsd >= 10_000_000_000d) return CompanySizeCategory.LargeCap;
            if (marketCapUsd >= 2_000_000_000d) return CompanySizeCategory.MidCap;
            if (marketCapUsd >= 300_000_000d) return CompanySizeCategory.SmallCap;
            return CompanySizeCategory.MicroCap;
        }
    }
}
