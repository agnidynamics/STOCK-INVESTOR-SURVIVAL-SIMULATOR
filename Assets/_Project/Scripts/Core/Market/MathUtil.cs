using System;

namespace StockSim.Core.Market
{
    public static class MathUtil
    {
        public static double Round2(double value)
        {
            return Math.Round(value, 2, MidpointRounding.AwayFromZero);
        }

        public static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static double Clamp01(double value)
        {
            return Clamp(value, 0.0d, 1.0d);
        }

        public static double EnforcePriceFloor(double value)
        {
            return Math.Max(1.00d, Round2(value));
        }
    }
}
