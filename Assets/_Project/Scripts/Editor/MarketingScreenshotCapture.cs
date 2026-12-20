using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SISS.UI.HUD;
using StockSim.Core.Clock;
using StockSim.Core.Market;
using StockSim.Core.Portfolio;
using StockSim.Runtime.Household;
using StockSim.Runtime.Player;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation;
using StockSim.Runtime.Workstation.Cursor;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Editor
{
    /// <summary>
    /// Editor-only staging helper to capture 10 clean 1920x1080 marketing screenshots
    /// into top-level MarketingScreenshots/ during Play Mode in SampleScene.unity.
    /// Contains zero static mutable fields to stay completely warning-free in Unity 6000.7.
    /// </summary>
    public static class MarketingScreenshotCapture
    {
        private const string OutputDir = "MarketingScreenshots";

        [MenuItem("StockSim/Marketing/Capture 10 Marketing Screenshots (Play Mode)")]
        public static async void CaptureAllFromMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[MarketingScreenshotCapture] Enter Play Mode in SampleScene.unity before running capture.");
                return;
            }

            Directory.CreateDirectory(OutputDir);
            Debug.Log("[MarketingScreenshotCapture] Starting 10-shot capture into " + Path.GetFullPath(OutputDir));

            await PrepareSessionAndStage09BreakingNews();
            await CapturePngAsync("09_BreakingNews_Toast.png");

            await AdvanceToMidDayAndStage02CompaniesFull();
            await CapturePngAsync("02_Companies_MarketCap_Full.png");

            await Stage03CompaniesSectorFilter();
            await CapturePngAsync("03_Companies_Sector_Filter.png");

            await Stage04TradingGreenRally();
            await CapturePngAsync("04_Trading_Green_Rally.png");

            await Stage05TradingRedDip();
            await CapturePngAsync("05_Trading_Red_Dip.png");

            await Stage06BuyPriceLockModal();
            await CapturePngAsync("06_Buy_PriceLock_Modal.png");

            await Stage07CompanyInfoLifetimeChart();
            await CapturePngAsync("07_CompanyInfo_LifetimeChart.png");

            await Stage08PortfolioPopulated();
            await CapturePngAsync("08_Portfolio_Populated.png");

            await Stage10TodaysNewsFeed();
            await CapturePngAsync("10_TodaysNews_Feed.png");

            await Stage01WorkstationDeskHud();
            await CapturePngAsync("01_Workstation_Desk_HUD.png");

            Debug.Log("[MarketingScreenshotCapture] All 10 marketing screenshots captured.");
        }

        public static async Task<string> PrepareSessionAndStage09BreakingNews()
        {
            Directory.CreateDirectory(OutputDir);
            var ctx = ResolveContext();

            // Advance at least 4 weekdays so DailyClosingHistory has a rich multi-day Lifetime chart,
            // and stop on a weekday that has a scheduled Breaking News event.
            int weekdaysCompleted = 0;
            int safety = 0;
            while (safety++ < 25)
            {
                bool wasWeekday = ctx.Session.Session.Clock.IsWeekday;
                ctx.Session.SleepToNextMorning();
                if (wasWeekday) weekdaysCompleted++;

                bool isWeekday = ctx.Session.Session.Clock.IsWeekday;
                bool hasBreaking = ctx.Session.Session.NewsScheduler.HasScheduledBreakingToday;
                if (weekdaysCompleted >= 4 && isWeekday && hasBreaking)
                {
                    break;
                }
            }

            // Reset cash, loan, and moods cleanly to authentic starting survival figures for the showcase day.
            ctx.Session.Session.Financials.AvailableCash = 5000.00d;
            ctx.Session.Session.Financials.OutstandingLoan = 10000.00d;
            ctx.Session.Session.Financials.OverdueBillAmount = 0.0d;
            ctx.Session.Session.Financials.OverdueEmiAmount = 0.0d;
            ctx.Session.Session.Financials.MissedBillCount = 0;
            ctx.Session.Session.Financials.MissedEmiCount = 0;
            ctx.Session.Session.FamilyMood.Father = 75;
            ctx.Session.Session.FamilyMood.Wife = 75;
            ctx.Session.Session.FamilyMood.Daughter = 75;
            ctx.Session.Session.Portfolio.ReplaceHoldings(new List<HoldingState>());

            // Open trading day at 10:00 AM
            ctx.Session.SkipToMarketOpen();
            ctx.Session.Session.Clock.SetPaused(false);
            ctx.Session.Session.Clock.SetSpeedMultiplier(4.0d);

            // Pick 5 diverse holdings (mix of Safe dividend + Steady/Risky, winners + losers).
            List<CompanyRuntimeState> allCompanies = ctx.Session.Session.PricingEngine.Companies.ToList();
            var pickedIds = new List<string>();

            CompanyRuntimeState bestRally = allCompanies
                .Where(c => c.OpenPrice >= 40.0d && c.OpenPrice <= 350.0d && c.TargetPrice > c.OpenPrice)
                .OrderByDescending(c => (c.TargetPrice - c.OpenPrice) / c.OpenPrice)
                .FirstOrDefault() ?? allCompanies.First(c => c.Definition.CompanyId == "TECH_001");

            CompanyRuntimeState worstDip = allCompanies
                .Where(c => c.Definition.CompanyId != bestRally.Definition.CompanyId && c.TargetPrice < c.OpenPrice && c.OpenPrice >= 30.0d && c.OpenPrice <= 350.0d)
                .OrderBy(c => (c.TargetPrice - c.OpenPrice) / c.OpenPrice)
                .FirstOrDefault() ?? allCompanies.First(c => c.Definition.CompanyId != bestRally.Definition.CompanyId);

            CompanyRuntimeState safeDiv1 = allCompanies
                .Where(c => c.Definition.RiskTier == RiskTier.Safe && c.Definition.MonthlyDividendPerShare > 0.0d
                    && c.Definition.CompanyId != bestRally.Definition.CompanyId && c.Definition.CompanyId != worstDip.Definition.CompanyId
                    && c.OpenPrice <= 260.0d)
                .OrderByDescending(c => c.Definition.MarketCapitalizationUsd)
                .FirstOrDefault();

            CompanyRuntimeState safeDiv2 = allCompanies
                .Where(c => c.Definition.RiskTier == RiskTier.Safe && c.Definition.MonthlyDividendPerShare > 0.0d
                    && c.Definition.CompanyId != bestRally.Definition.CompanyId && c.Definition.CompanyId != worstDip.Definition.CompanyId
                    && (safeDiv1 == null || c.Definition.CompanyId != safeDiv1.Definition.CompanyId)
                    && c.OpenPrice <= 220.0d)
                .OrderByDescending(c => c.Definition.MarketCapitalizationUsd)
                .FirstOrDefault();

            CompanyRuntimeState riskyPick = allCompanies
                .Where(c => c.Definition.RiskTier == RiskTier.Risky
                    && c.Definition.CompanyId != bestRally.Definition.CompanyId && c.Definition.CompanyId != worstDip.Definition.CompanyId
                    && c.OpenPrice >= 15.0d && c.OpenPrice <= 150.0d)
                .OrderByDescending(c => (c.TargetPrice - c.OpenPrice) / c.OpenPrice)
                .FirstOrDefault();

            TryBuyShowcase(ctx.Session, bestRally, 3, pickedIds);
            TryBuyShowcase(ctx.Session, worstDip, 3, pickedIds);
            if (safeDiv1 != null) TryBuyShowcase(ctx.Session, safeDiv1, 2, pickedIds);
            if (safeDiv2 != null) TryBuyShowcase(ctx.Session, safeDiv2, 2, pickedIds);
            if (riskyPick != null) TryBuyShowcase(ctx.Session, riskyPick, 4, pickedIds);

            // Advance until Breaking News fires AND clock is at least 11:15 AM so curve behind toast is rich.
            int stepGuard = 0;
            while (stepGuard++ < 500 && ctx.Session.Session.Clock.InGameSeconds < GameClock.MarketCloseSeconds - 3600.0d)
            {
                ctx.Session.Session.AdvanceRealTime(0.5d);
                bool hasBreaking = ctx.Session.CurrentBreakingNews != null;
                if (hasBreaking && ctx.Session.Session.Clock.InGameSeconds >= 40500.0d) // >= 11:15 AM
                {
                    break;
                }
            }

            // Pause clock right after breaking news fires for clean deterministic captures.
            ctx.Session.Session.Clock.SetPaused(true);

            // Move player near desk & enter Trading Mode cleanly.
            MovePlayerNearDesk(ctx.Fps, ctx.Computer);
            if (!ctx.Coordinator.IsInTradingMode)
            {
                ctx.Computer.ExecuteOption("trading_mode", ctx.Coordinator);
                await WaitSeconds(0.65f);
            }

            // Ensure Trading tab shows a lively green curve with Breaking News toast visible on top.
            string rallyId = FindBestOwnedRallyId(ctx.Session) ?? FindBestRallyId(ctx.Session);
            ctx.Session.SelectCompany(rallyId);
            ctx.Monitor.SwitchToTab(InvestorProTab.Trading);
            ctx.Monitor.TradingTab.RefreshAll();

            if (ctx.Session.CurrentBreakingNews != null && ctx.Monitor.BreakingToast != null)
            {
                ctx.Monitor.BreakingToast.Show(ctx.Session.CurrentBreakingNews, ctx.Session.CurrentBreakingNewsTriggerSeconds);
            }

            RefreshHeaderAndFooter(ctx);
            ctx.HudSync.SyncAll();
            await WaitFrames(3);

            if (ctx.Monitor.BreakingToast != null && ctx.Monitor.BreakingToast.gameObject.activeSelf)
            {
                Button viewBtn = FindChild<Button>(ctx.Monitor.BreakingToast.transform, "ViewNewsBtn");
                if (viewBtn != null) ctx.Cursor.MoveCursorToTarget(viewBtn.GetComponent<RectTransform>());
            }
            await WaitSeconds(0.15f);

            return $"Day={ctx.Session.ClockDaySummary()} Time={ctx.Session.GetFormattedTime()} Holdings={ctx.Session.Session.Portfolio.Holdings.Count} Cash=${ctx.Session.Session.Financials.AvailableCash:N2} Breaking={ctx.Session.CurrentBreakingNews != null} ToastActive={ctx.Monitor.BreakingToast.gameObject.activeSelf} Rally={rallyId}";
        }

        public static async Task<string> AdvanceToMidDayAndStage02CompaniesFull()
        {
            var ctx = ResolveContext();
            ctx.Monitor.DismissBreakingToast();

            ctx.Session.Session.Clock.SetPaused(false);
            ctx.Session.Session.Clock.SetSpeedMultiplier(4.0d);

            // Advance to ~2:00 PM (50400s) for rich multi-hour curves (~210 live points per company).
            int guard = 0;
            while (ctx.Session.Session.Clock.InGameSeconds < 50400.0d && guard++ < 500)
            {
                ctx.Session.Session.AdvanceRealTime(0.5d);
            }

            ctx.Session.Session.Clock.SetPaused(true);
            ctx.Monitor.DismissBreakingToast();
            ctx.Monitor.SwitchToTab(InvestorProTab.Companies);
            ctx.Monitor.CompaniesTab.SetSectorFilter(null);
            ctx.Monitor.CompaniesTab.SetSearchQuery(string.Empty);
            ctx.Monitor.CompaniesTab.RefreshLivePrices();
            RefreshHeaderAndFooter(ctx);

            ScrollRect scroll = FindChild<ScrollRect>(ctx.Monitor.CompaniesTab.transform, "CompaniesScrollView");
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;

            await WaitFrames(3);

            CompanyRowView row0 = ctx.Monitor.CompaniesTab.GetRowByCompanyId("TECH_001");
            if (row0 != null)
            {
                Button tradeBtn = FindChild<Button>(row0.transform, "TradeBtn");
                if (tradeBtn != null) ctx.Cursor.MoveCursorToTarget(tradeBtn.GetComponent<RectTransform>());
            }

            ctx.HudSync.SyncAll();
            await WaitSeconds(0.18f);
            return $"Time={ctx.Session.GetFormattedTime()} VisibleRows={ctx.Monitor.CompaniesTab.VisibleRowCount} Points={ctx.Session.Session.PricingEngine.GetCompany("TECH_001").TodayIntradayPoints.Count}";
        }

        public static async Task<string> Stage03CompaniesSectorFilter()
        {
            var ctx = ResolveContext();
            ctx.Monitor.DismissBreakingToast();
            ctx.Monitor.SwitchToTab(InvestorProTab.Companies);
            ctx.Monitor.CompaniesTab.SetSectorFilter(MarketSector.Technology);
            ctx.Monitor.CompaniesTab.SetSearchQuery(string.Empty);
            ctx.Monitor.CompaniesTab.RefreshLivePrices();
            await WaitFrames(3);

            Button techChip = FindChild<Button>(ctx.Monitor.CompaniesTab.transform, "Chip_Technology");
            if (techChip != null) ctx.Cursor.MoveCursorToTarget(techChip.GetComponent<RectTransform>());
            await WaitSeconds(0.18f);
            return $"Sector=Technology VisibleRows={ctx.Monitor.CompaniesTab.VisibleRowCount}";
        }

        public static async Task<string> Stage04TradingGreenRally()
        {
            var ctx = ResolveContext();
            ctx.Monitor.DismissBreakingToast();
            ctx.Monitor.CompaniesTab.SetSectorFilter(null);

            string rallyId = FindBestOwnedRallyId(ctx.Session) ?? FindBestRallyId(ctx.Session);
            ctx.Session.SelectCompany(rallyId);
            ctx.Monitor.SwitchToTab(InvestorProTab.Trading);
            ctx.Monitor.TradingTab.RefreshAll();
            await WaitFrames(3);

            Button buyBtn = FindChild<Button>(ctx.Monitor.TradingTab.transform, "BuySharesBtn");
            if (buyBtn != null) ctx.Cursor.MoveCursorToTarget(buyBtn.GetComponent<RectTransform>());
            await WaitSeconds(0.18f);

            CompanyRuntimeState st = ctx.Session.Session.PricingEngine.GetCompany(rallyId);
            return $"Rally={rallyId} Open=${st.OpenPrice:F2} Curr=${st.CurrentPrice:F2} Pts={ctx.Monitor.TradingTab.IntradayGraph.PlottedPointCount}";
        }

        public static async Task<string> Stage05TradingRedDip()
        {
            var ctx = ResolveContext();
            ctx.Monitor.DismissBreakingToast();

            string dipId = FindWorstDipId(ctx.Session);
            ctx.Session.SelectCompany(dipId);
            ctx.Monitor.SwitchToTab(InvestorProTab.Trading);
            ctx.Monitor.TradingTab.RefreshAll();
            await WaitFrames(3);

            // Park cursor neatly away from graph & buttons
            ctx.Cursor.SetCanvasPosition(new Vector2(1820f, 70f));
            await WaitSeconds(0.15f);

            CompanyRuntimeState st = ctx.Session.Session.PricingEngine.GetCompany(dipId);
            return $"Dip={dipId} Open=${st.OpenPrice:F2} Curr=${st.CurrentPrice:F2} Pts={ctx.Monitor.TradingTab.IntradayGraph.PlottedPointCount}";
        }

        public static async Task<string> Stage06BuyPriceLockModal()
        {
            var ctx = ResolveContext();
            ctx.Monitor.DismissBreakingToast();

            double cash = ctx.Session.Session.Financials.AvailableCash;
            CompanyRuntimeState buyTarget = ctx.Session.Session.PricingEngine.Companies
                .Where(c => c.CurrentPrice * 10.0d <= cash - 100.0d && c.CurrentPrice >= 35.0d && c.CurrentPrice <= 180.0d)
                .OrderByDescending(c => c.CurrentPrice)
                .FirstOrDefault()
                ?? ctx.Session.Session.PricingEngine.Companies
                    .Where(c => c.CurrentPrice * 10.0d <= cash)
                    .OrderByDescending(c => c.CurrentPrice)
                    .First();

            ctx.Session.SelectCompany(buyTarget.Definition.CompanyId);
            ctx.Monitor.SwitchToTab(InvestorProTab.Trading);
            ctx.Monitor.TradingTab.RefreshAll();
            ctx.Monitor.OpenBuyModal(buyTarget.Definition.CompanyId);
            ctx.Monitor.TradeModal.SetQuantity(10);
            await WaitFrames(3);

            if (ctx.Monitor.TradeModal.ConfirmButton != null)
            {
                ctx.Cursor.MoveCursorToTarget(ctx.Monitor.TradeModal.ConfirmButton.GetComponent<RectTransform>());
            }
            await WaitSeconds(0.18f);
            return $"BuyModal={buyTarget.Definition.CompanyId} Locked=${ctx.Monitor.TradeModal.LockedPrice:F2} Qty=10 Cash=${cash:N2}";
        }

        public static async Task<string> Stage07CompanyInfoLifetimeChart()
        {
            var ctx = ResolveContext();
            ctx.Monitor.TradeModal?.Close();
            ctx.Monitor.DismissBreakingToast();

            CompanyRuntimeState safeInfo = ctx.Session.Session.PricingEngine.GetCompany("TECH_001")
                ?? ctx.Session.Session.PricingEngine.Companies.First(c => c.Definition.RiskTier == RiskTier.Safe);

            ctx.Monitor.OpenCompanyInfo(safeInfo.Definition.CompanyId);
            await WaitFrames(3);

            Button closeBtn = ctx.Monitor.CompanyInfoModal.CloseButton;
            if (closeBtn != null) ctx.Cursor.MoveCursorToTarget(closeBtn.GetComponent<RectTransform>());
            await WaitSeconds(0.18f);
            return $"InfoModal={safeInfo.Definition.CompanyId} HistoryDays={safeInfo.DailyClosingHistory.Count} PlottedPts={ctx.Monitor.CompanyInfoModal.LifetimeGraph.PlottedPointCount}";
        }

        public static async Task<string> Stage08PortfolioPopulated()
        {
            var ctx = ResolveContext();
            ctx.Monitor.CompanyInfoModal?.Close();
            ctx.Monitor.TradeModal?.Close();
            ctx.Monitor.DismissBreakingToast();

            ctx.Monitor.SwitchToTab(InvestorProTab.Portfolio);
            ctx.Monitor.PortfolioTab.RefreshAll();
            await WaitFrames(3);

            // Park cursor neatly near bottom-right away from data
            ctx.Cursor.SetCanvasPosition(new Vector2(1800f, 120f));
            await WaitSeconds(0.15f);
            return $"Holdings={ctx.Monitor.PortfolioTab.HoldingRowCount} Value=${ctx.Session.GetPortfolioMarketValue():N2} Cash=${ctx.Session.Session.Financials.AvailableCash:N2}";
        }

        public static async Task<string> Stage10TodaysNewsFeed()
        {
            var ctx = ResolveContext();
            ctx.Monitor.CompanyInfoModal?.Close();
            ctx.Monitor.TradeModal?.Close();
            ctx.Monitor.DismissBreakingToast();

            ctx.Monitor.SwitchToTab(InvestorProTab.TodaysNews);
            ctx.Monitor.TodaysNewsTab.RefreshAll();
            await WaitFrames(3);

            ctx.Cursor.SetCanvasPosition(new Vector2(1840f, 120f));
            await WaitSeconds(0.15f);
            return $"HasMorning={ctx.Session.CurrentMorningNews != null} HasBreaking={ctx.Session.CurrentBreakingNews != null}";
        }

        public static async Task<string> Stage01WorkstationDeskHud()
        {
            var ctx = ResolveContext();
            ctx.Monitor.CompanyInfoModal?.Close();
            ctx.Monitor.TradeModal?.Close();
            ctx.Monitor.DismissBreakingToast();

            // Put a rich green rally curve on the physical monitor screen before stepping back.
            string rallyId = FindBestOwnedRallyId(ctx.Session) ?? FindBestRallyId(ctx.Session);
            ctx.Session.SelectCompany(rallyId);
            ctx.Monitor.SwitchToTab(InvestorProTab.Trading);
            ctx.Monitor.TradingTab.RefreshAll();

            ctx.Session.Session.FamilyMood.Father = 75;
            ctx.Session.Session.FamilyMood.Wife = 75;
            ctx.Session.Session.FamilyMood.Daughter = 75;
            RefreshHeaderAndFooter(ctx);
            ctx.HudSync.SyncAll();

            if (ctx.Coordinator.IsInTradingMode)
            {
                ctx.Coordinator.ExitTradingMode();
                await WaitSeconds(0.75f);
            }

            MovePlayerNearDesk(ctx.Fps, ctx.Computer, zOffset: 1.85f);
            ctx.Coordinator.RefreshRegistry();
            await WaitSeconds(0.25f);
            ctx.HudSync.SyncAll();
            await WaitFrames(5);

            return $"DeskReady Time={ctx.Session.GetFormattedTime()} Cash=${ctx.Session.Session.Financials.AvailableCash:N2} Loan=${ctx.Session.Session.Financials.OutstandingLoan:N0}";
        }

        private static void RefreshHeaderAndFooter(SceneContext ctx)
        {
            if (ctx.Monitor == null) return;
            var header = ctx.Monitor.GetComponentInChildren<MonitorHeaderView>(includeInactive: true);
            header?.RefreshClockAndStatus();
            var footer = ctx.Monitor.GetComponentInChildren<MonitorFooterView>(includeInactive: true);
            footer?.Refresh();
        }

        private static string ClockDaySummary(this MarketSessionController session)
        {
            return $"D{session.Session.Clock.DayNumber} ({session.GetFormattedDate()})";
        }

        private static void TryBuyShowcase(MarketSessionController session, CompanyRuntimeState company, int shares, List<string> picked)
        {
            if (company == null || picked.Contains(company.Definition.CompanyId)) return;
            TradeResult res = session.ExecuteLockedBuy(company.Definition.CompanyId, shares, company.CurrentPrice);
            if (res.Success)
            {
                picked.Add(company.Definition.CompanyId);
            }
        }

        private static string FindBestOwnedRallyId(MarketSessionController session)
        {
            string bestId = null;
            double bestPct = 0.0d;
            foreach (HoldingState h in session.Session.Portfolio.Holdings)
            {
                CompanyRuntimeState st = session.Session.PricingEngine.GetCompany(h.CompanyId);
                if (st == null || st.OpenPrice <= 0.0d) continue;
                double pct = (st.CurrentPrice - st.OpenPrice) / st.OpenPrice;
                if (pct > bestPct)
                {
                    bestPct = pct;
                    bestId = h.CompanyId;
                }
            }
            return bestId;
        }

        private static string FindBestRallyId(MarketSessionController session)
        {
            return session.Session.PricingEngine.Companies
                .OrderByDescending(c => (c.CurrentPrice - c.OpenPrice) / Math.Max(0.01d, c.OpenPrice))
                .First().Definition.CompanyId;
        }

        private static string FindWorstDipId(MarketSessionController session)
        {
            return session.Session.PricingEngine.Companies
                .OrderBy(c => (c.CurrentPrice - c.OpenPrice) / Math.Max(0.01d, c.OpenPrice))
                .First().Definition.CompanyId;
        }

        private static void MovePlayerNearDesk(PlayerFpsController fps, ComputerInteractable computer, float zOffset = 1.85f)
        {
            var cc = fps.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            fps.transform.position = new Vector3(computer.transform.position.x, 0.12f, computer.transform.position.z + zOffset);
            fps.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Transform head = fps.transform.Find("CameraHeadPivot");
            if (head != null) head.localRotation = Quaternion.identity;
            if (cc != null) cc.enabled = true;
        }

        private static async Task CapturePngAsync(string fileName)
        {
            string fullPath = Path.Combine(OutputDir, fileName);
            ScreenCapture.CaptureScreenshot(fullPath);
            await WaitFrames(4);
        }

        private static async Task WaitFrames(int count)
        {
            for (int i = 0; i < count; i++) await Task.Yield();
        }

        private static async Task WaitSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) await Task.Yield();
        }

        private static T FindChild<T>(Transform root, string name) where T : Component
        {
            foreach (T c in root.GetComponentsInChildren<T>(includeInactive: true))
            {
                if (c.gameObject.name == name) return c;
            }
            return null;
        }

        private sealed class SceneContext
        {
            public MarketSessionController Session;
            public InvestorProMonitorController Monitor;
            public MonitorCursorController Cursor;
            public PlayerInteractionCoordinator Coordinator;
            public ComputerInteractable Computer;
            public PlayerHudMarketSync HudSync;
            public PlayerHudController Hud;
            public PlayerFpsController Fps;
        }

        private static SceneContext ResolveContext()
        {
            var session = UnityEngine.Object.FindAnyObjectByType<MarketSessionController>();
            var monitor = UnityEngine.Object.FindAnyObjectByType<InvestorProMonitorController>();
            var coordinator = UnityEngine.Object.FindAnyObjectByType<PlayerInteractionCoordinator>();
            var computer = UnityEngine.Object.FindAnyObjectByType<ComputerInteractable>();
            var hudSync = UnityEngine.Object.FindAnyObjectByType<PlayerHudMarketSync>();
            var hud = UnityEngine.Object.FindAnyObjectByType<PlayerHudController>();

            return new SceneContext
            {
                Session = session,
                Monitor = monitor,
                Cursor = monitor != null ? monitor.CursorController : null,
                Coordinator = coordinator,
                Computer = computer,
                HudSync = hudSync,
                Hud = hud,
                Fps = coordinator != null ? coordinator.FpsController : null
            };
        }
    }
}
