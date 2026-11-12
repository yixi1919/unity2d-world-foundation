using System;
using RandomMap.Core;

namespace RandomMap.Generation.Layout
{
    /// <summary>
    /// Per-biome layout constraints for WorldLayoutGenerator.
    ///
    /// Primary / Secondary hierarchy:
    ///
    ///   Primary biomes (Forest, Snow, Desert, Jungle, Corruption) form the world skeleton.
    ///   They are large (800-2600 blocks), few in number, and define the macro structure.
    ///   Forest is unique, continuous, and centered on spawn.
    ///
    ///   Secondary biomes (Plains, Savannah, Taiga, Swamp, Mushroom, Tundra) emerge from
    ///   ecological field conditions rather than random circular blobs. Each secondary has
    ///   field range rules (Temperature, Humidity, Elevation, CaveDepth) and only activates
    ///   where environmental conditions match.
    ///
    ///   Evaluation: PrimaryBiome → Climate Fields → Secondary Ecology Rules → Final Biome.
    ///   Secondary never changes Primary ownership — it is purely overlay.
    /// </summary>
    [Serializable]
    public struct WorldLayoutBiomeConfig
    {
        /// <summary>The biome type.</summary>
        public BiomeType Biome;

        // ── Width bounds ──

        /// <summary>Minimum region width in world blocks (Primary only).</summary>
        public int MinWidth;

        /// <summary>Maximum region width in world blocks (Primary only).</summary>
        public int MaxWidth;

        /// <summary>
        /// Relative selection weight. For Primary: share of gap space.
        /// For Secondary: selection probability among candidates.
        /// </summary>
        public float Weight;

        // ── Primary-only fields ──

        /// <summary>True if this biome is a Primary (world skeleton) biome.</summary>
        public bool IsPrimary;

        /// <summary>
        /// Whether this Primary biome can appear multiple times in the world.
        /// Forest is false (unique continuous central region).
        /// </summary>
        public bool CanRepeat;

        /// <summary>
        /// Secondary biomes allowed to be injected inside this Primary.
        /// Empty/null = no secondaries allowed.
        /// </summary>
        public BiomeType[] AllowedSecondaries;

        /// <summary>Maximum number of secondary regions inside this primary.</summary>
        public int MaxSecondaryCount;

        /// <summary>
        /// Biomes that cannot be directly adjacent to this one.
        /// E.g., Desert and Snow are mutually forbidden.
        /// </summary>
        public BiomeType[] ForbiddenNeighbors;

        /// <summary>
        /// Minimum distance from SpawnX (in blocks). Used to keep Corruption away.
        /// </summary>
        public int MinDistanceFromSpawn;

        /// <summary>If true, prefers to be on the same side as the dungeon.</summary>
        public bool PreferNearDungeon;

        /// <summary>If true, avoids the dungeon side of the world.</summary>
        public bool AvoidDungeonSide;

        // ── Secondary-only fields ──

        /// <summary>
        /// Which Primary biomes this secondary can appear inside.
        /// E.g., Taiga → Snow; Swamp → Jungle; Plains → Forest.
        /// Empty/null = can appear in any Primary.
        /// </summary>
        public BiomeType[] ParentBiomes;

        /// <summary>Maximum total instances of this secondary across the entire world.</summary>
        public int MaxPerWorld;

        // ── Ecological field ranges (Secondary only) ──

        /// <summary>Min temperature [0,1] for this secondary to activate.</summary>
        public float MinTemperature;

        /// <summary>Max temperature [0,1] for this secondary to activate.</summary>
        public float MaxTemperature;

        /// <summary>Min humidity [0,1] for this secondary to activate.</summary>
        public float MinHumidity;

        /// <summary>Max humidity [0,1] for this secondary to activate.</summary>
        public float MaxHumidity;

        /// <summary>Min elevation [0,1] for this secondary to activate.</summary>
        public float MinElevation;

        /// <summary>Max elevation [0,1] for this secondary to activate.</summary>
        public float MaxElevation;

        /// <summary>Min cave depth [0,1] for this secondary to activate (0=surface).</summary>
        public float MinCaveDepth;

        /// <summary>Max cave depth [0,1] for this secondary to activate.</summary>
        public float MaxCaveDepth;

        /// <summary>
        /// Noise-based activation threshold [0,1]. After field conditions match,
        /// a noise roll must exceed this to fire. Higher = rarer.
        /// </summary>
        public float ActivationThreshold;

        /// <summary>
        /// Priority for conflict resolution. Higher wins when multiple ecology
        /// rules match at the same location.
        /// </summary>
        public int Priority;

        // ───────────────────────────────
        //  Factory helpers
        // ───────────────────────────────

        public static WorldLayoutBiomeConfig Primary(
            BiomeType biome, int minW, int maxW, float weight = 1f,
            bool canRepeat = true,
            BiomeType[] forbidden = null,
            BiomeType[] allowedSecondaries = null,
            int maxSecondaryCount = 2,
            int minSpawnDist = 0,
            bool preferNearDungeon = false,
            bool avoidDungeonSide = false)
            => new WorldLayoutBiomeConfig
            {
                Biome               = biome,
                MinWidth            = minW,
                MaxWidth            = maxW,
                Weight              = weight,
                IsPrimary           = true,
                CanRepeat           = canRepeat,
                ForbiddenNeighbors  = forbidden,
                AllowedSecondaries  = allowedSecondaries,
                MaxSecondaryCount   = maxSecondaryCount,
                MinDistanceFromSpawn = minSpawnDist,
                PreferNearDungeon   = preferNearDungeon,
                AvoidDungeonSide    = avoidDungeonSide,
            };

        public static WorldLayoutBiomeConfig Secondary(
            BiomeType biome,
            float weight = 1f,
            BiomeType[] parents = null,
            int maxPerWorld = 3,
            // Ecological field ranges
            float minTemp = 0f, float maxTemp = 1f,
            float minHumidity = 0f, float maxHumidity = 1f,
            float minElevation = 0f, float maxElevation = 1f,
            float minCaveDepth = 0f, float maxCaveDepth = 1f,
            float activationThreshold = 0.35f,
            int priority = 0)
            => new WorldLayoutBiomeConfig
            {
                Biome              = biome,
                Weight             = weight,
                IsPrimary          = false,
                ParentBiomes       = parents,
                MaxPerWorld        = maxPerWorld,
                MinTemperature     = minTemp,
                MaxTemperature     = maxTemp,
                MinHumidity        = minHumidity,
                MaxHumidity        = maxHumidity,
                MinElevation       = minElevation,
                MaxElevation       = maxElevation,
                MinCaveDepth       = minCaveDepth,
                MaxCaveDepth       = maxCaveDepth,
                ActivationThreshold = activationThreshold,
                Priority           = priority,
            };
    }
}
