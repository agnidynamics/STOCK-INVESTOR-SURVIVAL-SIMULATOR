using System;
using System.Collections.Generic;
using StockSim.Core.Market;

namespace StockSim.Core.Portfolio
{
    public sealed class DividendPayoutLine
    {
        public string CompanyId { get; set; }
        public string CompanyName { get; set; }
        public int SharesOwned { get; set; }
        public double DividendPerShare { get; set; }
        public double PayoutUsd { get; set; }
    }

    public sealed class DividendPayoutSummary
    {
        public DateTime PaymentDate { get; set; }
        public double TotalPayoutUsd { get; set; }
        public List<DividendPayoutLine> Lines { get; set; } = new List<DividendPayoutLine>();
    }

    public sealed class DividendService
    {
        public DividendPayoutSummary ProcessMonthlyDividends(
            DateTime date,
            IEnumerable<HoldingState> holdings,
            IReadOnlyDictionary<string, CompanyRuntimeState> companies,
            ref double availableCash)
        {
            var summary = new DividendPayoutSummary
            {
                PaymentDate = date.Date,
                TotalPayoutUsd = 0.00d
            };

            if (holdings == null || companies == null)
            {
                return summary;
            }

            double total = 0.0d;

            foreach (HoldingState h in holdings)
            {
                if (h == null || h.SharesOwned <= 0) continue;
                if (!companies.TryGetValue(h.CompanyId, out CompanyRuntimeState state)) continue;

                CompanyDefinition def = state.Definition;
                if (def.RiskTier != RiskTier.Safe || def.MonthlyDividendPerShare <= 0.0d)
                {
                    continue;
                }

                double payout = MathUtil.Round2(h.SharesOwned * def.MonthlyDividendPerShare);
                if (payout <= 0.0d) continue;

                total += payout;
                summary.Lines.Add(new DividendPayoutLine
                {
                    CompanyId = def.CompanyId,
                    CompanyName = def.CompanyName,
                    SharesOwned = h.SharesOwned,
                    DividendPerShare = def.MonthlyDividendPerShare,
                    PayoutUsd = payout
                });
            }

            summary.TotalPayoutUsd = MathUtil.Round2(total);
            availableCash = MathUtil.Round2(availableCash + summary.TotalPayoutUsd);
            return summary;
        }
    }
}
