using System;
using StockSim.Core.Market;

namespace StockSim.Core.Household
{
    public sealed class FamilyMoodState
    {
        private int _father;
        private int _wife;
        private int _daughter;

        public int Father
        {
            get => _father;
            set => _father = ClampMood(value);
        }

        public int Wife
        {
            get => _wife;
            set => _wife = ClampMood(value);
        }

        public int Daughter
        {
            get => _daughter;
            set => _daughter = ClampMood(value);
        }

        public int CombinedMood => (int)Math.Round((_father + _wife + _daughter) / 3.0d, MidpointRounding.AwayFromZero);

        public FamilyMoodState(int initialMood = 75)
        {
            int clamped = ClampMood(initialMood);
            _father = clamped;
            _wife = clamped;
            _daughter = clamped;
        }

        public FamilyMoodState(int father, int wife, int daughter)
        {
            _father = ClampMood(father);
            _wife = ClampMood(wife);
            _daughter = ClampMood(daughter);
        }

        public void ApplyBoost(int delta)
        {
            Father += delta;
            Wife += delta;
            Daughter += delta;
        }

        public int GetMood(FamilyMember member)
        {
            switch (member)
            {
                case FamilyMember.Father: return Father;
                case FamilyMember.Wife: return Wife;
                case FamilyMember.Daughter: return Daughter;
                default: return Father;
            }
        }

        public void ApplyDelta(FamilyMember member, int delta)
        {
            switch (member)
            {
                case FamilyMember.Father:
                    Father += delta;
                    break;
                case FamilyMember.Wife:
                    Wife += delta;
                    break;
                case FamilyMember.Daughter:
                    Daughter += delta;
                    break;
            }
        }

        public void ApplyDeltaAll(int fatherDelta, int wifeDelta, int daughterDelta)
        {
            if (fatherDelta != 0) Father += fatherDelta;
            if (wifeDelta != 0) Wife += wifeDelta;
            if (daughterDelta != 0) Daughter += daughterDelta;
        }

        private static int ClampMood(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }
    }

    public sealed class HouseholdFinancialState
    {
        private double _availableCash;
        private double _outstandingLoan;
        private double _overdueBillAmount;
        private double _overdueEmiAmount;
        private double _totalDividendsEarnedUsd;
        private double _totalBillsPaidUsd;
        private double _totalEmiPaidUsd;
        private double _totalLoanPrincipalRepaidUsd;

        public double AvailableCash
        {
            get => _availableCash;
            set => _availableCash = MathUtil.Round2(Math.Max(0.0d, value));
        }

        public double OutstandingLoan
        {
            get => _outstandingLoan;
            set => _outstandingLoan = MathUtil.Round2(Math.Max(0.0d, value));
        }

        public double OverdueBillAmount
        {
            get => _overdueBillAmount;
            set => _overdueBillAmount = MathUtil.Round2(Math.Max(0.0d, value));
        }

        public double OverdueEmiAmount
        {
            get => _overdueEmiAmount;
            set => _overdueEmiAmount = MathUtil.Round2(Math.Max(0.0d, value));
        }

        public double TotalDividendsEarnedUsd
        {
            get => _totalDividendsEarnedUsd;
            set => _totalDividendsEarnedUsd = MathUtil.Round2(Math.Max(0.0d, value));
        }

        public double TotalBillsPaidUsd
        {
            get => _totalBillsPaidUsd;
            set => _totalBillsPaidUsd = MathUtil.Round2(Math.Max(0.0d, value));
        }

        public double TotalEmiPaidUsd
        {
            get => _totalEmiPaidUsd;
            set => _totalEmiPaidUsd = MathUtil.Round2(Math.Max(0.0d, value));
        }

        public double TotalLoanPrincipalRepaidUsd
        {
            get => _totalLoanPrincipalRepaidUsd;
            set => _totalLoanPrincipalRepaidUsd = MathUtil.Round2(Math.Max(0.0d, value));
        }

        public int MissedEmiCount { get; set; }
        public int MissedBillCount { get; set; }

        public HouseholdFinancialState(
            double availableCash = 5000.00d,
            double outstandingLoan = 10000.00d,
            int missedEmiCount = 0,
            int missedBillCount = 0)
        {
            AvailableCash = availableCash;
            OutstandingLoan = outstandingLoan;
            MissedEmiCount = Math.Max(0, missedEmiCount);
            MissedBillCount = Math.Max(0, missedBillCount);
        }
    }
}
