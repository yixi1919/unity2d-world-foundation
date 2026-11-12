using System;

namespace RandomMap.Core
{
    /// <summary>
    /// Ecological rule for secondary biome placement.
    ///
    /// Instead of random circular blobs, secondary biomes emerge from environmental
    /// field conditions: Temperature, Humidity, Elevation, CaveDepth.
    ///
    /// A rule matches when:
    ///   1. The parent Primary biome is in ParentBiomes (or ParentBiomes is empty)
    ///   2. All four field values fall within their respective [Min, Max] ranges
    ///   3. A noise-based activation roll exceeds ActivationThreshold
    ///
    /// When multiple rules match, the one with highest Priority wins.
    ///
    /// Zero-allocation struct — safe for per-column hot-path evaluation.
    /// </summary>
    [Serializable]
    public readonly struct SecondaryEcologyRule
    {
        /// <summary>The secondary biome this rule produces.</summary>
        public readonly BiomeType Biome;

        // ── Field ranges [0, 1] ──

        public readonly float MinTemperature;
        public readonly float MaxTemperature;
        public readonly float MinHumidity;
        public readonly float MaxHumidity;
        public readonly float MinElevation;
        public readonly float MaxElevation;
        public readonly float MinCaveDepth;
        public readonly float MaxCaveDepth;

        /// <summary>
        /// Noise-based activation threshold [0, 1].
        /// After field conditions match, a noise sample must exceed this value
        /// for the rule to fire. Higher = rarer. Use 0 to always activate on match.
        /// </summary>
        public readonly float ActivationThreshold;

        /// <summary>
        /// Priority for conflict resolution. Higher wins when multiple rules match.
        /// E.g., rare biomes (Mushroom) get higher priority than common ones (Plains).
        /// </summary>
        public readonly int Priority;

        /// <summary>
        /// Primary biomes this rule can activate inside.
        /// Null or empty = any primary (use with caution — prefer explicit parents).
        /// </summary>
        public readonly BiomeType[] ParentBiomes;

        // ── Construction ──

        public SecondaryEcologyRule(
            BiomeType biome,
            float minTemp, float maxTemp,
            float minHumidity, float maxHumidity,
            float minElevation, float maxElevation,
            float minCaveDepth, float maxCaveDepth,
            float activationThreshold = 0.3f,
            int priority = 0,
            BiomeType[] parentBiomes = null)
        {
            Biome              = biome;
            MinTemperature     = minTemp;
            MaxTemperature     = maxTemp;
            MinHumidity        = minHumidity;
            MaxHumidity        = maxHumidity;
            MinElevation       = minElevation;
            MaxElevation       = maxElevation;
            MinCaveDepth       = minCaveDepth;
            MaxCaveDepth       = maxCaveDepth;
            ActivationThreshold = activationThreshold;
            Priority           = priority;
            ParentBiomes       = parentBiomes;
        }

        // ── Matching ──

        /// <summary>
        /// Returns true if this rule matches the given field conditions.
        /// </summary>
        /// <param name="parentBiome">Primary biome at this location.</param>
        /// <param name="temperature">Climate temperature [0,1].</param>
        /// <param name="humidity">Climate humidity [0,1].</param>
        /// <param name="elevation">Normalized elevation [0,1].</param>
        /// <param name="caveDepth">Normalized cave depth [0,1].</param>
        /// <param name="activationNoise">Noise sample [-1,1] for activation roll.</param>
        public readonly bool Matches(
            BiomeType parentBiome,
            float temperature, float humidity,
            float elevation, float caveDepth,
            float activationNoise)
        {
            // Parent biome check
            if (ParentBiomes != null && ParentBiomes.Length > 0)
            {
                bool parentOk = false;
                for (int i = 0; i < ParentBiomes.Length; i++)
                {
                    if (ParentBiomes[i] == parentBiome) { parentOk = true; break; }
                }
                if (!parentOk) return false;
            }

            // Field range checks
            if (temperature < MinTemperature || temperature > MaxTemperature) return false;
            if (humidity < MinHumidity || humidity > MaxHumidity) return false;
            if (elevation < MinElevation || elevation > MaxElevation) return false;
            if (caveDepth < MinCaveDepth || caveDepth > MaxCaveDepth) return false;

            // Activation roll: noise [-1,1] → [0,1], must exceed threshold
            if (ActivationThreshold > 0f)
            {
                float roll = activationNoise * 0.5f + 0.5f; // [0, 1]
                if (roll < ActivationThreshold) return false;
            }

            return true;
        }

        public override readonly string ToString()
            => $"{Biome} pri={Priority} T[{MinTemperature:F2},{MaxTemperature:F2}] " +
               $"H[{MinHumidity:F2},{MaxHumidity:F2}] E[{MinElevation:F2},{MaxElevation:F2}] " +
               $"C[{MinCaveDepth:F2},{MaxCaveDepth:F2}] thresh={ActivationThreshold:F2}";
    }
}
