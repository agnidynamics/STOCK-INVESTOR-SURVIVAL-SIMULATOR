using System;
using System.Collections.Generic;
using System.Linq;
using StockSim.Core.Market;
using StockSim.Data;
using UnityEditor;

public static class Report30DayDrift
{
    public static string Run()
    {
        var companyDb = AssetDatabase.LoadAssetAtPath<CompanyDatabase>("Assets/Data Sets/Companies/CompanyDatabase.asset");
        var newsDb = AssetDatabase.LoadAssetAtPath<NewsDatabase>("Assets/Data Sets/News/NewsDatabase.asset");
        var cfg = AssetDatabase.LoadAssetAtPath<MarketBalanceConfig>("Assets/Data Sets/Other/MarketBalanceConfig.asset");

        var session = new MarketSimulationSession(
            cfg.ToCoreSettings(),
            companyDb.ToCoreDefinitions(),
            newsDb.ToCoreMorningEntries(),
            newsDb.ToCoreBreakingEntries(),
            new SeededRandomSource(123456789UL),
            new DateTime(2025, 6, 2),
            startInitialDay: true);

        session.Financials.AvailableCash = 50000.00d;
        var initialPrices = session.PricingEngine.Companies
            .ToDictionary(c => c.Definition.CompanyId, c => c.Definition.InitialSharePrice);

        double globalMinPrice = double.MaxValue;
        double globalMaxPrice = double.MinValue;
        int tradingDays = 0;
        int weekends = 0;
        int morningNews = 1; // Day 1
        int breakingNews = 0;
        double dividendsPaid = 0.0d;
        bool bought = false;

        session.OnMorningNewsPublished += _ => morningNews++;
        session.OnBreakingNewsPublished += _ => breakingNews++;
        session.OnMarketClosed += () => tradingDays++;
        session.OnDividendsPaid += s => dividendsPaid += s.TotalPayoutUsd;

        for (int day = 0; day < 45; day++)
        {
            if (session.Clock.IsWeekday)
            {
                session.SkipToMarketOpen();
                if (!bought)
                {
                    var safe = session.PricingEngine.Companies.First(c => c.Definition.RiskTier == RiskTier.Safe);
                    var steady = session.PricingEngine.Companies.First(c => c.Definition.RiskTier == RiskTier.Steady);
                    var risky = session.PricingEngine.Companies.First(c => c.Definition.RiskTier == RiskTier.Risky);
                    session.BuyShares(safe.Definition.CompanyId, 20);
                    session.BuyShares(steady.Definition.CompanyId, 10);
                    session.BuyShares(risky.Definition.CompanyId, 10);
                    bought = true;
                }
                while (session.Clock.IsMarketOpen)
                {
                    session.AdvanceRealTime(1.0d);
                    foreach (var c in session.PricingEngine.Companies)
                    {
                        if (c.CurrentPrice < globalMinPrice) globalMinPrice = c.CurrentPrice;
                        if (c.CurrentPrice > globalMaxPrice) globalMaxPrice = c.CurrentPrice;
                    }
                }
            }
            else
            {
                weekends++;
            }
            session.PassTimeWithFamily();
        }

        double minDrift = double.MaxValue;
        double maxDrift = double.MinValue;
        string minTicker = "", maxTicker = "";
        var tierDrifts = new Dictionary<RiskTier, List<double>>
        {
            [RiskTier.Safe] = new List<double>(),
            [RiskTier.Steady] = new List<double>(),
            [RiskTier.Risky] = new List<double>()
        };

        foreach (var c in session.PricingEngine.Companies)
        {
            double start = initialPrices[c.Definition.CompanyId];
            double drift = ((c.CurrentPrice - start) / start) * 100.0d;
            tierDrifts[c.Definition.RiskTier].Add(drift);
            if (drift < minDrift) { minDrift = drift; minTicker = $"{c.Definition.Ticker} ({c.Definition.RiskTier})"; }
            if (drift > maxDrift) { maxDrift = drift; maxTicker = $"{c.Definition.Ticker} ({c.Definition.RiskTier})"; }
        }

        return
            $"CalendarDays=45 | TradingDays={tradingDays} | Weekends={weekends} | " +
            $"MorningNews={morningNews} | BreakingNews={breakingNews} | " +
            $"Month2Day1Dividends=${dividendsPaid:F2} | " +
            $"MinPrice=${globalMinPrice:F2} | MaxPrice=${globalMaxPrice:F2} | " +
            $"OverallDrift=[{minDrift:+0.00;-0.00}% {minTicker} .. {maxDrift:+0.00;-0.00}% {maxTicker}] | " +
            $"Safe=[{tierDrifts[RiskTier.Safe].Min():+0.00;-0.00}% .. {tierDrifts[RiskTier.Safe].Max():+0.00;-0.00}%] | " +
            $"Steady=[{tierDrifts[RiskTier.Steady].Min():+0.00;-0.00}% .. {tierDrifts[RiskTier.Steady].Max():+0.00;-0.00}%] | " +
            $"Risky=[{tierDrifts[RiskTier.Risky].Min():+0.00;-0.00}% .. {tierDrifts[RiskTier.Risky].Max():+0.00;-0.00}%]";
    }
}
