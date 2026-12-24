using System;
using StockSim.Core.Market;

namespace StockSim.Core.Clock
{
    public sealed class ClockSnapshot
    {
        public string CurrentDateIso { get; set; }
        public int DayNumber { get; set; }
        public double InGameSeconds { get; set; }
        public double SpeedMultiplier { get; set; }
        public bool IsPaused { get; set; }
        public bool MarketOpenedToday { get; set; }
        public bool MarketClosedToday { get; set; }
        public double NextPricingTickSeconds { get; set; }
        public int LastRecordedHour { get; set; }
    }

    public sealed class GameClock
    {
        public const double DayStartSeconds = 21600.0d;           // 6:00 AM
        public const double MarketOpenSeconds = 36000.0d;         // 10:00 AM
        public const double BreakingWindowEndSeconds = 46800.0d;  // 1:00 PM
        public const double MarketCloseSeconds = 57600.0d;        // 4:00 PM
        public const double DayEndSeconds = 82800.0d;             // 11:00 PM
        public const double MarketDurationSeconds = 21600.0d;     // 6 hours (10 AM - 4 PM)
        private const double Epsilon = 1e-7d;

        private readonly MarketBalanceSettings _settings;

        public DateTime CurrentDate { get; private set; }
        public int DayNumber { get; private set; }
        public int DaysSurvived => DayNumber;
        public double InGameSeconds { get; private set; }
        public double SpeedMultiplier { get; private set; }
        public bool IsPaused { get; private set; }
        public bool MarketOpenedToday { get; private set; }
        public bool MarketClosedToday { get; private set; }
        public double NextPricingTickSeconds { get; private set; }
        public int LastRecordedHour { get; private set; }
        public bool LastRolloverWasAutoSleep { get; private set; }

        public bool IsWeekend => CurrentDate.DayOfWeek == DayOfWeek.Saturday || CurrentDate.DayOfWeek == DayOfWeek.Sunday;
        public bool IsWeekday => !IsWeekend;

        public bool IsMarketOpen =>
            IsWeekday
            && MarketOpenedToday
            && !MarketClosedToday
            && InGameSeconds >= MarketOpenSeconds - Epsilon
            && InGameSeconds < MarketCloseSeconds - Epsilon;

        public bool CanSkipToMarketOpen =>
            IsWeekday
            && !MarketOpenedToday
            && InGameSeconds >= DayStartSeconds - Epsilon
            && InGameSeconds < MarketOpenSeconds - Epsilon;

        public bool CanPassTimeWithFamily =>
            IsWeekend || MarketClosedToday || InGameSeconds >= MarketCloseSeconds - Epsilon;

        public event Action<DateTime, int> OnFirstOfMonth;
        public event Action<DateTime, int, bool> OnDayStarted;
        public event Action OnMarketOpen;
        public event Action<double> OnTimeProgressed;
        public event Action<double> OnPricingTick;
        public event Action<int> OnHourReached;
        public event Action OnMarketClose;
        public event Action OnFamilyTimePassed;

        public GameClock(MarketBalanceSettings settings, DateTime? startDate = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            CurrentDate = (startDate ?? new DateTime(2025, 6, 2)).Date; // Monday
            DayNumber = 1;
            InGameSeconds = DayStartSeconds;
            SpeedMultiplier = 1.0d;
            IsPaused = false;
            MarketOpenedToday = false;
            MarketClosedToday = false;
            NextPricingTickSeconds = MarketOpenSeconds + _settings.InGameSecondsPerTick;
            LastRecordedHour = 9;
        }

        public void StartInitialDay()
        {
            OnDayStarted?.Invoke(CurrentDate, DayNumber, IsWeekday);
        }

        public void SetSpeedMultiplier(double speed)
        {
            if (Math.Abs(speed - 1.0d) < 1e-6d) SpeedMultiplier = 1.0d;
            else if (Math.Abs(speed - 2.0d) < 1e-6d) SpeedMultiplier = 2.0d;
            else if (Math.Abs(speed - 4.0d) < 1e-6d) SpeedMultiplier = 4.0d;
            else throw new ArgumentOutOfRangeException(nameof(speed), "Speed multiplier must be 1.0, 2.0, or 4.0.");
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
        }

        public bool SkipToMarketOpen()
        {
            if (!CanSkipToMarketOpen)
            {
                return false;
            }

            InGameSeconds = MarketOpenSeconds;
            OpenMarketNow();
            OnTimeProgressed?.Invoke(InGameSeconds);
            return true;
        }

        public bool PassTimeWithFamily()
        {
            if (!CanPassTimeWithFamily)
            {
                return false;
            }

            OnFamilyTimePassed?.Invoke();
            RollOverToNextDay(wasAutoSleep: false);
            return true;
        }

        public void SleepToNextMorning(double? pendingBreakingTriggerSeconds = null)
        {
            if (IsWeekday && !MarketClosedToday)
            {
                double secondsToClose = Math.Max(0.0d, MarketCloseSeconds - InGameSeconds);
                AdvanceInGameSeconds(secondsToClose, pendingBreakingTriggerSeconds, allowAutoRollover: false);
            }

            RollOverToNextDay(wasAutoSleep: false);
        }

        public void AdvanceRealTime(double realDeltaSeconds, double? pendingBreakingTriggerSeconds = null)
        {
            if (IsPaused || realDeltaSeconds <= 0.0d)
            {
                return;
            }

            double inGameDelta = realDeltaSeconds * _settings.BaseTimeScale * SpeedMultiplier;
            AdvanceInGameSeconds(inGameDelta, pendingBreakingTriggerSeconds, allowAutoRollover: true);
        }

        public void AdvanceInGameSeconds(
            double inGameSeconds,
            double? pendingBreakingTriggerSeconds = null,
            bool allowAutoRollover = true,
            bool emitPricingTicks = true)
        {
            if (inGameSeconds <= 0.0d)
            {
                return;
            }

            // Keep NextPricingTickSeconds synchronized if decoupled 1-minute stepping pushed InGameSeconds ahead.
            if (MarketOpenedToday && !MarketClosedToday && NextPricingTickSeconds < InGameSeconds - Epsilon)
            {
                double step = Math.Max(1.0d, _settings.InGameSecondsPerTick);
                double stepsBehind = Math.Floor((InGameSeconds - NextPricingTickSeconds) / step) + 1.0d;
                NextPricingTickSeconds += stepsBehind * step;
            }

            double remaining = inGameSeconds;

            int safety = 0;
            while (remaining > Epsilon && safety++ < 20000)
            {
                double milestone = FindNextMilestone(pendingBreakingTriggerSeconds, emitPricingTicks);
                double distance = milestone - InGameSeconds;

                if (distance <= remaining + Epsilon)
                {
                    if (distance < 0.0d)
                    {
                        distance = 0.0d;
                    }
                    else
                    {
                        InGameSeconds = milestone;
                        remaining -= distance;
                    }

                    ProcessMilestonesAtCurrentTime(pendingBreakingTriggerSeconds, allowAutoRollover, emitPricingTicks);

                    if (!allowAutoRollover && InGameSeconds >= DayEndSeconds - Epsilon)
                    {
                        InGameSeconds = DayEndSeconds;
                        remaining = 0.0d;
                        break;
                    }

                    // Update pending trigger if it was just consumed so we don't spin on the same timestamp.
                    if (pendingBreakingTriggerSeconds.HasValue && InGameSeconds >= pendingBreakingTriggerSeconds.Value - Epsilon)
                    {
                        pendingBreakingTriggerSeconds = null;
                    }
                }
                else
                {
                    InGameSeconds += remaining;
                    remaining = 0.0d;
                    OnTimeProgressed?.Invoke(InGameSeconds);
                }
            }
        }

        private double FindNextMilestone(double? pendingBreakingTriggerSeconds, bool includePricingTicks = true)
        {
            if (IsWeekend)
            {
                return DayEndSeconds;
            }

            double next = DayEndSeconds;

            if (!MarketOpenedToday)
            {
                if (MarketOpenSeconds < next) next = MarketOpenSeconds;
            }

            if (pendingBreakingTriggerSeconds.HasValue)
            {
                double trigger = pendingBreakingTriggerSeconds.Value;
                if (trigger >= InGameSeconds - Epsilon && trigger <= MarketCloseSeconds + Epsilon && trigger < next)
                {
                    next = trigger;
                }
            }

            if (MarketOpenedToday && !MarketClosedToday)
            {
                if (includePricingTicks && NextPricingTickSeconds >= InGameSeconds - Epsilon && NextPricingTickSeconds < MarketCloseSeconds - Epsilon && NextPricingTickSeconds < next)
                {
                    next = NextPricingTickSeconds;
                }

                if (LastRecordedHour < 16)
                {
                    double nextHourSec = (LastRecordedHour + 1) * 3600.0d;
                    if (nextHourSec <= MarketCloseSeconds + Epsilon && nextHourSec < next)
                    {
                        next = nextHourSec;
                    }
                }
            }

            if (!MarketClosedToday && MarketCloseSeconds < next)
            {
                next = MarketCloseSeconds;
            }

            return next;
        }

        private void ProcessMilestonesAtCurrentTime(
            double? pendingBreakingTriggerSeconds,
            bool allowAutoRollover,
            bool emitPricingTicks = true)
        {
            if (IsWeekday)
            {
                // 1. Market Open at 10:00 AM
                if (!MarketOpenedToday && InGameSeconds >= MarketOpenSeconds - Epsilon)
                {
                    OpenMarketNow();
                }

                // 2. Time progressed hook (triggers pending Breaking News before pricing tick moves toward target)
                OnTimeProgressed?.Invoke(InGameSeconds);

                // 3. Intraday Pricing Tick (between 10:00 AM and 4:00 PM)
                if (MarketOpenedToday && !MarketClosedToday
                    && InGameSeconds >= NextPricingTickSeconds - Epsilon
                    && InGameSeconds < MarketCloseSeconds - Epsilon)
                {
                    if (emitPricingTicks)
                    {
                        OnPricingTick?.Invoke(InGameSeconds);
                    }
                    while (NextPricingTickSeconds <= InGameSeconds + Epsilon)
                    {
                        NextPricingTickSeconds += _settings.InGameSecondsPerTick;
                    }
                }

                // 4. Hourly chart points (11 AM .. 3 PM)
                if (MarketOpenedToday && !MarketClosedToday)
                {
                    while (LastRecordedHour < 15)
                    {
                        int nextHour = LastRecordedHour + 1;
                        double nextHourSec = nextHour * 3600.0d;
                        if (InGameSeconds >= nextHourSec - Epsilon)
                        {
                            LastRecordedHour = nextHour;
                            OnHourReached?.Invoke(nextHour);
                        }
                        else
                        {
                            break;
                        }
                    }
                }

                // 5. Market Close at 4:00 PM (exact convergence + hour 16)
                if (!MarketClosedToday && InGameSeconds >= MarketCloseSeconds - Epsilon)
                {
                    MarketClosedToday = true;
                    OnMarketClose?.Invoke();
                    if (LastRecordedHour < 16)
                    {
                        LastRecordedHour = 16;
                        OnHourReached?.Invoke(16);
                    }
                }
            }
            else
            {
                OnTimeProgressed?.Invoke(InGameSeconds);
            }

            // 6. Auto day rollover at 11:00 PM
            if (allowAutoRollover && InGameSeconds >= DayEndSeconds - Epsilon)
            {
                RollOverToNextDay(wasAutoSleep: true);
            }
        }

        private void OpenMarketNow()
        {
            MarketOpenedToday = true;
            NextPricingTickSeconds = MarketOpenSeconds + _settings.InGameSecondsPerTick;
            OnMarketOpen?.Invoke();
            if (LastRecordedHour < 10)
            {
                LastRecordedHour = 10;
                OnHourReached?.Invoke(10);
            }
        }

        private void RollOverToNextDay(bool wasAutoSleep)
        {
            LastRolloverWasAutoSleep = wasAutoSleep;
            CurrentDate = CurrentDate.AddDays(1).Date;
            DayNumber++;
            InGameSeconds = DayStartSeconds;
            MarketOpenedToday = false;
            MarketClosedToday = false;
            NextPricingTickSeconds = MarketOpenSeconds + _settings.InGameSecondsPerTick;
            LastRecordedHour = 9;

            if (CurrentDate.Day == 1)
            {
                OnFirstOfMonth?.Invoke(CurrentDate, DayNumber);
            }

            OnDayStarted?.Invoke(CurrentDate, DayNumber, IsWeekday);
        }

        public ClockSnapshot CreateSnapshot()
        {
            return new ClockSnapshot
            {
                CurrentDateIso = CurrentDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                DayNumber = DayNumber,
                InGameSeconds = InGameSeconds,
                SpeedMultiplier = SpeedMultiplier,
                IsPaused = IsPaused,
                MarketOpenedToday = MarketOpenedToday,
                MarketClosedToday = MarketClosedToday,
                NextPricingTickSeconds = NextPricingTickSeconds,
                LastRecordedHour = LastRecordedHour
            };
        }

        public void RestoreSnapshot(ClockSnapshot snapshot, bool resetSpeedTo1x = true)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

            CurrentDate = DateTime.ParseExact(
                snapshot.CurrentDateIso,
                "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture).Date;
            DayNumber = Math.Max(1, snapshot.DayNumber);
            InGameSeconds = MathUtil.Clamp(snapshot.InGameSeconds, DayStartSeconds, DayEndSeconds);
            SpeedMultiplier = resetSpeedTo1x ? 1.0d : snapshot.SpeedMultiplier;
            if (!resetSpeedTo1x) SetSpeedMultiplier(SpeedMultiplier);
            IsPaused = snapshot.IsPaused;
            MarketOpenedToday = snapshot.MarketOpenedToday;
            MarketClosedToday = snapshot.MarketClosedToday;
            NextPricingTickSeconds = snapshot.NextPricingTickSeconds;
            LastRecordedHour = snapshot.LastRecordedHour;
        }
    }
}
