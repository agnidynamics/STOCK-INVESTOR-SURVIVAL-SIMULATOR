using System;
using System.Collections.Generic;
using StockSim.Core.Market;
using UnityEngine;

namespace StockSim.Data
{
    [Serializable]
    public sealed class CompanyEntry
    {
        [SerializeField] private string companyId;
        [SerializeField] private string companyName;
        [SerializeField] private string ticker;
        [SerializeField] private MarketSector sector;
        [SerializeField] private double marketCapitalizationUsd;
        [SerializeField] private double initialSharePrice;
        [SerializeField] private RiskTier riskTier;
        [SerializeField] private double monthlyDividendPerShare;
        [SerializeField, TextArea(2, 4)] private string businessDescription;

        public string CompanyId => companyId;
        public string CompanyName => companyName;
        public string Ticker => ticker;
        public MarketSector Sector => sector;
        public double MarketCapitalizationUsd => marketCapitalizationUsd;
        public double InitialSharePrice => initialSharePrice;
        public RiskTier RiskTier => riskTier;
        public double MonthlyDividendPerShare => monthlyDividendPerShare;
        public string BusinessDescription => businessDescription;

        public CompanySizeCategory DerivedSizeCategory =>
            MarketSectorExtensions.DeriveSizeCategory(marketCapitalizationUsd);

        public CompanyEntry(
            string companyId,
            string companyName,
            string ticker,
            MarketSector sector,
            double marketCapitalizationUsd,
            double initialSharePrice,
            RiskTier riskTier,
            double monthlyDividendPerShare,
            string businessDescription)
        {
            this.companyId = companyId;
            this.companyName = companyName;
            this.ticker = ticker;
            this.sector = sector;
            this.marketCapitalizationUsd = marketCapitalizationUsd;
            this.initialSharePrice = Math.Max(1.00d, Math.Round(initialSharePrice, 2, MidpointRounding.AwayFromZero));
            this.riskTier = riskTier;
            this.monthlyDividendPerShare = riskTier == RiskTier.Safe
                ? Math.Round(monthlyDividendPerShare, 2, MidpointRounding.AwayFromZero)
                : 0.00d;
            this.businessDescription = businessDescription;
        }
    }

    [CreateAssetMenu(fileName = "CompanyDatabase", menuName = "StockSim/Data/Company Database")]
    public sealed class CompanyDatabase : ScriptableObject
    {
        [SerializeField] private List<CompanyEntry> companies = new List<CompanyEntry>();

        private Dictionary<string, CompanyEntry> _lookupById;

        public IReadOnlyList<CompanyEntry> Companies => companies;

        public CompanyEntry GetById(string companyId)
        {
            if (string.IsNullOrEmpty(companyId))
            {
                return null;
            }

            if (_lookupById == null || _lookupById.Count != companies.Count)
            {
                _lookupById = new Dictionary<string, CompanyEntry>(companies.Count, StringComparer.Ordinal);
                for (int i = 0; i < companies.Count; i++)
                {
                    CompanyEntry entry = companies[i];
                    if (entry != null && !string.IsNullOrEmpty(entry.CompanyId))
                    {
                        _lookupById[entry.CompanyId] = entry;
                    }
                }
            }

            return _lookupById.TryGetValue(companyId, out CompanyEntry found) ? found : null;
        }

        public void SetCompanies(List<CompanyEntry> entries)
        {
            companies = entries ?? new List<CompanyEntry>();
            _lookupById = null;
        }

        public List<CompanyDefinition> ToCoreDefinitions()
        {
            var result = new List<CompanyDefinition>(companies.Count);
            for (int i = 0; i < companies.Count; i++)
            {
                CompanyEntry e = companies[i];
                if (e == null) continue;
                result.Add(new CompanyDefinition(
                    e.CompanyId,
                    e.CompanyName,
                    e.Ticker,
                    e.Sector,
                    e.MarketCapitalizationUsd,
                    e.InitialSharePrice,
                    e.RiskTier,
                    e.MonthlyDividendPerShare,
                    e.BusinessDescription));
            }
            return result;
        }
    }
}
