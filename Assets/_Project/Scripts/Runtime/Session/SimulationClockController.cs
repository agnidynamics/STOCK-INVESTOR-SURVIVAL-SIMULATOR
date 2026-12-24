using System;
using System.Globalization;
using System.Threading;
using StockSim.Core.Clock;
using StockSim.Core.Household;
using StockSim.Core.Market;
using UnityEngine;

namespace StockSim.Runtime.Session
{
    /// <summary>
    /// Single-responsibility MonoBehaviour driving in-game clock progression strictly 1 minute per tick,
    /// shortening the Awaitable wait interval cleanly by speed multiplier (1x / 2x / 4x).
    /// Contains zero Update() / FixedUpdate() polling and performs zero stock price math.
    /// </summary>
    public sealed class SimulationClockController : MonoBehaviour
    {
        private MarketSimulationSession _session;
        private CancellationTokenSource _clockLoopCts;
        private int _lastBroadcastMinute = -1;
        private int _lastBroadcastDay = -1;
        private MarketStatus _lastBroadcastStatus = (MarketStatus)(-1);

        public MarketSimulationSession Session => _session;
        public bool IsInitialized => _session != null;
        public long ClockTickCount { get; private set; }

        public bool IsPaused => _session != null && _session.Clock.IsPaused;
        public double SpeedMultiplier => _session != null ? _session.Clock.SpeedMultiplier : 1.0d;
        public bool IsMarketOpen => CurrentMarketStatus == MarketStatus.MarketOpen;

        /// <summary>
        /// True on weekends (Sat/Sun all day) or weekdays at/after 4:00 PM exact (when market is closed for the day).
        /// </summary>
        public bool AreAfterHoursActionsAvailable
        {
            get
            {
                if (_session == null) return false;
                if (_session.Clock.IsWeekend) return true;
                return _session.Clock.MarketClosedToday || _session.Clock.InGameSeconds >= GameClock.MarketCloseSeconds - 1e-7d;
            }
        }

        public MarketStatus CurrentMarketStatus
        {
            get
            {
                if (_session == null) return MarketStatus.PreMarket;
                if (_session.Clock.IsWeekend) return MarketStatus.Weekend;
                if (_session.Clock.IsMarketOpen) return MarketStatus.MarketOpen;
                if (_session.Clock.MarketClosedToday || _session.Clock.InGameSeconds >= GameClock.MarketCloseSeconds - 1e-7d)
                    return MarketStatus.MarketClosed;
                return MarketStatus.PreMarket;
            }
        }

        public event Action OnClockUpdated;
        public event Action<double, bool> OnSpeedOrPauseChanged;

        private void OnEnable()
        {
            if (_session != null && !_session.Clock.IsPaused && _clockLoopCts == null)
            {
                RestartClockLoop();
            }
        }

        private void OnDisable()
        {
            StopClockLoop();
        }

        private void OnDestroy()
        {
            StopClockLoop();
        }

        public void BindSession(MarketSimulationSession session)
        {
            StopClockLoop();
            _session = session;
            ClockTickCount = 0;

            if (_session != null)
            {
                _lastBroadcastMinute = GetCurrentMinuteKey();
                _lastBroadcastDay = _session.Clock.DayNumber;
                _lastBroadcastStatus = CurrentMarketStatus;
                OnClockUpdated?.Invoke();
                OnSpeedOrPauseChanged?.Invoke(_session.Clock.SpeedMultiplier, _session.Clock.IsPaused);
                RestartClockLoop();
            }
        }

        public void TogglePause()
        {
            if (_session == null) return;
            _session.Clock.SetPaused(!_session.Clock.IsPaused);
            if (_session.Clock.IsPaused)
            {
                StopClockLoop();
            }
            else
            {
                RestartClockLoop();
            }

            OnSpeedOrPauseChanged?.Invoke(_session.Clock.SpeedMultiplier, _session.Clock.IsPaused);
            OnClockUpdated?.Invoke();
        }

        public void SetSpeed(int speed)
        {
            if (_session == null) return;
            if (speed != 1 && speed != 2 && speed != 4)
            {
                Debug.LogWarning($"[SimulationClockController] Unsupported speed multiplier: {speed}. Expected 1, 2, or 4.");
                return;
            }

            _session.Clock.SetSpeedMultiplier(speed);
            if (_session.Clock.IsPaused)
            {
                _session.Clock.SetPaused(false);
            }

            RestartClockLoop();
            OnSpeedOrPauseChanged?.Invoke(_session.Clock.SpeedMultiplier, _session.Clock.IsPaused);
            OnClockUpdated?.Invoke();
        }

        /// <summary>
        /// Resets simulation speed back to 1x (e.g. when exiting Trading Mode) without changing pause state.
        /// </summary>
        public void ResetSpeedTo1x()
        {
            if (_session == null) return;
            if (Math.Abs(_session.Clock.SpeedMultiplier - 1.0d) < 1e-6d) return;

            _session.Clock.SetSpeedMultiplier(1.0d);
            if (!_session.Clock.IsPaused)
            {
                RestartClockLoop();
            }
            OnSpeedOrPauseChanged?.Invoke(_session.Clock.SpeedMultiplier, _session.Clock.IsPaused);
            OnClockUpdated?.Invoke();
        }

        public bool SkipToMarketOpen()
        {
            if (_session == null) return false;
            bool ok = _session.SkipToMarketOpen();
            if (ok)
            {
                SyncBroadcastCacheAndNotify();
                RestartClockLoop();
            }
            return ok;
        }

        public SleepRolloverSummary SleepToNextMorning()
        {
            if (_session == null) return null;
            SleepRolloverSummary summary = _session.SleepToNextMorning();
            SyncBroadcastCacheAndNotify();
            RestartClockLoop();
            return summary;
        }

        public HouseholdActionResult PassTimeWithFamily(FamilyMember target, int minutes)
        {
            if (_session == null)
            {
                return new HouseholdActionResult(false, "Session not initialized.");
            }

            HouseholdActionResult result = _session.PassTimeWithFamily(target, minutes);
            SyncBroadcastCacheAndNotify();
            if (result.Success)
            {
                RestartClockLoop();
            }
            return result;
        }

        public HouseholdActionResult SpendTimeWithWife()
        {
            if (_session == null) return new HouseholdActionResult(false, "Session not initialized.");
            HouseholdActionResult result = _session.SpendTimeWithWife();
            SyncBroadcastCacheAndNotify();
            if (result.Success) RestartClockLoop();
            return result;
        }

        public HouseholdActionResult PlayWithDaughter()
        {
            if (_session == null) return new HouseholdActionResult(false, "Session not initialized.");
            HouseholdActionResult result = _session.PlayWithDaughter();
            SyncBroadcastCacheAndNotify();
            if (result.Success) RestartClockLoop();
            return result;
        }

        public HouseholdActionResult BookEveningFamilyTime(out bool rolledOverImmediately)
        {
            rolledOverImmediately = false;
            if (_session == null) return new HouseholdActionResult(false, "Session not initialized.");
            HouseholdActionResult result = _session.BookEveningFamilyTime(out rolledOverImmediately);
            SyncBroadcastCacheAndNotify();
            if (result.Success) RestartClockLoop();
            return result;
        }

        public WeekendOutingResult TakeWeekendOuting(WeekendOutingTier tier, int photoPoolCount = 3, bool rolloverImmediately = true)
        {
            if (_session == null) return new WeekendOutingResult(false, "Session not initialized.", tier);
            WeekendOutingResult result = _session.TakeWeekendOuting(tier, photoPoolCount, rolloverImmediately);
            SyncBroadcastCacheAndNotify();
            if (result.Success) RestartClockLoop();
            return result;
        }

        public DaughterInterruptionResolutionResult ResolveDaughterInterruption(DaughterInterruptionChoice choice)
        {
            if (_session == null) return new DaughterInterruptionResolutionResult(false, "Session not initialized.", choice);
            DaughterInterruptionResolutionResult result = _session.ResolveDaughterInterruption(choice);
            SyncBroadcastCacheAndNotify();
            if (result.Success) RestartClockLoop();
            return result;
        }

        public void NotifyExternalClockRestored()
        {
            if (_session == null) return;
            SyncBroadcastCacheAndNotify();
            OnSpeedOrPauseChanged?.Invoke(_session.Clock.SpeedMultiplier, _session.Clock.IsPaused);
            RestartClockLoop();
        }

        public void SyncBroadcastCacheAndNotify()
        {
            if (_session == null) return;
            _lastBroadcastMinute = GetCurrentMinuteKey();
            _lastBroadcastDay = _session.Clock.DayNumber;
            _lastBroadcastStatus = CurrentMarketStatus;
            OnClockUpdated?.Invoke();
        }

        public string GetFormattedDate()
        {
            if (_session == null) return "Day 1 | Mon, 02 Jun 2025";
            return $"Day {_session.Clock.DaysSurvived} | {_session.Clock.CurrentDate.ToString("ddd, dd MMM yyyy", CultureInfo.InvariantCulture)}";
        }

        public string GetFormattedTime()
        {
            if (_session == null) return "6:00 AM";
            return FormatInGameTime(_session.Clock.InGameSeconds);
        }

        public static string FormatInGameTime(double inGameSeconds)
        {
            int totalMinutes = Math.Max(0, (int)Math.Floor(inGameSeconds / 60.0d));
            int hours24 = (totalMinutes / 60) % 24;
            int minutes = totalMinutes % 60;
            string amPm = hours24 >= 12 ? "PM" : "AM";
            int hours12 = hours24 % 12;
            if (hours12 == 0) hours12 = 12;
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00} {2}", hours12, minutes, amPm);
        }

        public float GetStepIntervalSeconds()
        {
            if (_session == null) return 0.8823529f;
            double baseTimeScale = Math.Max(1.0d, _session.Settings.BaseTimeScale);
            double speed = Math.Max(1.0d, _session.Clock.SpeedMultiplier);
            // 1 display unit (60 in-game seconds) divided cleanly by speed multiplier:
            // ~0.882s at 1x, ~0.441s at 2x, ~0.221s at 4x.
            return Mathf.Max(0.05f, (float)((60.0d / baseTimeScale) / speed));
        }

        private int GetCurrentMinuteKey()
        {
            return _session == null ? 0 : (int)Math.Floor(_session.Clock.InGameSeconds / 60.0d);
        }

        private void StopClockLoop()
        {
            if (_clockLoopCts != null)
            {
                _clockLoopCts.Cancel();
                _clockLoopCts.Dispose();
                _clockLoopCts = null;
            }
        }

        private void RestartClockLoop()
        {
            StopClockLoop();
            if (!isActiveAndEnabled || _session == null || _session.Clock.IsPaused)
            {
                return;
            }

            _clockLoopCts = new CancellationTokenSource();
            RunClockLoopAsync(_clockLoopCts.Token);
        }

        private async void RunClockLoopAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested && this != null && isActiveAndEnabled)
                {
                    float waitSeconds = GetStepIntervalSeconds();
                    await Awaitable.WaitForSecondsAsync(waitSeconds, token);
                    if (token.IsCancellationRequested || this == null || !isActiveAndEnabled || _session == null || _session.Clock.IsPaused)
                    {
                        break;
                    }

                    AdvanceOneDisplayMinute();
                }
            }
            catch (OperationCanceledException)
            {
                // Clean cancellation during pause, speed change, skip, sleep, reset, disable, or destroy.
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        private void AdvanceOneDisplayMinute()
        {
            if (_session == null || _session.Clock.IsPaused) return;

            double currentSec = _session.Clock.InGameSeconds;
            double nextMinuteSec = (Math.Floor(currentSec / 60.0d) + 1.0d) * 60.0d;
            double delta = Math.Max(1.0d, nextMinuteSec - currentSec);

            _session.AdvanceClockBySeconds(delta, allowAutoRollover: true);
            ClockTickCount++;

            int minute = GetCurrentMinuteKey();
            int day = _session.Clock.DayNumber;
            MarketStatus status = CurrentMarketStatus;
            if (minute != _lastBroadcastMinute || day != _lastBroadcastDay || status != _lastBroadcastStatus)
            {
                _lastBroadcastMinute = minute;
                _lastBroadcastDay = day;
                _lastBroadcastStatus = status;
                OnClockUpdated?.Invoke();
            }
        }
    }
}
