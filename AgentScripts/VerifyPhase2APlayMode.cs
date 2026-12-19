using System.Linq;
using StockSim.Core.Market;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class VerifyPhase2APlayMode
{
    public static string Step1_CheckPreMarketAndFilters()
    {
        var session = Object.FindAnyObjectByType<MarketSessionController>();
        var monitor = Object.FindAnyObjectByType<InvestorProMonitorController>();
        if (session == null || monitor == null) return "ERROR: Missing session or monitor controller.";

        string startStatus = session.CurrentMarketStatus.ToString();
        string startTime = session.GetFormattedTime();
        bool skipBefore = session.Session.Clock.CanSkipToMarketOpen;

        // Capture initial price snapshot
        double firstInitPrice = session.Session.PricingEngine.Companies[0].Definition.InitialSharePrice;

        // Click Skip to 10:00 AM
        bool skipped = session.SkipToMarketOpen();
        string openStatus = session.CurrentMarketStatus.ToString();
        string openTime = session.GetFormattedTime();
        bool skipAfter = session.Session.Clock.CanSkipToMarketOpen;

        // Advance 20 real seconds so live ticks move prices visibly
        for (int i = 0; i < 40; i++)
        {
            session.Session.AdvanceRealTime(0.5d);
        }
        double livePriceAfter = session.Session.PricingEngine.Companies[0].CurrentPrice;
        int movedCount = session.Session.PricingEngine.Companies.Count(
            c => System.Math.Abs(c.CurrentPrice - c.PreviousClose) > 0.001d);

        // Sector filter test
        monitor.CompaniesTab.SetSectorFilter(MarketSector.Technology);
        int techCount = monitor.CompaniesTab.VisibleRowCount;

        // Search test
        monitor.CompaniesTab.SetSectorFilter(null);
        monitor.CompaniesTab.SetSearchQuery("AETH");
        int searchCount = monitor.CompaniesTab.VisibleRowCount;

        // Clear search
        monitor.CompaniesTab.SetSearchQuery(string.Empty);
        int allCount = monitor.CompaniesTab.VisibleRowCount;

        // Verify Trade handoff to Tab 2 placeholder
        session.SelectCompany("TECH_001");
        monitor.SwitchToTab(InvestorProTab.Trading);
        var selTxtObj = GameObject.Find("SelectedCompanyText");
        string handoffText = selTxtObj != null ? selTxtObj.GetComponent<TMP_Text>().text : "NOT_FOUND";

        // Return to Tab 1 (Companies) for Screenshot 1
        monitor.SwitchToTab(InvestorProTab.Companies);
        Canvas.ForceUpdateCanvases();

        return
            $"Start={startStatus}@{startTime} (canSkip={skipBefore}) | " +
            $"Skipped={skipped} -> {openStatus}@{openTime} (canSkip={skipAfter}) | " +
            $"After20s: time={session.GetFormattedTime()}, moved={movedCount}/50, TECH_001={firstInitPrice:F2}->{livePriceAfter:F2} | " +
            $"Filters: Tech={techCount}, Search(AETH)={searchCount}, All={allCount} | " +
            $"Tab2Handoff=[{handoffText.Replace("\n", " / ")}]";
    }

    public static string Step2_TriggerBreakingNews()
    {
        var session = Object.FindAnyObjectByType<MarketSessionController>();
        var monitor = Object.FindAnyObjectByType<InvestorProMonitorController>();
        if (session == null || monitor == null) return "ERROR: Missing session or monitor controller.";

        monitor.SwitchToTab(InvestorProTab.Companies);
        session.SetSpeed(4);

        int steps = 0;
        while (session.CurrentBreakingNews == null && session.Session.Clock.IsMarketOpen && steps++ < 500)
        {
            session.Session.AdvanceRealTime(0.25d);
        }

        // Return speed to 1x so screenshot doesn't rush past close
        session.SetSpeed(1);
        Canvas.ForceUpdateCanvases();

        bool toastActive = monitor.BreakingToast != null && monitor.BreakingToast.gameObject.activeInHierarchy;
        string headline = session.CurrentBreakingNews?.Entry?.Headline ?? "NONE";
        string trigTime = session.CurrentBreakingNewsTriggerSeconds >= 0
            ? MarketSessionController.FormatInGameTime(session.CurrentBreakingNewsTriggerSeconds)
            : "N/A";

        return $"BreakingFired={session.CurrentBreakingNews != null} | Time={trigTime} | ClockNow={session.GetFormattedTime()} | ToastActive={toastActive} | Headline={headline}";
    }

    public static string Step3_ClickViewInTodaysNews()
    {
        var session = Object.FindAnyObjectByType<MarketSessionController>();
        var monitor = Object.FindAnyObjectByType<InvestorProMonitorController>();
        if (session == null || monitor == null) return "ERROR: Missing session or monitor controller.";

        var viewBtnObj = GameObject.Find("ViewNewsBtn");
        if (viewBtnObj != null)
        {
            viewBtnObj.GetComponent<Button>().onClick.Invoke();
        }
        else
        {
            monitor.SwitchToTab(InvestorProTab.TodaysNews);
        }

        Canvas.ForceUpdateCanvases();

        bool toastActive = monitor.BreakingToast != null && monitor.BreakingToast.gameObject.activeInHierarchy;
        bool morningHas = session.CurrentMorningNews?.Entry != null;
        bool breakingHas = session.CurrentBreakingNews?.Entry != null;

        return $"ActiveTab={monitor.ActiveTab} | ToastActive={toastActive} | Morning={morningHas} | Breaking={breakingHas}";
    }
}
