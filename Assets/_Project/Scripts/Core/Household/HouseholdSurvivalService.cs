using System;
using System.Collections.Generic;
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
        public event Action<SleepRolloverSummary> OnSleepRolloverCompleted;
        public event Action<RunSummarySnapshot> OnDemoMilestoneReached;
        public event Action<RunSummarySnapshot> OnRunOutcomeChanged;
        public event Action<ShopItemDefinition> OnShopItemPurchased;
        public event Action<FamilyMember, int> OnFamilyTimeCompleted;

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
            double portfolioMarketValue)
        {
            _survivalState.ResetDailyCounters();

            int effectiveDecay = Math.Max(0, _settings.DailyMoodDecay - GetTotalComfortDecayReduction());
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

            // 25th of Month: 4% Monthly Loan EMI (GDD v2.0 §7.1)
            if (newDate.Day == 25 && _financials.OutstandingLoan > 0.0d)
            {
                emiEvent = ProcessMonthlyEmi(newDate);
                OnEmiProcessed?.Invoke(emiEvent);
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
                _survivalState.DefeatReason);

            OnSleepRolloverCompleted?.Invoke(summary);
            return summary;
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

        private MonthlyEmiEvent ProcessMonthlyEmi(DateTime date)
        {
            double emiAmount = MathUtil.Round2(_financials.OutstandingLoan * _settings.MonthlyLoanInterestRate);

            if (_financials.AvailableCash + 1e-9d >= emiAmount)
            {
                _financials.AvailableCash -= emiAmount;
                _financials.TotalEmiPaidUsd += emiAmount;
                if (_financials.OverdueEmiAmount <= 0.0d)
                {
                    _financials.MissedEmiCount = 0;
                }
                return new MonthlyEmiEvent(date, emiAmount, _financials.OutstandingLoan, true, _financials.OverdueEmiAmount, _financials.MissedEmiCount, 0);
            }

            _financials.OverdueEmiAmount += emiAmount;
            _financials.MissedEmiCount++;
            int penalty = Math.Max(0, _settings.MissedEmiMoodPenalty);
            if (penalty > 0)
            {
                _familyMood.ApplyBoost(-penalty);
            }
            return new MonthlyEmiEvent(date, emiAmount, _financials.OutstandingLoan, false, _financials.OverdueEmiAmount, _financials.MissedEmiCount, penalty);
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
