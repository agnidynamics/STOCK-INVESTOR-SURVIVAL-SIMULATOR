using System;

namespace StockSim.Core.Market
{
    public interface IRandomSource
    {
        /// <summary>Returns a uniformly distributed double in [0.0, 1.0).</summary>
        double NextDouble();

        /// <summary>Returns a uniformly distributed double in [minInclusive, maxInclusive].</summary>
        double NextRange(double minInclusive, double maxInclusive);

        /// <summary>Returns a uniformly distributed integer in [minInclusive, maxExclusive).</summary>
        int NextInt(int minInclusive, int maxExclusive);
    }

    /// <summary>
    /// Deterministic, serializable 64-bit Xorshift64* PRNG with zero Unity dependencies.
    /// </summary>
    public sealed class SeededRandomSource : IRandomSource
    {
        private const ulong DefaultSeed = 0x9E3779B97F4A7C15UL;
        private const ulong Multiplier = 0x2545F4914F6CDD1DUL;

        public ulong State { get; set; }

        public SeededRandomSource(ulong seed = DefaultSeed)
        {
            State = seed == 0UL ? DefaultSeed : seed;
        }

        private ulong NextUInt64()
        {
            ulong x = State == 0UL ? DefaultSeed : State;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            State = x;
            return x * Multiplier;
        }

        public double NextDouble()
        {
            // Use top 53 bits for full double precision in [0, 1).
            return (NextUInt64() >> 11) * (1.0d / (1UL << 53));
        }

        public double NextRange(double minInclusive, double maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            return minInclusive + NextDouble() * (maxInclusive - minInclusive);
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive.");
            }

            ulong range = (ulong)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt64() % range);
        }
    }
}
