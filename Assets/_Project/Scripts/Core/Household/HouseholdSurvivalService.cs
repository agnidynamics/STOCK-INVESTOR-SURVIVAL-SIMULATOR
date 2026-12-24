using System;
using System.Collections.Generic;
using StockSim.Core.Clock;
using StockSim.Core.Market;
using StockSim.Core.Portfolio;

namespace StockSim.Core.Household
{
    /// <summary>
    /// Pure C# household survival engine managing daily mood decay, monthly bills (5th),
    /// 4% monthly loan EMI (25th), principal repayment, family time caps, shop purchases,
    /// and demo/victory/defeat outcome evaluation. Zero UnityEngine references.
    /// </summary>
    public sealed class HouseholdSurvivalService
    {
        private readonly MarketBalanceSettings _settings;
        private readonly HouseholdFinancialState _financials;
        private readonly FamilyMoodState _familyMood;
        private readonly HouseholdSurvivalState _survivalState;
        private readonly IRandomSource _rng;
        private readonly List<ShopItemDefinition> _catalog;
        private readonly Dictionary<string, ShopItemDefinition> _catalogById;

        public IReadOnlyList<ShopItemDefinition> Catalog => _catalog;

        public event Action<MonthlyBillEvent> OnBillProcessed;
        public event Action<MonthlyEmiEvent> OnEmiProcessed;
        public event Action<MonthlyLoanPaymentDueEvent> OnMonthlyLoanPaymentDue;
        public event Action<MonthlyLoanPaymentResult> OnMonthlyLoanPaymentResolved;
        public event Action<SleepRolloverSummary> OnSleepRolloverCompleted;
        public event Action<RunSummarySnapshot> OnDemoMilestoneReached;
        public event Action<RunSummarySnapshot> OnRunOutcomeChanged;
        public event Action<ShopItemDefinition> OnShopItemPurchased;
        public event Action<FamilyMember, int> OnFamilyTimeCompleted;
        public event Action<int> OnEveningFamilyTimeCompleted;
        public event Action<WeekendOutingResult> OnWeekendOutingCompleted;
        public event Action<DaughterInterruptionEvent> OnDaughterInterruptionTriggered;
        public event Action<DaughterInterruptionResolutionResult> OnDaughterInterruptionResolved;

        public static IReadOnlyList<WeekendOutingDefinition> GetAllOutingDefinitions()
        {
            return new[]
            {
                GetOutingDefinition(WeekendOutingTier.ParkAndIceCream),
                GetOutingDefinition(WeekendOutingTier.MovieAndDinner),
                GetOutingDefinition(WeekendOutingTier.ShoppingMallAndTreat)
            };
        }

        public static WeekendOutingDefinition GetOutingDefinition(WeekendOutingTier tier)
        {
            switch (tier)
            {
                case WeekendOutingTier.MovieAndDinner:
                    return new WeekendOutingDefinition(
                        WeekendOutingTier.MovieAndDinner,
                        "Movie & Dinner",
                        "Family matinee movie followed by a warm sit-down dinner together.",
                        110.00d,
                        fatherBoost: 12,
                        wifeBoost: 16,
                        daughterBoost: 15);
                case WeekendOutingTier.ShoppingMallAndTreat:
                    return new WeekendOutingDefinition(
                        WeekendOutingTier.ShoppingMallAndTreat,
                        "Shopping Mall & Treat",
                        "A joyful weekend shopping trip with new outfits and favorite treats.",
                        220.00d,
                        fatherBoost: 16,
                        wifeBoost: 22,
                        daughterBoost: 22);
                case WeekendOutingTier.ParkAndIceCream:
                default:
                    return new WeekendOutingDefinition(
                        WeekendOutingTier.ParkAndIceCream,
                        "Park & Ice Cream",
                        "A sunny afternoon walk at the park with cones for the whole family.",
                        40.00d,
                        fatherBoost: 8,
                        wifeBoost: 10,
                        daughterBoost: 12);
            }
        }

        public HouseholdSurvivalService(
            MarketBalanceSettings settings,
            HouseholdFinancialState financials,
            FamilyMoodState familyMood,
            HouseholdSurvivalState survivalState,
            IRandomSource rng,
            IReadOnlyList<ShopItemDefinition> shopCatalog = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _financials = financials ?? throw new ArgumentNullException(nameof(financials));
            _familyMood = familyMood ?? throw new ArgumentNullException(nameof(familyMood));
            _survivalState = survivalState ?? throw new ArgumentNullException(nameof(survivalState));
            _rng = rng ?? new SeededRandomSource();

            _catalog = new List<ShopItemDefinition>();
            _catalogById = new Dictionary<string, ShopItemDefinition>(StringComparer.Ordinal);

            IReadOnlyList<ShopItemDefinition> source = (shopCatalog != null && shopCatalog.Count > 0)
                ? shopCatalog
                : CreateDefaultStarterCatalog();

            for (int i = 0; i < source.Count; i++)
            {
                ShopItemDefinition item = source[i];
                if (item == null || string.IsNullOrEmpty(item.ItemId)) continue;
                if (_catalogById.ContainsKey(item.ItemId)) continue;
                _catalog.Add(item);
                _catalogById[item.ItemId] = item;
            }
        }

        public static List<ShopItemDefinition> CreateDefaultStarterCatalog()
        {
            return new List<ShopItemDefinition>
            {
                new ShopItemDefinition(
                    "gift_daughter_stickers",
                    "Sticker & Coloring Pack",
                    "Colorful stickers and activity pages to brighten your daughter's day.",
                    ShopItemCategory.GiftDaughter,
                    15.00d,
                    isOneTime: false,
                    fatherMoodBoost: 0,
                    wifeMoodBoost: 0,
                    daughterMoodBoost: 6,
                    dailyMoodDecayReduction: 0),
                new ShopItemDefinition(
                    "gift_daughter_plush",
                    "Plush Teddy Bear",
                    "A soft bedtime teddy bear your daughter will love carrying around.",
                    ShopItemCategory.GiftDaughter,
                    35.00d,
                    isOneTime: false,
                    fatherMoodBoost: 2,
                    wifeMoodBoost: 0,
                    daughterMoodBoost: 12,
                    dailyMoodDecayReduction: 0),
                new ShopItemDefinition(
                    "gift_wife_flowers",
                    "Fresh Bouquet of Flowers",
                    "A bright seasonal bouquet to remind your wife how much you care.",
                    ShopItemCategory.GiftWife,
                    30.00d,
                    isOneTime: false,
                    fatherMoodBoost: 2,
                    wifeMoodBoost: 10,
                    daughterMoodBoost: 0,
                    dailyMoodDecayReduction: 0),
                new ShopItemDefinition(
                    "gift_wife_dinner",
                    "Home-Cooked Date Night Box",
                    "Ingredients and dessert for a cozy family dinner together.",
                    ShopItemCategory.GiftWife,
                    60.00d,
                    isOneTime: false,
                    fatherMoodBoost: 5,
                    wifeMoodBoost: 15,
                    daughterMoodBoost: 4,
                    dailyMoodDecayReduction: 0),
                new ShopItemDefinition(
                    "upgrade_reading_lamp",
                    "Warm Living Room Lamp",
                    "Soft ambient lighting that makes evenings at home more comforting.",
                    ShopItemCategory.HomeUpgrade,
                    120.00d,
                    isOneTime: true,
                    fatherMoodBoost: 5,
                    wifeMoodBoost: 5,
                    daughterMoodBoost: 5,
                    dailyMoodDecayReduction: 1),
                new ShopItemDefinition(
                    "upgrade_board_games",
                    "Family Board Game Collection",
                    "Classic tabletop games for laughter-filled family evenings.",
                    ShopItemCategory.HomeUpgrade,
                    180.00d,
                    isOneTime: true,
                    fatherMoodBoost: 6,
                    wifeMoodBoost: 8,
                    daughterMoodBoost: 10,
                    dailyMoodDecayReduction: 1),
                new ShopItemDefinition(
                    "upgrade_smart_tv",
                    "43\" Family Smart TV",
                    "A crisp living room screen for weekend movie nights together.",
                    ShopItemCategory.HomeUpgrade,
                    450.00d,
                    isOneTime: true,
                    fatherMoodBoost: 8,
                    wifeMoodBoost: 10,
                    daughterMoodBoost: 12,
                    dailyMoodDecayReduction: 1)
            };
        }

        public ShopItemDefinition GetShopItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            return _catalogById.TryGetValue(itemId, out ShopItemDefinition item) ? item : null;
        }

        public int GetTotalComfortDecayReduction()
        {
            int reduction = 0;
            for (int i = 0; i < _catalog.Count; i++)
            {
                ShopItemDefinition item = _catalog[i];
                if (item.Category == ShopItemCategory.HomeUpgrade && _survivalState.OwnsItem(item.ItemId))
                {
                    reduction += item.DailyMoodDecayReduction;
                }
            }
            return reduction;
        }

        public int GetOwnedUpgradesCount()
        {
            int count = 0;
            for (int i = 0; i < _catalog.Count; i++)
            {
                ShopItemDefinition item = _catalog[i];
                if (item.Category == ShopItemCategory.HomeUpgrade && _survivalState.OwnsItem(item.ItemId))
                {
                    count++;
                }
            }
            return count;
        }

        public SleepRolloverSummary ProcessNewMorning(
            DateTime newDate,
            int newDayNumber,
            bool wasAutoSleep,
            DividendPayoutSummary dividends,
            double portfolioMarketValue,
            bool skipMoodDecay = false)
        {
            _survivalState.ResetDailyCounters();

            int effectiveDecay = skipMoodDecay
                ? 0
                : Math.Max(0, _settings.DailyMoodDecay - GetTotalComfortDecayReduction());
            if (effectiveDecay > 0)
            {
                _familyMood.ApplyBoost(-effectiveDecay);
            }

            if (dividends != null && dividends.TotalPayoutUsd > 0.0d)
            {
                _financials.TotalDividendsEarnedUsd += dividends.TotalPayoutUsd;
            }

            bool triggeredDemoMilestone = false;
            MonthlyBillEvent billEvent = null;
            MonthlyEmiEvent emiEvent = null;
            MonthlyLoanPaymentDueEvent loanPaymentDueEvent = null;

            // 1st of Month (after Day 1): Month-1 Demo Milestone (non-blocking so sim continues cleanly)
            if (newDate.Day == 1 && newDayNumber > 1 && !_survivalState.DemoMilestoneReached)
            {
                _survivalState.DemoMilestoneReached = true;
                triggeredDemoMilestone = true;

                if (_survivalState.RunOutcome == RunOutcomeState.Active)
                {
                    _survivalState.RunOutcome = RunOutcomeState.DemoCompleted;
                }

                RunSummarySnapshot milestoneSnap = BuildRunSummary(newDate, newDayNumber, portfolioMarketValue);
                OnDemoMilestoneReached?.Invoke(milestoneSnap);
                if (_survivalState.RunOutcome == RunOutcomeState.DemoCompleted)
                {
                    OnRunOutcomeChanged?.Invoke(milestoneSnap);
                }
            }

            // 5th of Month: Monthly Household Bill (GDD v2.0 §8.1)
            if (newDate.Day == 5)
            {
                billEvent = ProcessMonthlyBill(newDate);
                OnBillProcessed?.Invoke(billEvent);
            }

            // 25th of Month: Interactive Monthly Loan Payment Modal (SDD v1.4 §8.2 — no silent auto-deduction)
            if (newDate.Day == 25 && _financials.OutstandingLoan > 0.0d)
            {
                double minEmi = MathUtil.Round2(_financials.OutstandingLoan * _settings.MonthlyLoanInterestRate);
                _survivalState.IsMonthlyLoanPaymentDue = true;
                _survivalState.PendingLoanMinimumEmi = minEmi;
                loanPaymentDueEvent = new MonthlyLoanPaymentDueEvent(
                    newDate,
                    _financials.OutstandingLoan,
                    minEmi,
                    _settings.MonthlyLoanInterestRate,
                    _financials.MissedEmiCount,
                    _settings.MaxMissedEmisBeforeDefeat);
                OnMonthlyLoanPaymentDue?.Invoke(loanPaymentDueEvent);
            }

            EvaluateDefeatConditions(newDate, newDayNumber, portfolioMarketValue);

            var summary = new SleepRolloverSummary(
                newDate,
                newDayNumber,
                wasAutoSleep,
                effectiveDecay,
                dividends,
                billEvent,
                emiEvent,
                triggeredDemoMilestone,
                _survivalState.RunOutcome,
                _survivalState.DefeatReason,
                loanPaymentDueEvent);

            OnSleepRolloverCompleted?.Invoke(summary);
            return summary;
        }

        public MonthlyLoanPaymentResult ConfirmMonthlyLoanPayment(
            double paymentAmount,
            DateTime currentDate,
            int dayNumber,
            double portfolioMarketValue)
        {
            if (!_survivalState.IsMonthlyLoanPaymentDue || _survivalState.PendingLoanMinimumEmi <= 0.0d)
            {
                return new MonthlyLoanPaymentResult(false, false, "No monthly loan payment is currently due.");
            }

            double minEmi = MathUtil.Round2(_survivalState.PendingLoanMinimumEmi);
            double rounded = MathUtil.Round2(paymentAmount);
            if (_financials.AvailableCash + 1e-9d < minEmi)
            {
                return new MonthlyLoanPaymentResult(
                    false,
                    false,
                    $"Not enough cash for Minimum EMI (${minEmi:N2}).");
            }
            if (rounded + 1e-9d < minEmi)
            {
                return new MonthlyLoanPaymentResult(
                    false,
                    false,
                    $"Payment must be at least the Minimum EMI (${minEmi:N2}).");
            }
            if (rounded > _financials.AvailableCash + 1e-9d)
            {
                return new MonthlyLoanPaymentResult(
                    false,
                    false,
                    $"Insufficient cash to pay ${rounded:N2}.");
            }

            double maxPayoff = MathUtil.Round2(_financials.OutstandingLoan + minEmi);
            double applied = MathUtil.Round2(Math.Min(rounded, maxPayoff));
            double interestCovered = MathUtil.Round2(Math.Min(applied, minEmi));
            double extraPrincipal = MathUtil.Round2(Math.Min(_financials.OutstandingLoan, Math.Max(0.0d, applied - interestCovered)));

            _financials.AvailableCash = MathUtil.Round2(_financials.AvailableCash - applied);
            _financials.TotalEmiPaidUsd += interestCovered;
            _financials.OutstandingLoan = MathUtil.Round2(Math.Max(0.0d, _financials.OutstandingLoan - extraPrincipal));
            _financials.TotalLoanPrincipalRepaidUsd += extraPrincipal;
            _financials.MissedEmiCount = 0;
            _financials.OverdueEmiAmount = 0.0d;
            _survivalState.IsMonthlyLoanPaymentDue = false;
            _survivalState.PendingLoanMinimumEmi = 0.0d;

            if (_financials.OutstandingLoan <= 0.001d)
            {
                _financials.OutstandingLoan = 0.0d;
                _survivalState.RunOutcome = RunOutcomeState.VictoryLoanPaidOff;
                _survivalState.DefeatReason = DefeatReason.None;
                OnRunOutcomeChanged?.Invoke(BuildRunSummary(currentDate, dayNumber, portfolioMarketValue));
            }

            var emiEvent = new MonthlyEmiEvent(
                currentDate,
                interestCovered,
                _financials.OutstandingLoan,
                paid: true,
                overdueTotalUsd: 0.0d,
                consecutiveMissedEmis: 0,
                moodPenaltyApplied: 0);
            OnEmiProcessed?.Invoke(emiEvent);

            string msg = _financials.OutstandingLoan <= 0.0d
                ? $"Paid ${applied:N2} (${interestCovered:N2} interest + ${extraPrincipal:N2} principal). Medical loan fully paid off!"
                : (extraPrincipal > 0.0d
                    ? $"Paid ${applied:N2} (${interestCovered:N2} EMI interest + ${extraPrincipal:N2} extra principal). Remaining loan: ${_financials.OutstandingLoan:N2}."
                    : $"Paid Minimum EMI of ${interestCovered:N2}. Remaining loan: ${_financials.OutstandingLoan:N2}.");

            var result = new MonthlyLoanPaymentResult(
                true,
                false,
                msg,
                totalPaidUsd: applied,
                interestPaidUsd: interestCovered,
                extraPrincipalPaidUsd: extraPrincipal,
                capitalizedInterestUsd: 0.0d,
                newCashUsd: _financials.AvailableCash,
                newRemainingLoanUsd: _financials.OutstandingLoan,
                consecutiveMissedEmis: 0,
                runOutcome: _survivalState.RunOutcome,
                defeatReason: _survivalState.DefeatReason);
            OnMonthlyLoanPaymentResolved?.Invoke(result);
            return result;
        }

        public MonthlyLoanPaymentResult DeferMonthlyLoanPayment(
            DateTime currentDate,
            int dayNumber,
            double portfolioMarketValue)
        {
            if (!_survivalState.IsMonthlyLoanPaymentDue || _survivalState.PendingLoanMinimumEmi <= 0.0d)
            {
                return new MonthlyLoanPaymentResult(false, true, "No monthly loan payment is currently due.");
            }

            double unpaidInterest = MathUtil.Round2(_survivalState.PendingLoanMinimumEmi);
            _financials.OutstandingLoan = MathUtil.Round2(_financials.OutstandingLoan + unpaidInterest);
            _financials.MissedEmiCount++;
            _survivalState.IsMonthlyLoanPaymentDue = false;
            _survivalState.PendingLoanMinimumEmi = 0.0d;

            EvaluateDefeatConditions(currentDate, dayNumber, portfolioMarketValue);

            var emiEvent = new MonthlyEmiEvent(
                currentDate,
                unpaidInterest,
                _financials.OutstandingLoan,
                paid: false,
                overdueTotalUsd: _financials.OverdueEmiAmount,
                consecutiveMissedEmis: _financials.MissedEmiCount,
                moodPenaltyApplied: 0);
            OnEmiProcessed?.Invoke(emiEvent);

            string msg = _survivalState.RunOutcome == RunOutcomeState.Defeat && _survivalState.DefeatReason == DefeatReason.LoanDefault
                ? $"Deferred ${unpaidInterest:N2} interest. Missed EMI {_financials.MissedEmiCount}/{_settings.MaxMissedEmisBeforeDefeat} - Loan Default!"
                : $"Deferred payment. Added ${unpaidInterest:N2} unpaid interest to loan (Missed EMI {_financials.MissedEmiCount}/{_settings.MaxMissedEmisBeforeDefeat}).";

            var result = new MonthlyLoanPaymentResult(
                true,
                true,
                msg,
                totalPaidUsd: 0.0d,
                interestPaidUsd: 0.0d,
                extraPrincipalPaidUsd: 0.0d,
                capitalizedInterestUsd: unpaidInterest,
                newCashUsd: _financials.AvailableCash,
                newRemainingLoanUsd: _financials.OutstandingLoan,
                consecutiveMissedEmis: _financials.MissedEmiCount,
                runOutcome: _survivalState.RunOutcome,
                defeatReason: _survivalState.DefeatReason);
            OnMonthlyLoanPaymentResolved?.Invoke(result);
            return result;
        }

        public HouseholdActionResult PayOverdueBill()
        {
            double overdue = _financials.OverdueBillAmount;
            if (overdue <= 0.0d)
            {
                return new HouseholdActionResult(false, "No overdue household bill to pay.");
            }
            if (_financials.AvailableCash + 1e-9d < overdue)
            {
                return new HouseholdActionResult(false, $"Insufficient cash to pay overdue bill (${overdue:N2}).", overdue);
            }

            _financials.AvailableCash -= overdue;
            _financials.TotalBillsPaidUsd += overdue;
            _financials.OverdueBillAmount = 0.0d;
            _financials.MissedBillCount = 0;
            return new HouseholdActionResult(true, $"Paid overdue household bill (${overdue:N2}).", overdue);
        }

        public HouseholdActionResult PayOverdueEmi()
        {
            double overdue = _financials.OverdueEmiAmount;
            if (overdue <= 0.0d)
            {
                return new HouseholdActionResult(false, "No overdue loan EMI to pay.");
            }
            if (_financials.AvailableCash + 1e-9d < overdue)
            {
                return new HouseholdActionResult(false, $"Insufficient cash to pay overdue EMI (${overdue:N2}).", overdue);
            }

            _financials.AvailableCash -= overdue;
            _financials.TotalEmiPaidUsd += overdue;
            _financials.OverdueEmiAmount = 0.0d;
            _financials.MissedEmiCount = 0;
            return new HouseholdActionResult(true, $"Paid overdue loan EMI (${overdue:N2}).", overdue);
        }

        public HouseholdActionResult RepayLoanPrincipal(
            double amount,
            DateTime currentDate,
            int dayNumber,
            double portfolioMarketValue)
        {
            double rounded = MathUtil.Round2(amount);
            if (rounded <= 0.0d)
            {
                return new HouseholdActionResult(false, "Repayment amount must be greater than $0.00.");
            }
            if (_financials.OutstandingLoan <= 0.0d)
            {
                return new HouseholdActionResult(false, "Loan is already paid off.");
            }
            if (rounded > _financials.OutstandingLoan + 1e-9d)
            {
                return new HouseholdActionResult(
                    false,
                    $"Amount exceeds remaining loan (${_financials.OutstandingLoan:N2}).",
                    rounded);
            }
            if (rounded > _financials.AvailableCash + 1e-9d)
            {
                return new HouseholdActionResult(
                    false,
                    $"Insufficient cash to repay ${rounded:N2}.",
                    rounded);
            }

            double applied = Math.Min(rounded, _financials.OutstandingLoan);
            _financials.AvailableCash -= applied;
            _financials.OutstandingLoan = MathUtil.Round2(_financials.OutstandingLoan - applied);
            _financials.TotalLoanPrincipalRepaidUsd += applied;

            if (_financials.OutstandingLoan <= 0.001d)
            {
                _financials.OutstandingLoan = 0.0d;
                _survivalState.RunOutcome = RunOutcomeState.VictoryLoanPaidOff;
                _survivalState.DefeatReason = DefeatReason.None;
                OnRunOutcomeChanged?.Invoke(BuildRunSummary(currentDate, dayNumber, portfolioMarketValue));
                return new HouseholdActionResult(true, $"Paid final ${applied:N2}. Medical loan fully paid off!", applied);
            }

            return new HouseholdActionResult(
                true,
                $"Repaid ${applied:N2} toward loan principal. Remaining: ${_financials.OutstandingLoan:N2}.",
                applied);
        }

        public HouseholdActionResult CanSpendFamilyTime(FamilyMember target)
        {
            int used = _survivalState.GetFamilyTimeUsesToday(target);
            if (used >= _settings.MaxFamilyTimePerMemberPerDay)
            {
                return new HouseholdActionResult(
                    false,
                    $"Already spent quality time with {target} today. Try again tomorrow.");
            }
            return new HouseholdActionResult(true, "Available.");
        }

        public HouseholdActionResult RecordFamilyTime(FamilyMember target)
        {
            HouseholdActionResult check = CanSpendFamilyTime(target);
            if (!check.Success)
            {
                return check;
            }

            _survivalState.IncrementFamilyTimeUse(target);
            int boost = Math.Max(0, _settings.FamilyMoodBoostOnPassTime);

            _familyMood.ApplyDelta(target, boost);
            if (target != FamilyMember.Father)
            {
                _familyMood.ApplyDelta(FamilyMember.Father, boost);
            }

            OnFamilyTimeCompleted?.Invoke(target, boost);
            return new HouseholdActionResult(true, $"Spent quality time with {target} (+{boost} mood).");
        }

        public static bool IsLiveTradingHours(bool isWeekday, double inGameSeconds)
        {
            return isWeekday
                && inGameSeconds >= GameClock.MarketOpenSeconds - 1e-7d
                && inGameSeconds < GameClock.MarketCloseSeconds - 1e-7d;
        }

        public int GetQualityTimeDurationMinutes(bool isWeekday, double inGameSeconds)
        {
            int hours = IsLiveTradingHours(isWeekday, inGameSeconds)
                ? Math.Max(1, _settings.QualityTimeTradingHours)
                : Math.Max(1, _settings.QualityTimeNonTradingHours);
            return hours * 60;
        }

        public HouseholdActionResult CanSpendTimeWithWife(double currentInGameSeconds)
        {
            if (_survivalState.DailyQualityTimeUsed || _survivalState.WifeUsesToday >= _settings.MaxFamilyTimePerMemberPerDay)
            {
                return new HouseholdActionResult(false, "Already spent quality time today - try tomorrow");
            }
            return new HouseholdActionResult(true, "Available.");
        }

        public HouseholdActionResult RecordSpendTimeWithWife(double currentInGameSeconds)
        {
            return RecordSpendTimeWithWife(isWeekday: true, currentInGameSeconds);
        }

        public HouseholdActionResult RecordSpendTimeWithWife(bool isWeekday, double currentInGameSeconds)
        {
            HouseholdActionResult check = CanSpendTimeWithWife(currentInGameSeconds);
            if (!check.Success) return check;

            int mins = GetQualityTimeDurationMinutes(isWeekday, currentInGameSeconds);
            string durLabel = mins <= 60 ? "1 hr" : $"{mins / 60} hrs";
            bool isAfter4PM = currentInGameSeconds >= GameClock.MarketCloseSeconds - 1e-7d;
            _survivalState.IncrementFamilyTimeUse(FamilyMember.Wife);
            _survivalState.DailyQualityTimeUsed = true;
            if (isAfter4PM)
            {
                _survivalState.EveningQualityTimeSlotUsed = true;
            }

            int wifeBoost = Math.Max(0, _settings.SpendTimeWithWifeMoodBoost);
            int fatherBoost = Math.Max(0, _settings.SpendTimeWithWifeFatherBoost);
            _familyMood.ApplyDelta(FamilyMember.Wife, wifeBoost);
            _familyMood.ApplyDelta(FamilyMember.Father, fatherBoost);
            OnFamilyTimeCompleted?.Invoke(FamilyMember.Wife, wifeBoost);
            return new HouseholdActionResult(true, $"Spent {durLabel} with Wife (+{wifeBoost} Wife, +{fatherBoost} Father).");
        }

        public int GetPlayWithDaughterDurationMinutes(double currentInGameSeconds)
        {
            return GetQualityTimeDurationMinutes(isWeekday: true, currentInGameSeconds);
        }

        public HouseholdActionResult CanPlayWithDaughter(double currentInGameSeconds)
        {
            if (_survivalState.DailyQualityTimeUsed || _survivalState.DaughterUsesToday >= _settings.MaxFamilyTimePerMemberPerDay)
            {
                return new HouseholdActionResult(false, "Already spent quality time today - try tomorrow");
            }
            return new HouseholdActionResult(true, "Available.");
        }

        public HouseholdActionResult RecordPlayWithDaughter(double currentInGameSeconds)
        {
            return RecordPlayWithDaughter(isWeekday: true, currentInGameSeconds);
        }

        public HouseholdActionResult RecordPlayWithDaughter(bool isWeekday, double currentInGameSeconds)
        {
            HouseholdActionResult check = CanPlayWithDaughter(currentInGameSeconds);
            if (!check.Success) return check;

            int mins = GetQualityTimeDurationMinutes(isWeekday, currentInGameSeconds);
            string durLabel = mins <= 60 ? "1 hr" : $"{mins / 60} hrs";
            bool isAfter4PM = currentInGameSeconds >= GameClock.MarketCloseSeconds - 1e-7d;
            _survivalState.IncrementFamilyTimeUse(FamilyMember.Daughter);
            _survivalState.DailyQualityTimeUsed = true;
            if (isAfter4PM)
            {
                _survivalState.EveningQualityTimeSlotUsed = true;
            }

            int daughterBoost = Math.Max(0, _settings.PlayWithDaughterMoodBoost);
            int fatherBoost = Math.Max(0, _settings.PlayWithDaughterFatherBoost);
            _familyMood.ApplyDelta(FamilyMember.Daughter, daughterBoost);
            _familyMood.ApplyDelta(FamilyMember.Father, fatherBoost);
            OnFamilyTimeCompleted?.Invoke(FamilyMember.Daughter, daughterBoost);
            return new HouseholdActionResult(true, $"Played {durLabel} with Daughter (+{daughterBoost} Daughter, +{fatherBoost} Father).");
        }

        public HouseholdActionResult CanBookEveningFamilyTime(bool isWeekday, double currentInGameSeconds)
        {
            if (!isWeekday)
            {
                return new HouseholdActionResult(false, "Evening Family Time is for weekdays. Try a Weekend Outing today!");
            }
            if (_survivalState.EveningFamilyTimeCompletedToday)
            {
                return new HouseholdActionResult(false, "Evening Family Time already completed today.");
            }
            if (_survivalState.EveningFamilyTimeBooked)
            {
                return new HouseholdActionResult(false, "Evening Family Time (5:00 PM - 11:00 PM) is already booked.");
            }
            if (currentInGameSeconds >= _settings.EveningFamilyTimeCutoffSeconds - 1e-7d)
            {
                return new HouseholdActionResult(false, "Cutoff passed (4:30 PM). Must be booked before 4:30 PM.");
            }
            return new HouseholdActionResult(true, "Available until 4:30 PM.");
        }

        public HouseholdActionResult BookEveningFamilyTime(bool isWeekday, double currentInGameSeconds)
        {
            HouseholdActionResult check = CanBookEveningFamilyTime(isWeekday, currentInGameSeconds);
            if (!check.Success) return check;

            _survivalState.EveningFamilyTimeBooked = true;
            return new HouseholdActionResult(true, "Booked Evening Family Time (5:00 PM - 11:00 PM).");
        }

        public int ExecuteBookedEveningFamilyTime()
        {
            if (!_survivalState.EveningFamilyTimeBooked && _survivalState.EveningFamilyTimeCompletedToday)
            {
                return 0;
            }

            _survivalState.EveningFamilyTimeBooked = false;
            _survivalState.EveningFamilyTimeCompletedToday = true;

            int minBoost = Math.Max(1, _settings.EveningFamilyTimeMinBoost);
            int maxBoost = Math.Max(minBoost, _settings.EveningFamilyTimeMaxBoost);
            int boost = _rng.NextInt(minBoost, maxBoost + 1);
            _familyMood.ApplyBoost(boost);
            OnEveningFamilyTimeCompleted?.Invoke(boost);
            return boost;
        }

        public WeekendOutingResult CanTakeWeekendOuting(WeekendOutingTier tier, bool isWeekend)
        {
            WeekendOutingDefinition def = GetOutingDefinition(tier);
            if (!isWeekend)
            {
                return new WeekendOutingResult(false, "Weekend Outings are only available on Saturday and Sunday.", tier, def.CostUsd);
            }
            if (_financials.AvailableCash + 1e-9d < def.CostUsd)
            {
                return new WeekendOutingResult(false, $"Insufficient cash for {def.DisplayName} (${def.CostUsd:N0}).", tier, def.CostUsd);
            }
            return new WeekendOutingResult(true, "Available.", tier, def.CostUsd, def.FatherBoost, def.WifeBoost, def.DaughterBoost);
        }

        public WeekendOutingResult ExecuteWeekendOuting(WeekendOutingTier tier, bool isWeekend, int photoPoolCount = 3)
        {
            WeekendOutingResult check = CanTakeWeekendOuting(tier, isWeekend);
            if (!check.Success) return check;

            WeekendOutingDefinition def = GetOutingDefinition(tier);
            _financials.AvailableCash -= def.CostUsd;
            _familyMood.ApplyDeltaAll(def.FatherBoost, def.WifeBoost, def.DaughterBoost);
            int photoIdx = _survivalState.PickNextOutingPhotoIndex(tier, Math.Max(1, photoPoolCount), _rng);

            var result = new WeekendOutingResult(
                true,
                $"Enjoyed {def.DisplayName}! (+{def.FatherBoost} Father, +{def.WifeBoost} Wife, +{def.DaughterBoost} Daughter)",
                tier,
                def.CostUsd,
                def.FatherBoost,
                def.WifeBoost,
                def.DaughterBoost,
                photoIdx);

            OnWeekendOutingCompleted?.Invoke(result);
            return result;
        }

        public DaughterInterruptionEvent TryEvaluateDaughterInterruption(int currentDay, double currentInGameSeconds, bool isWeekday)
        {
            if (_survivalState.RunOutcome == RunOutcomeState.VictoryLoanPaidOff
                || _survivalState.RunOutcome == RunOutcomeState.Defeat)
            {
                return null;
            }
            if (_survivalState.DaughterInterruptionPending)
            {
                return null;
            }
            if (_familyMood.Daughter >= _settings.DaughterInterruptMoodThreshold)
            {
                return null;
            }
            if (_survivalState.IsDaughterCalmed(currentDay, currentInGameSeconds))
            {
                return null;
            }
            if (currentInGameSeconds < GameClock.DayStartSeconds - 1e-7d
                || currentInGameSeconds >= GameClock.DayEndSeconds - 300.0d)
            {
                return null;
            }
            if (_survivalState.DaughterNextInterruptAtSeconds >= 0.0d
                && currentInGameSeconds < _survivalState.DaughterNextInterruptAtSeconds - 1e-7d)
            {
                return null;
            }

            _survivalState.DaughterInterruptionPending = true;
            _survivalState.DaughterNextInterruptAtSeconds = currentInGameSeconds
                + Math.Max(5, _settings.DaughterInterruptRepeatMinutes) * 60.0d;

            var evt = new DaughterInterruptionEvent(
                _familyMood.Daughter,
                currentDay,
                currentInGameSeconds,
                "Daddy, can we play? Or can you buy me a toy?");
            OnDaughterInterruptionTriggered?.Invoke(evt);
            return evt;
        }

        public DaughterInterruptionResolutionResult CanResolveDaughterInterruption(DaughterInterruptionChoice choice)
        {
            if (choice == DaughterInterruptionChoice.BuyToy)
            {
                double cost = MathUtil.Round2(_settings.DaughterToyCostUsd);
                if (_financials.AvailableCash + 1e-9d < cost)
                {
                    return new DaughterInterruptionResolutionResult(false, "Not enough cash", choice, cost);
                }
            }
            return new DaughterInterruptionResolutionResult(true, "Available", choice);
        }

        public DaughterInterruptionResolutionResult ApplyDaughterInterruptionChoice(
            DaughterInterruptionChoice choice,
            int currentDay,
            double currentInGameSeconds)
        {
            DaughterInterruptionResolutionResult guard = CanResolveDaughterInterruption(choice);
            if (!guard.Success)
            {
                return guard;
            }

            double cost = 0.0d;
            int minutes = 0;
            int moodDelta = 0;
            double calmHours = 2.0d;
            string message;

            switch (choice)
            {
                case DaughterInterruptionChoice.BuyToy:
                    cost = MathUtil.Round2(_settings.DaughterToyCostUsd);
                    minutes = 0;
                    moodDelta = Math.Max(0, _settings.DaughterToyMoodBoost);
                    calmHours = Math.Max(2.0d, _settings.DaughterToyCalmHours);
                    _financials.AvailableCash -= cost;
                    _familyMood.ApplyDelta(FamilyMember.Daughter, moodDelta);
                    message = $"Bought Daughter a toy (-${cost:N2}, +{moodDelta} mood, calm {calmHours:0}h).";
                    break;

                case DaughterInterruptionChoice.Hug:
                    cost = 0.0d;
                    minutes = Math.Max(1, _settings.DaughterHugTimeMinutes);
                    moodDelta = _settings.DaughterHugMoodBoost;
                    calmHours = Math.Max(0.5d, _settings.DaughterHugCalmHours);
                    if (moodDelta != 0) _familyMood.ApplyDelta(FamilyMember.Daughter, moodDelta);
                    message = $"Hugged Daughter ({minutes} min, calm {calmHours:0}h).";
                    break;

                case DaughterInterruptionChoice.Play:
                default:
                    cost = 0.0d;
                    minutes = Math.Max(15, _settings.DaughterPlayInterruptTimeMinutes);
                    moodDelta = Math.Max(0, _settings.DaughterPlayInterruptMoodBoost);
                    calmHours = Math.Max(2.0d, _settings.DaughterPlayInterruptCalmHours);
                    _familyMood.ApplyDelta(FamilyMember.Daughter, moodDelta);
                    message = $"Played with Daughter ({minutes} min, +{moodDelta} mood, calm {calmHours:0}h).";
                    break;
            }

            _survivalState.SetDaughterCalm(currentDay, currentInGameSeconds, calmHours);
            _survivalState.DaughterInterruptionPending = false;
            _survivalState.DaughterNextInterruptAtSeconds = -1.0d;

            var result = new DaughterInterruptionResolutionResult(true, message, choice, cost, minutes, moodDelta, calmHours);
            OnDaughterInterruptionResolved?.Invoke(result);
            return result;
        }

        public HouseholdActionResult PurchaseShopItem(string itemId)
        {
            ShopItemDefinition item = GetShopItem(itemId);
            if (item == null)
            {
                return new HouseholdActionResult(false, "Shop item not found.");
            }
            if (item.IsOneTime && _survivalState.OwnsItem(item.ItemId))
            {
                return new HouseholdActionResult(false, $"{item.DisplayName} is already owned.");
            }
            if (_financials.AvailableCash + 1e-9d < item.PriceUsd)
            {
                return new HouseholdActionResult(
                    false,
                    $"Insufficient cash for {item.DisplayName} (${item.PriceUsd:N2}).",
                    item.PriceUsd);
            }

            _financials.AvailableCash -= item.PriceUsd;
            if (item.IsOneTime)
            {
                _survivalState.RecordPurchasedItem(item.ItemId);
            }

            _familyMood.ApplyDeltaAll(item.FatherMoodBoost, item.WifeMoodBoost, item.DaughterMoodBoost);
            OnShopItemPurchased?.Invoke(item);
            return new HouseholdActionResult(true, $"Purchased {item.DisplayName} for ${item.PriceUsd:N2}.", item.PriceUsd);
        }

        public RunSummarySnapshot BuildRunSummary(DateTime currentDate, int dayNumber, double portfolioMarketValue)
        {
            return new RunSummarySnapshot(
                _survivalState.RunOutcome,
                _survivalState.DefeatReason,
                currentDate,
                dayNumber,
                _financials.AvailableCash,
                portfolioMarketValue,
                _financials.OutstandingLoan,
                _financials.TotalDividendsEarnedUsd,
                _financials.TotalBillsPaidUsd,
                _financials.TotalEmiPaidUsd,
                _financials.TotalLoanPrincipalRepaidUsd,
                _familyMood.Father,
                _familyMood.Wife,
                _familyMood.Daughter,
                _familyMood.CombinedMood,
                GetOwnedUpgradesCount(),
                _financials.MissedBillCount,
                _financials.MissedEmiCount);
        }

        private MonthlyBillEvent ProcessMonthlyBill(DateTime date)
        {
            double pct = _rng.NextRange(_settings.MonthlyBillPercentMin, _settings.MonthlyBillPercentMax);
            double billAmount = MathUtil.Round2(MathUtil.Clamp(
                _financials.AvailableCash * pct,
                _settings.MonthlyBillMinUsd,
                _settings.MonthlyBillMaxUsd));

            if (_financials.AvailableCash + 1e-9d >= billAmount)
            {
                _financials.AvailableCash -= billAmount;
                _financials.TotalBillsPaidUsd += billAmount;
                if (_financials.OverdueBillAmount <= 0.0d)
                {
                    _financials.MissedBillCount = 0;
                }
                return new MonthlyBillEvent(date, billAmount, true, _financials.OverdueBillAmount, _financials.MissedBillCount, 0);
            }

            _financials.OverdueBillAmount += billAmount;
            _financials.MissedBillCount++;
            int penalty = Math.Max(0, _settings.MissedBillMoodPenalty);
            if (penalty > 0)
            {
                _familyMood.ApplyBoost(-penalty);
            }
            return new MonthlyBillEvent(date, billAmount, false, _financials.OverdueBillAmount, _financials.MissedBillCount, penalty);
        }

        private void EvaluateDefeatConditions(DateTime date, int dayNumber, double portfolioMarketValue)
        {
            if (_survivalState.RunOutcome == RunOutcomeState.VictoryLoanPaidOff
                || _survivalState.RunOutcome == RunOutcomeState.Defeat)
            {
                return;
            }

            DefeatReason reason = DefeatReason.None;
            if (_financials.MissedBillCount >= _settings.MaxMissedBillsBeforeDefeat)
            {
                reason = DefeatReason.Eviction;
            }
            else if (_financials.MissedEmiCount >= _settings.MaxMissedEmisBeforeDefeat)
            {
                reason = DefeatReason.LoanDefault;
            }
            else if (_familyMood.CombinedMood <= _settings.MoodCollapseThreshold)
            {
                reason = DefeatReason.FamilyMoodCollapse;
            }

            if (reason != DefeatReason.None)
            {
                _survivalState.RunOutcome = RunOutcomeState.Defeat;
                _survivalState.DefeatReason = reason;
                OnRunOutcomeChanged?.Invoke(BuildRunSummary(date, dayNumber, portfolioMarketValue));
            }
        }
    }
}
