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
        public double StopLossPrice { get; set; }

        public HoldingState()
        {
        }

        public HoldingState(
            string companyId,
            int sharesOwned,
            double averagePurchasePrice,
            double remainingCostBasis,
            double stopLossPrice = 0.0d)
        {
            CompanyId = companyId;
            SharesOwned = sharesOwned;
            AveragePurchasePrice = averagePurchasePrice;
            RemainingCostBasis = remainingCostBasis;
            StopLossPrice = stopLossPrice > 0.0d ? MathUtil.Round2(stopLossPrice) : 0.0d;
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
        public double StopLossPrice { get; set; }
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

    public sealed class StopLossResult
    {
        public bool Success { get; }
        public string Message { get; }
        public double StopLossPrice { get; }

        public StopLossResult(bool success, string message, double stopLossPrice)
        {
            Success = success;
            Message = message ?? string.Empty;
            StopLossPrice = stopLossPrice;
        }
    }

    public sealed class StopLossExecutionEvent
    {
        public string CompanyId { get; }
        public string CompanyName { get; }
        public string Ticker { get; }
        public int SharesSold { get; }
        public double StopLossPrice { get; }
        public double ExecutionPrice { get; }
        public double ProceedsUsd { get; }
        public double RealizedPnLUsd { get; }

        public StopLossExecutionEvent(
            string companyId,
            string companyName,
            string ticker,
            int sharesSold,
            double stopLossPrice,
            double executionPrice,
            double proceedsUsd,
            double realizedPnLUsd)
        {
            CompanyId = companyId ?? string.Empty;
            CompanyName = companyName ?? string.Empty;
            Ticker = ticker ?? string.Empty;
            SharesSold = sharesSold;
            StopLossPrice = MathUtil.Round2(stopLossPrice);
            ExecutionPrice = MathUtil.Round2(executionPrice);
            ProceedsUsd = MathUtil.Round2(proceedsUsd);
            RealizedPnLUsd = MathUtil.Round2(realizedPnLUsd);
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
                        MathUtil.Round2(h.RemainingCostBasis),
                        h.StopLossPrice);
                }
            }
        }

        public static bool ValidateStopLossPrice(double stopLossPrice, double referencePrice, out string error)
        {
            if (stopLossPrice <= 0.0d)
            {
                error = string.Empty;
                return true;
            }
            double rounded = MathUtil.Round2(stopLossPrice);
            if (rounded < 1.00d)
            {
                error = "Stop Loss must be at least $1.00 (or blank/0 to clear).";
                return false;
            }
            if (rounded >= referencePrice - 1e-6d)
            {
                error = $"Stop Loss must be below ${MathUtil.Round2(referencePrice):F2}.";
                return false;
            }
            error = string.Empty;
            return true;
        }

        public TradeResult TryBuy(
            string companyId,
            int quantity,
            double lockedPrice,
            bool isMarketOpen,
            ref double availableCash,
            IReadOnlyDictionary<string, CompanyRuntimeState> companies = null,
            double? optionalStopLossPrice = null)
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
            if (optionalStopLossPrice.HasValue && optionalStopLossPrice.Value > 0.0d)
            {
                if (!ValidateStopLossPrice(optionalStopLossPrice.Value, lockedPrice, out string slError))
                {
                    return new TradeResult(false, slError, 0.0d, 0);
                }
            }

            double purchaseCost = MathUtil.Round2(quantity * lockedPrice);
            if (purchaseCost > availableCash + 1e-9d)
            {
                return new TradeResult(false, "Insufficient cash.", 0.0d, 0);
            }

            availableCash = MathUtil.Round2(Math.Max(0.0d, availableCash - purchaseCost));

            double newSl = optionalStopLossPrice.HasValue && optionalStopLossPrice.Value > 0.0d
                ? MathUtil.Round2(optionalStopLossPrice.Value)
                : 0.0d;

            if (_holdings.TryGetValue(companyId, out HoldingState existing))
            {
                double newCostBasis = MathUtil.Round2(existing.RemainingCostBasis + purchaseCost);
                int newShares = existing.SharesOwned + quantity;
                double newAvg = MathUtil.Round2(newCostBasis / newShares);
                existing.SharesOwned = newShares;
                existing.RemainingCostBasis = newCostBasis;
                existing.AveragePurchasePrice = newAvg;
                if (optionalStopLossPrice.HasValue && optionalStopLossPrice.Value > 0.0d)
                {
                    existing.StopLossPrice = newSl;
                }
            }
            else
            {
                double avgPrice = MathUtil.Round2(purchaseCost / quantity);
                _holdings[companyId] = new HoldingState(companyId, quantity, avgPrice, purchaseCost, newSl);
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
                // AveragePurchasePrice and StopLossPrice remain UNCHANGED on partial sells.
                existing.SharesOwned = newShares;
                existing.RemainingCostBasis = MathUtil.Round2(existing.AveragePurchasePrice * newShares);
            }

            return new TradeResult(true, string.Empty, saleProceeds, quantity);
        }

        public StopLossResult SetStopLoss(string companyId, double stopLossPrice, double currentPrice)
        {
            if (string.IsNullOrEmpty(companyId) || !_holdings.TryGetValue(companyId, out HoldingState holding))
            {
                return new StopLossResult(false, "No shares owned.", 0.0d);
            }

            if (stopLossPrice <= 0.0d)
            {
                holding.StopLossPrice = 0.0d;
                return new StopLossResult(true, "Stop Loss cleared.", 0.0d);
            }

            if (!ValidateStopLossPrice(stopLossPrice, currentPrice, out string error))
            {
                return new StopLossResult(false, error, holding.StopLossPrice);
            }

            double rounded = MathUtil.Round2(stopLossPrice);
            holding.StopLossPrice = rounded;
            return new StopLossResult(true, $"Stop Loss set at ${rounded:F2}.", rounded);
        }

        public StopLossResult ClearStopLoss(string companyId)
        {
            if (string.IsNullOrEmpty(companyId) || !_holdings.TryGetValue(companyId, out HoldingState holding))
            {
                return new StopLossResult(false, "No shares owned.", 0.0d);
            }
            holding.StopLossPrice = 0.0d;
            return new StopLossResult(true, "Stop Loss cleared.", 0.0d);
        }

        public List<StopLossExecutionEvent> EvaluateStopLosses(
            IReadOnlyDictionary<string, CompanyRuntimeState> companies,
            bool isMarketOpen,
            ref double availableCash)
        {
            var triggered = new List<StopLossExecutionEvent>();
            if (!isMarketOpen || companies == null || _holdings.Count == 0)
            {
                return triggered;
            }

            List<string> toExecute = null;
            foreach (HoldingState h in _holdings.Values)
            {
                if (h.StopLossPrice <= 0.0d || h.SharesOwned <= 0) continue;
                if (!companies.TryGetValue(h.CompanyId, out CompanyRuntimeState state)) continue;
                if (state.CurrentPrice <= h.StopLossPrice + 1e-9d)
                {
                    if (toExecute == null) toExecute = new List<string>();
                    toExecute.Add(h.CompanyId);
                }
            }

            if (toExecute == null) return triggered;

            for (int i = 0; i < toExecute.Count; i++)
            {
                string cid = toExecute[i];
                if (!_holdings.TryGetValue(cid, out HoldingState h)) continue;
                if (!companies.TryGetValue(cid, out CompanyRuntimeState state)) continue;

                int qty = h.SharesOwned;
                double slPrice = h.StopLossPrice;
                double execPrice = MathUtil.EnforcePriceFloor(MathUtil.Round2(state.CurrentPrice));
                double proceeds = MathUtil.Round2(qty * execPrice);
                double realizedPnL = MathUtil.Round2(proceeds - h.RemainingCostBasis);

                availableCash = MathUtil.Round2(availableCash + proceeds);
                _holdings.Remove(cid);

                triggered.Add(new StopLossExecutionEvent(
                    cid,
                    state.Definition.CompanyName,
                    state.Definition.Ticker,
                    qty,
                    slPrice,
                    execPrice,
                    proceeds,
                    realizedPnL));
            }

            return triggered;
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
                    UnrealizedPnLPercent = unrealizedPct,
                    StopLossPrice = h.StopLossPrice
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
