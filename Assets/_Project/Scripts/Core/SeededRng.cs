using System;

namespace AimLock.Core
{
    /// <summary>
    /// Deterministic seeded PRNG wrapper (Spec D6).
    /// </summary>
    public sealed class SeededRng
    {
        private readonly Random _random;
        public int Seed { get; }

        public SeededRng(int? seed = null)
        {
            Seed = seed ?? Environment.TickCount;
            _random = new Random(Seed);
        }

        public int RangeInt(int minInclusive, int maxExclusive)
        {
            return _random.Next(minInclusive, maxExclusive);
        }

        public float RangeFloat(float minInclusive, float maxInclusive)
        {
            return minInclusive + (float)_random.NextDouble() * (maxInclusive - minInclusive);
        }

        public double NextDouble() => _random.NextDouble();
    }
}
