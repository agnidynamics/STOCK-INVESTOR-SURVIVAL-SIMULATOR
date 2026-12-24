using System.Globalization;
using SISS.UI.HUD;
using StockSim.Core.Household;
using StockSim.Core.Portfolio;
using StockSim.Runtime.Player;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using UnityEngine;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Thin binder syncing live MarketSessionController state (date, clock, cash, loan, initial moods)
    /// to PlayerHudController and sliding the bottom pill bar away during Trading Mode while leaving
    /// SubtitleStrip functional.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class PlayerHudMarketSync : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private MarketSessionController sessionController;
        [SerializeField] private PlayerHudController hudController;
        [SerializeField] private PlayerInteractionCoordinator interactionCoordinator;
        [SerializeField] private RectTransform bottomHudBar;

        [Header("Trading Mode Transition")]
        [SerializeField] private float hideTransitionSpeed = 10f;
        [SerializeField] private float hiddenSlideOffsetY = -140f;

        private CanvasGroup _bottomHudCanvasGroup;
        private SimulationClockController _clockController;
        private float _shownAnchoredY;
        private float _visibility = 1f;
        private float _targetVisibility = 1f;
        private bool _isSubscribed;

        public bool IsBottomHudHidden => _targetVisibility <= 0.001f;

        private void Awake()
        {
            if (hudController == null)
            {
                hudController = GetComponent<PlayerHudController>() ?? FindAnyObjectByType<PlayerHudController>();
            }

            if (bottomHudBar == null && hudController != null)
            {
                Transform barTr = hudController.transform.Find("BottomHudBar");
                if (barTr != null)
                {
                    bottomHudBar = barTr.GetComponent<RectTransform>();
                }
            }

            if (bottomHudBar != null)
            {
                _bottomHudCanvasGroup = bottomHudBar.GetComponent<CanvasGroup>();
                if (_bottomHudCanvasGroup == null)
                {
                    _bottomHudCanvasGroup = bottomHudBar.gameObject.AddComponent<CanvasGroup>();
                }
                _shownAnchoredY = bottomHudBar.anchoredPosition.y;
            }

            if (hudController != null)
            {
                HudPreviewState preview = hudController.GetComponent<HudPreviewState>();
                if (preview != null)
                {
                    preview.enabled = false;
                }
                HouseholdStateBridge legacyBridge = hudController.GetComponent<HouseholdStateBridge>();
                if (legacyBridge != null)
                {
                    legacyBridge.enabled = false;
                }
                hudController.HideSubtitle();
            }
        }

        private void Start()
        {
            if (sessionController == null)
            {
                sessionController = FindAnyObjectByType<MarketSessionController>();
            }
            _clockController = sessionController != null ? sessionController.ClockController : FindAnyObjectByType<SimulationClockController>();

            if (interactionCoordinator == null)
            {
                interactionCoordinator = FindAnyObjectByType<PlayerInteractionCoordinator>();
            }

            Subscribe();
            SyncAll();

            bool inTrading = interactionCoordinator != null && interactionCoordinator.IsInTradingMode;
            ApplyBottomHudVisibilityImmediate(!inTrading);
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Update()
        {
            if (bottomHudBar == null)
            {
                return;
            }

            if (Mathf.Approximately(_visibility, _targetVisibility))
            {
                return;
            }

            _visibility = Mathf.MoveTowards(_visibility, _targetVisibility, Time.unscaledDeltaTime * hideTransitionSpeed);
            ApplyBottomHudVisibility(_visibility);
        }

        public void SyncAll()
        {
            if (sessionController == null || !sessionController.IsInitialized || hudController == null)
            {
                return;
            }

            SyncDateTime();
            SyncFinances();
            SyncMoods();
        }

        public void SyncMoods()
        {
            if (sessionController == null || !sessionController.IsInitialized || hudController == null)
            {
                return;
            }

            FamilyMoodState moods = sessionController.Session.FamilyMood;
            hudController.SetMoods(moods.Father, moods.Wife, moods.Daughter);
        }

        public void SyncDateTime()
        {
            if (sessionController == null || !sessionController.IsInitialized || hudController == null)
            {
                return;
            }

            string dateStr = $"Day {sessionController.Session.Clock.DaysSurvived} | {sessionController.Session.Clock.CurrentDate.ToString("ddd, MMM dd", CultureInfo.InvariantCulture)}";
            string timeStr = sessionController.GetFormattedTime();
            hudController.SetDateTime(dateStr, timeStr);
            SyncAfterHoursButtonVisibility();
        }

        public void SyncAfterHoursButtonVisibility()
        {
            if (sessionController == null || !sessionController.IsInitialized || hudController == null)
            {
                return;
            }

            hudController.SetAfterHoursButtonsVisible(sessionController.AreAfterHoursActionsAvailable);
        }

        public void SyncFinances()
        {
            if (sessionController == null || !sessionController.IsInitialized || hudController == null)
            {
                return;
            }

            HouseholdFinancialState financials = sessionController.Session.Financials;
            hudController.SetFinances((decimal)financials.AvailableCash, (decimal)financials.OutstandingLoan);
        }

        private void Subscribe()
        {
            if (_isSubscribed)
            {
                return;
            }

            if (sessionController != null)
            {
                sessionController.OnSessionInitialized += SyncAll;
                sessionController.OnPortfolioOrCashChanged += SyncFinances;
                sessionController.OnFamilyMoodChanged += SyncMoods;
                sessionController.OnSleepRolloverCompleted += HandleSleepRolloverCompleted;
                sessionController.OnBillProcessed += HandleBillOrEmiUpdated;
                sessionController.OnEmiProcessed += HandleEmiUpdated;
                sessionController.OnShopItemPurchased += HandleShopItemPurchased;
                sessionController.OnStopLossTriggered += HandleStopLossTriggered;
            }

            if (_clockController != null)
            {
                _clockController.OnClockUpdated += SyncDateTime;
            }
            else if (sessionController != null)
            {
                sessionController.OnClockUpdated += SyncDateTime;
            }

            if (interactionCoordinator != null)
            {
                interactionCoordinator.OnTradingModeChanged += HandleTradingModeChanged;
            }

            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (sessionController != null)
            {
                sessionController.OnSessionInitialized -= SyncAll;
                sessionController.OnClockUpdated -= SyncDateTime;
                sessionController.OnPortfolioOrCashChanged -= SyncFinances;
                sessionController.OnFamilyMoodChanged -= SyncMoods;
                sessionController.OnSleepRolloverCompleted -= HandleSleepRolloverCompleted;
                sessionController.OnBillProcessed -= HandleBillOrEmiUpdated;
                sessionController.OnEmiProcessed -= HandleEmiUpdated;
                sessionController.OnShopItemPurchased -= HandleShopItemPurchased;
                sessionController.OnStopLossTriggered -= HandleStopLossTriggered;
            }

            if (_clockController != null)
            {
                _clockController.OnClockUpdated -= SyncDateTime;
            }

            if (interactionCoordinator != null)
            {
                interactionCoordinator.OnTradingModeChanged -= HandleTradingModeChanged;
            }

            _isSubscribed = false;
        }

        private void HandleSleepRolloverCompleted(SleepRolloverSummary summary)
        {
            SyncAll();
        }

        private void HandleBillOrEmiUpdated(MonthlyBillEvent evt)
        {
            SyncFinances();
            SyncMoods();
        }

        private void HandleEmiUpdated(MonthlyEmiEvent evt)
        {
            SyncFinances();
            SyncMoods();
        }

        private void HandleStopLossTriggered(StopLossExecutionEvent evt)
        {
            SyncFinances();
            bool inTrading = interactionCoordinator != null && interactionCoordinator.IsInTradingMode;
            if (!inTrading && hudController != null && evt != null)
            {
                string msg = $"Stop Loss Triggered: Sold {evt.SharesSold} {evt.Ticker} @ {InvestorProTheme.FormatCurrency(evt.ExecutionPrice)} ({InvestorProTheme.FormatSignedCurrency(evt.RealizedPnLUsd)})";
                hudController.ShowTransientSubtitle(msg, 8.0f);
            }
        }

        private void HandleShopItemPurchased(ShopItemDefinition item)
        {
            SyncFinances();
            SyncMoods();
        }

        private void HandleTradingModeChanged(bool inTradingMode)
        {
            if (inTradingMode)
            {
                hudController?.CloseMoodPopupImmediate();
                _targetVisibility = 0f;
                if (_bottomHudCanvasGroup != null)
                {
                    _bottomHudCanvasGroup.interactable = false;
                    _bottomHudCanvasGroup.blocksRaycasts = false;
                }
            }
            else
            {
                SyncAll();
                if (bottomHudBar != null && !bottomHudBar.gameObject.activeSelf)
                {
                    bottomHudBar.gameObject.SetActive(true);
                }
                _targetVisibility = 1f;
            }
        }

        private void ApplyBottomHudVisibilityImmediate(bool visible)
        {
            _targetVisibility = visible ? 1f : 0f;
            _visibility = _targetVisibility;
            ApplyBottomHudVisibility(_visibility);
        }

        private void ApplyBottomHudVisibility(float t)
        {
            if (bottomHudBar == null)
            {
                return;
            }

            if (t > 0.001f && !bottomHudBar.gameObject.activeSelf)
            {
                bottomHudBar.gameObject.SetActive(true);
            }

            Vector2 pos = bottomHudBar.anchoredPosition;
            pos.y = Mathf.Lerp(_shownAnchoredY + hiddenSlideOffsetY, _shownAnchoredY, t);
            bottomHudBar.anchoredPosition = pos;

            if (_bottomHudCanvasGroup != null)
            {
                _bottomHudCanvasGroup.alpha = t;
                _bottomHudCanvasGroup.interactable = t > 0.9f;
                _bottomHudCanvasGroup.blocksRaycasts = t > 0.1f;
            }

            if (t <= 0.001f && _targetVisibility <= 0.001f && bottomHudBar.gameObject.activeSelf)
            {
                bottomHudBar.gameObject.SetActive(false);
            }
        }
    }
}
