using System;
using System.Collections.Generic;
using StockSim.Core.Market;

namespace StockSim.Core.Portfolio
{
    public sealed class HoldingState
    {
        public string CompanyId { get; set; }
        public int SharesOwned { get; set; }
        public double AveragePurchasePrice { get; set; }
        public double RemainingCostBasis { get; set; }

        public HoldingState()
        {
        }

        public HoldingState(string companyId, int sharesOwned, double averagePurchasePrice, double remainingCostBasis)
        {
            CompanyId = companyId;
            SharesOwned = sharesOwned;
            AveragePurchasePrice = averagePurchasePrice;
            RemainingCostBasis = remainingCostBasis;
        }
    }

    public sealed class HoldingValuation
    {
        public string CompanyId { get; set; }
        public string CompanyName { get; set; }
        public string Ticker { get; set; }
        public RiskTier RiskTier { get; set; }
        public double MonthlyDividendPerShare { get; set; }
        public int SharesOwned { get; set; }
        public double AveragePurchasePrice { get; set; }
        public double CurrentPrice { get; set; }
        public double RemainingCostBasis { get; set; }
        public double CurrentMarketValue { get; set; }
        public double UnrealizedPnLUsd { get; set; }
        public double UnrealizedPnLPercent { get; set; }
    }

    public sealed class TradeResult
    {
        public bool Success { get; }
        public string FailureReason { get; }
        public double TotalAmountUsd { get; }
        public int SharesTraded { get; }

        public TradeResult(bool success, string failureReason, double totalAmountUsd, int sharesTraded)
        {
            Success = success;
            FailureReason = failureReason ?? string.Empty;
            TotalAmountUsd = totalAmountUsd;
            SharesTraded = sharesTraded;
        }
    }

    public sealed class PortfolioService
    {
        private readonly Dictionary<string, HoldingState> _holdings = new Dictionary<string, HoldingState>(StringComparer.Ordinal);

        public IReadOnlyCollection<HoldingState> Holdings => _holdings.Values;

        public HoldingState GetHolding(string companyId)
        {
            if (string.IsNullOrEmpty(companyId)) return null;
            return _holdings.TryGetValue(companyId, out HoldingState h) ? h : null;
        }

        public void ReplaceHoldings(IEnumerable<HoldingState> holdings)
        {
            _holdings.Clear();
            if (holdings == null) return;
            foreach (HoldingState h in holdings)
            {
                if (h != null && !string.IsNullOrEmpty(h.CompanyId) && h.SharesOwned > 0)
                {
                    _holdings[h.CompanyId] = new HoldingState(
                        h.CompanyId,
                        h.SharesOwned,
                        MathUtil.Round2(h.AveragePurchasePrice),
                        MathUtil.Round2(h.RemainingCostBasis));
                }
            }
        }

        public TradeResult TryBuy(
            string companyId,
            int quantity,
            double lockedPrice,
            bool isMarketOpen,
            ref double availableCash,
            IReadOnlyDictionary<string, CompanyRuntimeState> companies = null)
        {
            if (!isMarketOpen)
            {
                return new TradeResult(false, "Market is closed.", 0.0d, 0);
            }
            if (string.IsNullOrEmpty(companyId))
            {
                return new TradeResult(false, "Invalid company ID.", 0.0d, 0);
            }
            if (companies != null && !companies.ContainsKey(companyId))
            {
                return new TradeResult(false, "Unknown company.", 0.0d, 0);
            }
            if (quantity <= 0)
            {
                return new TradeResult(false, "Quantity must be at least 1.", 0.0d, 0);
            }
            if (lockedPrice < 1.00d)
            {
                return new TradeResult(false, "Invalid share price.", 0.0d, 0);
            }

            double purchaseCost = MathUtil.Round2(quantity * lockedPrice);
            if (purchaseCost > availableCash + 1e-9d)
            {
                return new TradeResult(false, "Insufficient cash.", 0.0d, 0);
            }

            availableCash = MathUtil.Round2(Math.Max(0.0d, availableCash - purchaseCost));

            if (_holdings.TryGetValue(companyId, out HoldingState existing))
            {
                double newCostBasis = MathUtil.Round2(existing.RemainingCostBasis + purchaseCost);
                int newShares = existing.SharesOwned + quantity;
                double newAvg = MathUtil.Round2(newCostBasis / newShares);
                existing.SharesOwned = newShares;
                existing.RemainingCostBasis = newCostBasis;
                existing.AveragePurchasePrice = newAvg;
            }
            else
            {
                double avgPrice = MathUtil.Round2(purchaseCost / quantity);
                _holdings[companyId] = new HoldingState(companyId, quantity, avgPrice, purchaseCost);
            }

            return new TradeResult(true, string.Empty, purchaseCost, quantity);
        }

        public TradeResult TrySell(
            string companyId,
            int quantity,
            double lockedPrice,
            bool isMarketOpen,
            ref double availableCash)
        {
            if (!isMarketOpen)
            {
                return new TradeResult(false, "Market is closed.", 0.0d, 0);
            }
            if (string.IsNullOrEmpty(companyId) || !_holdings.TryGetValue(companyId, out HoldingState existing))
            {
                return new TradeResult(false, "No shares owned.", 0.0d, 0);
            }
            if (quantity <= 0 || quantity > existing.SharesOwned)
            {
                return new TradeResult(false, "Invalid sell quantity.", 0.0d, 0);
            }
            if (lockedPrice < 1.00d)
            {
                return new TradeResult(false, "Invalid share price.", 0.0d, 0);
            }

            double saleProceeds = MathUtil.Round2(quantity * lockedPrice);
            availableCash = MathUtil.Round2(availableCash + saleProceeds);

            int newShares = existing.SharesOwned - quantity;
            if (newShares == 0)
            {
                _holdings.Remove(companyId);
            }
            else
            {
                // AveragePurchasePrice remains UNCHANGED on partial sells.
                existing.SharesOwned = newShares;
                existing.RemainingCostBasis = MathUtil.Round2(existing.AveragePurchasePrice * newShares);
            }

            return new TradeResult(true, string.Empty, saleProceeds, quantity);
        }

        public List<HoldingValuation> GetValuationsSortedByCompanyName(
            IReadOnlyDictionary<string, CompanyRuntimeState> companies)
        {
            var result = new List<HoldingValuation>(_holdings.Count);
            if (companies == null) return result;

            foreach (HoldingState h in _holdings.Values)
            {
                if (!companies.TryGetValue(h.CompanyId, out CompanyRuntimeState state))
                {
                    continue;
                }

                double marketValue = MathUtil.Round2(h.SharesOwned * state.CurrentPrice);
                double unrealizedUsd = MathUtil.Round2(marketValue - h.RemainingCostBasis);
                double unrealizedPct = h.RemainingCostBasis > 0.0d
                    ? MathUtil.Round2((unrealizedUsd / h.RemainingCostBasis) * 100.0d)
                    : 0.00d;

                result.Add(new HoldingValuation
                {
                    CompanyId = h.CompanyId,
                    CompanyName = state.Definition.CompanyName,
                    Ticker = state.Definition.Ticker,
                    RiskTier = state.Definition.RiskTier,
                    MonthlyDividendPerShare = state.Definition.MonthlyDividendPerShare,
                    SharesOwned = h.SharesOwned,
                    AveragePurchasePrice = h.AveragePurchasePrice,
                    CurrentPrice = state.CurrentPrice,
                    RemainingCostBasis = h.RemainingCostBasis,
                    CurrentMarketValue = marketValue,
                    UnrealizedPnLUsd = unrealizedUsd,
                    UnrealizedPnLPercent = unrealizedPct
                });
            }

            result.Sort((a, b) => string.Compare(a.CompanyName, b.CompanyName, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        public double CalculateTotalMarketValue(IReadOnlyDictionary<string, CompanyRuntimeState> companies)
        {
            double total = 0.0d;
            if (companies == null) return 0.0d;

            foreach (HoldingState h in _holdings.Values)
            {
                if (companies.TryGetValue(h.CompanyId, out CompanyRuntimeState state))
                {
                    total += MathUtil.Round2(h.SharesOwned * state.CurrentPrice);
                }
            }
            return MathUtil.Round2(total);
        }
    }
}
