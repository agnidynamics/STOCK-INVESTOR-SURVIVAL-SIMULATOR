using System;
using System.Collections.Generic;
using System.Linq;
using StockSim.Core.Market;
using StockSim.Core.Portfolio;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using UnityEngine;

public static class VerifyPhase2BPlayMode
{
    public static string Step1_VerifySortGuardsAndAdvanceMidDay()
    {
        var session = UnityEngine.Object.FindAnyObjectByType<MarketSessionController>();
        var monitor = UnityEngine.Object.FindAnyObjectByType<InvestorProMonitorController>();
        if (session == null || monitor == null) return "ERROR: Missing controllers.";

        // 1. Verify Market Cap descending sort on Tab 1
        IReadOnlyList<string> ids = monitor.CompaniesTab.GetVisibleCompanyIds();
        if (ids.Count != 50) return $"ERROR: Expected 50 rows, got {ids.Count}";

        double prevCap = double.MaxValue;
        for (int i = 0; i < ids.Count; i++)
        {
            double cap = session.Session.PricingEngine.GetCompany(ids[i]).Definition.MarketCapitalizationUsd;
            if (cap > prevCap + 1e-6) return $"ERROR: Sort order violated at index {i} ({ids[i]})";
            prevCap = cap;
        }
        var firstDef = session.Session.PricingEngine.GetCompany(ids[0]).Definition;
        var lastDef = session.Session.PricingEngine.GetCompany(ids[49]).Definition;
        var firstRow = monitor.CompaniesTab.GetRowByCompanyId(ids[0]);
        bool bothBtnsExist = firstRow != null && firstRow.InfoButton != null && firstRow.TradeButton != null;

        // 2. Verify Pre-Market guard blocks Buy/Sell at 6:00 AM
        monitor.SwitchToTab(InvestorProTab.Trading);
        bool buyPre = monitor.TradingTab.BuyButton.interactable;
        bool sellPre = monitor.TradingTab.SellButton.interactable;

        // 3. Skip to 10:00 AM & advance to ~1:25 PM so 4 hourly points (10, 11, 12, 1) + live segment plot
        session.SkipToMarketOpen();
        bool buyOpen = monitor.TradingTab.BuyButton.interactable;

        int guard = 0;
        while (session.Session.Clock.InGameSeconds < 48300.0d && session.Session.Clock.IsMarketOpen && guard++ < 1000)
        {
            session.Session.AdvanceRealTime(0.5d);
        }

        // Return to Tab 1 ready for Screenshot 1
        monitor.SwitchToTab(InvestorProTab.Companies);
        Canvas.ForceUpdateCanvases();

        return
            $"SortOK=True | First={firstDef.CompanyId}({InvestorProTheme.FormatMarketCap(firstDef.MarketCapitalizationUsd)}) | " +
            $"Last={lastDef.CompanyId}({InvestorProTheme.FormatMarketCap(lastDef.MarketCapitalizationUsd)}) | " +
            $"InfoAndTradeBtns={bothBtnsExist} | PreMarket(Buy={buyPre},Sell={sellPre}) | Open(Buy={buyOpen}) | " +
            $"ClockNow={session.GetFormattedTime()} | HourlyPts={session.Session.PricingEngine.GetCompany(ids[0]).TodayHourlyPoints.Count}";
    }

    public static string Step2_OpenCompanyInfoAndCheckNonPausing()
    {
        var session = UnityEngine.Object.FindAnyObjectByType<MarketSessionController>();
        var monitor = UnityEngine.Object.FindAnyObjectByType<InvestorProMonitorController>();
        if (session == null || monitor == null) return "ERROR: Missing controllers.";

        // Open via Tab 1 row Info button
        var firstRow = monitor.CompaniesTab.GetRowByCompanyId("TECH_001");
        firstRow.InfoButton.onClick.Invoke();
        bool openedFromTab1 = monitor.CompanyInfoModal.IsOpen;
        int lifetimePts = monitor.CompanyInfoModal.LifetimeGraph != null ? monitor.CompanyInfoModal.LifetimeGraph.PlottedPointCount : 0;

        // Verify GameClock keeps ticking (non-pausing) while modal is open
        double secBefore = session.Session.Clock.InGameSeconds;
        bool pausedBefore = session.Session.Clock.IsPaused;
        session.Session.AdvanceRealTime(2.0d);
        double secAfter = session.Session.Clock.InGameSeconds;

        Canvas.ForceUpdateCanvases();
        return $"OpenedFromTab1={openedFromTab1} | Paused={pausedBefore} | ClockAdvanced={secAfter > secBefore} ({secBefore:F0}->{secAfter:F0}) | LifetimePts={lifetimePts}";
    }

    public static string Step3_VerifyTab2InfoAndGraphColors()
    {
        var session = UnityEngine.Object.FindAnyObjectByType<MarketSessionController>();
        var monitor = UnityEngine.Object.FindAnyObjectByType<InvestorProMonitorController>();
        if (session == null || monitor == null) return "ERROR: Missing controllers.";

        // Close modal and verify opening from Tab 2 Company Info button also works
        monitor.CompanyInfoModal.Close();
        monitor.DismissBreakingToast(); // keep Buy/Sell action bar unobscured for Tab 2 screenshot
        monitor.SwitchToTab(InvestorProTab.Trading);

        monitor.TradingTab.CompanyInfoButton.onClick.Invoke();
        bool openedFromTab2 = monitor.CompanyInfoModal.IsOpen;
        monitor.CompanyInfoModal.Close();

        // Check Green and Red graph color switching across live companies
        CompanyRuntimeState greenCo = session.Session.PricingEngine.Companies
            .FirstOrDefault(c => c.CurrentPrice > c.OpenPrice && c.TodayHourlyPoints.Count >= 3);
        CompanyRuntimeState redCo = session.Session.PricingEngine.Companies
            .FirstOrDefault(c => c.CurrentPrice < c.OpenPrice && c.TodayHourlyPoints.Count >= 3);

        bool greenOk = false, redOk = false;
        if (greenCo != null)
        {
            session.SelectCompany(greenCo.Definition.CompanyId);
            greenOk = monitor.TradingTab.IntradayGraph.CurrentLineColor == InvestorProTheme.PositiveGreen;
        }
        if (redCo != null)
        {
            session.SelectCompany(redCo.Definition.CompanyId);
            redOk = monitor.TradingTab.IntradayGraph.CurrentLineColor == InvestorProTheme.NegativeRed;
        }

        // Leave TECH_001 selected (or a crisp green curve) for Screenshot 3
        CompanyRuntimeState displayCo = greenCo ?? session.Session.PricingEngine.GetCompany("TECH_001");
        session.SelectCompany(displayCo.Definition.CompanyId);
        int plotted = monitor.TradingTab.IntradayGraph.PlottedPointCount;
        Canvas.ForceUpdateCanvases();

        return
            $"OpenedFromTab2={openedFromTab2} | GreenCheck={greenOk}({greenCo?.Definition.Ticker}) | " +
            $"RedCheck={redOk}({redCo?.Definition.Ticker}) | Display={displayCo.Definition.Ticker} | PlottedPts={plotted} | " +
            $"Color={(monitor.TradingTab.IntradayGraph.CurrentLineColor == InvestorProTheme.PositiveGreen ? "Green" : "Red")}";
    }

    public static string Step4_OpenPriceLockedBuyModal()
    {
        var session = UnityEngine.Object.FindAnyObjectByType<MarketSessionController>();
        var monitor = UnityEngine.Object.FindAnyObjectByType<InvestorProMonitorController>();
        if (session == null || monitor == null) return "ERROR: Missing controllers.";

        // Give comfortable test cash so we can buy 2 companies + second tranche
        session.Session.Financials.AvailableCash = 10000.00d;
        session.SelectCompany("TECH_001");
        monitor.SwitchToTab(InvestorProTab.Trading);

        monitor.TradingTab.BuyButton.onClick.Invoke();
        double lockedAtOpen = monitor.TradeModal.LockedPrice;
        monitor.TradeModal.SetQuantity(5);

        // Advance 6 ticks so live market moves while modal stays locked
        session.Session.AdvanceRealTime(6.0d);
        double liveAfter = session.Session.PricingEngine.GetCompany("TECH_001").CurrentPrice;
        double lockedAfter = monitor.TradeModal.LockedPrice;

        Canvas.ForceUpdateCanvases();
        return $"ModalOpen={monitor.TradeModal.IsOpen} | LockedOpen={lockedAtOpen:F2} | LockedAfter6s={lockedAfter:F2} | LiveAfter6s={liveAfter:F2} | StillLocked={Math.Abs(lockedAtOpen - lockedAfter) < 1e-9} | Qty={monitor.TradeModal.CurrentQuantity}";
    }

    public static string Step5_ExecuteTradesAndVerifyPortfolio()
    {
        var session = UnityEngine.Object.FindAnyObjectByType<MarketSessionController>();
        var monitor = UnityEngine.Object.FindAnyObjectByType<InvestorProMonitorController>();
        if (session == null || monitor == null) return "ERROR: Missing controllers.";

        // 1. Confirm 5 shares of TECH_001 at locked price
        double px1 = monitor.TradeModal.LockedPrice;
        TradeResult buy1 = monitor.TradeModal.ConfirmOrder();
        double expectedBasis = MathUtil.Round2(5 * px1);

        // 2. Advance a few ticks, buy 3 more shares of TECH_001 at new locked price
        session.Session.AdvanceRealTime(5.0d);
        monitor.OpenBuyModal("TECH_001");
        double px2 = monitor.TradeModal.LockedPrice;
        monitor.TradeModal.SetQuantity(3);
        TradeResult buy2 = monitor.TradeModal.ConfirmOrder();
        expectedBasis = MathUtil.Round2(expectedBasis + MathUtil.Round2(3 * px2));
        double expectedAvg = MathUtil.Round2(expectedBasis / 8);

        // 3. Partial sell 2 shares of TECH_001 (avg cost MUST stay unchanged!)
        session.Session.AdvanceRealTime(4.0d);
        monitor.OpenSellModal("TECH_001");
        double sellPx = monitor.TradeModal.LockedPrice;
        monitor.TradeModal.SetQuantity(2);
        TradeResult sell1 = monitor.TradeModal.ConfirmOrder();
        HoldingState techHolding = session.Session.Portfolio.GetHolding("TECH_001");
        bool avgUnchanged = techHolding != null && Math.Abs(techHolding.AveragePurchasePrice - expectedAvg) < 1e-9;

        // 4. Buy 4 shares of a second company (FIN_001 or TECH_002)
        session.SelectCompany("TECH_002");
        monitor.OpenBuyModal("TECH_002");
        monitor.TradeModal.SetQuantity(4);
        TradeResult buyOther = monitor.TradeModal.ConfirmOrder();

        double expectedCash = MathUtil.Round2(10000.00d - buy1.TotalAmountUsd - buy2.TotalAmountUsd + sell1.TotalAmountUsd - buyOther.TotalAmountUsd);
        double actualCash = session.Session.Financials.AvailableCash;
        bool cashExact = Math.Abs(expectedCash - actualCash) < 1e-9;

        monitor.SwitchToTab(InvestorProTab.Portfolio);
        Canvas.ForceUpdateCanvases();

        return
            $"Buy1={buy1.Success}(5@{px1:F2}) | Buy2={buy2.Success}(3@{px2:F2}) | Sell1={sell1.Success}(2@{sellPx:F2}) | Buy2ndCo={buyOther.Success} | " +
            $"AvgUnchanged={avgUnchanged}(avg={techHolding?.AveragePurchasePrice:F2},exp={expectedAvg:F2}) | " +
            $"CashExact={cashExact}({actualCash:F2}) | HoldingsRows={monitor.PortfolioTab.HoldingRowCount} | EstDiv=${session.GetEstimatedMonthlyDividends():F2}/mo";
    }
}
