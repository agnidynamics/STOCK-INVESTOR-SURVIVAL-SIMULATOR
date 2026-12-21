using System;
using StockSim.Runtime.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    public sealed class MonitorHeaderView : MonoBehaviour
    {
        [Serializable]
        public sealed class TabButtonBinding
        {
            public InvestorProTab tab;
            public Button button;
            public Image background;
            public Image underline;
            public TMP_Text label;
        }

        [Header("Navigation Tabs")]
        [SerializeField] private TabButtonBinding[] tabButtons;

        [Header("Clock & Market Status")]
        [SerializeField] private TMP_Text dateText;
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private Image statusDot;
        [SerializeField] private TMP_Text statusText;

        [Header("Time Controls")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private Image pauseBackground;
        [SerializeField] private TMP_Text pauseLabel;
        [SerializeField] private Button speed1xButton;
        [SerializeField] private Image speed1xBackground;
        [SerializeField] private Button speed2xButton;
        [SerializeField] private Image speed2xBackground;
        [SerializeField] private Button speed4xButton;
        [SerializeField] private Image speed4xBackground;
        [SerializeField] private Button skipButton;
        [SerializeField] private CanvasGroup skipCanvasGroup;

        private MarketSessionController _session;
        private SimulationClockController _clock;
        private Action<InvestorProTab> _onTabClicked;

        public void Bind(MarketSessionController session, Action<InvestorProTab> onTabClicked)
        {
            Unbind();
            _session = session;
            _clock = session != null ? session.ClockController : null;
            _onTabClicked = onTabClicked;

            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    TabButtonBinding binding = tabButtons[i];
                    if (binding?.button == null) continue;
                    InvestorProTab tab = binding.tab;
                    binding.button.onClick.RemoveAllListeners();
                    binding.button.onClick.AddListener(() => _onTabClicked?.Invoke(tab));
                }
            }

            if (pauseButton != null)
            {
                pauseButton.onClick.RemoveAllListeners();
                pauseButton.onClick.AddListener(() => _session?.TogglePause());
            }
            if (speed1xButton != null)
            {
                speed1xButton.onClick.RemoveAllListeners();
                speed1xButton.onClick.AddListener(() => _session?.SetSpeed(1));
            }
            if (speed2xButton != null)
            {
                speed2xButton.onClick.RemoveAllListeners();
                speed2xButton.onClick.AddListener(() => _session?.SetSpeed(2));
            }
            if (speed4xButton != null)
            {
                speed4xButton.onClick.RemoveAllListeners();
                speed4xButton.onClick.AddListener(() => _session?.SetSpeed(4));
            }
            if (skipButton != null)
            {
                skipButton.onClick.RemoveAllListeners();
                skipButton.onClick.AddListener(() => _session?.SkipToMarketOpen());
            }

            if (_clock != null)
            {
                _clock.OnClockUpdated += RefreshClockAndStatus;
                _clock.OnSpeedOrPauseChanged += HandleSpeedOrPauseChanged;
            }
            else if (_session != null)
            {
                _session.OnClockUpdated += RefreshClockAndStatus;
                _session.OnSpeedOrPauseChanged += HandleSpeedOrPauseChanged;
            }

            RefreshClockAndStatus();
            RefreshSpeedControls();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_clock != null)
            {
                _clock.OnClockUpdated -= RefreshClockAndStatus;
                _clock.OnSpeedOrPauseChanged -= HandleSpeedOrPauseChanged;
                _clock = null;
            }
            if (_session != null)
            {
                _session.OnClockUpdated -= RefreshClockAndStatus;
                _session.OnSpeedOrPauseChanged -= HandleSpeedOrPauseChanged;
            }
        }

        public void SetActiveTab(InvestorProTab activeTab)
        {
            if (tabButtons == null) return;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                TabButtonBinding b = tabButtons[i];
                if (b == null) continue;
                bool isActive = b.tab == activeTab;
                if (b.background != null) b.background.color = isActive ? InvestorProTheme.TabActive : InvestorProTheme.TabInactive;
                if (b.underline != null) b.underline.color = isActive ? InvestorProTheme.AccentCyanBright : new Color(0f, 0f, 0f, 0f);
                if (b.label != null) b.label.color = isActive ? InvestorProTheme.TextPrimary : InvestorProTheme.TextMuted;
            }
        }

        public void RefreshClockAndStatus()
        {
            if (_session == null || !_session.IsInitialized) return;

            if (dateText != null) dateText.text = _session.GetFormattedDate();
            if (timeText != null) timeText.text = _session.GetFormattedTime();

            MarketStatus status = _session.CurrentMarketStatus;
            string label;
            Color color;
            switch (status)
            {
                case MarketStatus.PreMarket:
                    label = "Pre-Market";
                    color = InvestorProTheme.WarningAmber;
                    break;
                case MarketStatus.MarketOpen:
                    label = "Market Open";
                    color = InvestorProTheme.PositiveGreen;
                    break;
                case MarketStatus.MarketClosed:
                    label = "Market Closed";
                    color = InvestorProTheme.NeutralSlate;
                    break;
                case MarketStatus.Weekend:
                    label = "Market Closed - Weekend";
                    color = InvestorProTheme.WarningAmber;
                    break;
                default:
                    label = "Closed";
                    color = InvestorProTheme.NeutralSlate;
                    break;
            }

            if (statusText != null)
            {
                statusText.text = label;
                statusText.color = color;
            }
            if (statusDot != null)
            {
                statusDot.color = color;
            }

            bool canSkip = _session.Session.Clock.CanSkipToMarketOpen;
            if (skipButton != null)
            {
                skipButton.interactable = canSkip;
            }
            if (skipCanvasGroup != null)
            {
                skipCanvasGroup.alpha = canSkip ? 1.0f : 0.35f;
            }
        }

        private void HandleSpeedOrPauseChanged(double speed, bool isPaused)
        {
            RefreshSpeedControls();
        }

        private void RefreshSpeedControls()
        {
            if (_session == null || !_session.IsInitialized) return;

            bool isPaused = _session.Session.Clock.IsPaused;
            double speed = _session.Session.Clock.SpeedMultiplier;

            if (pauseBackground != null) pauseBackground.color = isPaused ? InvestorProTheme.AccentCyan : InvestorProTheme.TabInactive;
            if (pauseLabel != null) pauseLabel.text = isPaused ? "Paused" : "Pause";
            if (speed1xBackground != null) speed1xBackground.color = (!isPaused && Math.Abs(speed - 1.0d) < 0.01d) ? InvestorProTheme.AccentCyan : InvestorProTheme.TabInactive;
            if (speed2xBackground != null) speed2xBackground.color = (!isPaused && Math.Abs(speed - 2.0d) < 0.01d) ? InvestorProTheme.AccentCyan : InvestorProTheme.TabInactive;
            if (speed4xBackground != null) speed4xBackground.color = (!isPaused && Math.Abs(speed - 4.0d) < 0.01d) ? InvestorProTheme.AccentCyan : InvestorProTheme.TabInactive;
        }
    }
}
