using System;
using RandomMap.Core;

namespace RandomMap.Generation.Layout
{
    /// <summary>
    /// Global layout generation parameters.
    ///
    /// Split into:
    ///   1. Fixed placements (ocean, spawn forest, dungeon)
    ///   2. Primary biome configs (world skeleton — large, few)
    ///   3. Secondary biome configs (local sub-regions inside primaries — small, rare)
    ///
    /// WorldLayoutGenerator uses this to produce a WorldLayout.
    /// Same config + same seed = fully deterministic world.
    ///
    /// Width guidelines for a ~6400 block world:
    ///   Primary: 600-2600 blocks each
    ///   Secondary: 80-250 blocks each
    ///   Ocean: ~120 blocks each edge
    ///   Dungeon: ~200-400 blocks
    /// </summary>
    [Serializable]
    public struct WorldLayoutSettings
    {
        // ── Fixed placements ──

        /// <summary>Width of ocean strips at world edges, in blocks.</summary>
        public int OceanWidth;

        /// <summary>Minimum width of spawn forest around SpawnX, in blocks.</summary>
        public int SpawnForestMinWidth;

        /// <summary>Max random offset of spawn from exact world center, in blocks.</summary>
        public int SpawnJitterRadius;

        /// <summary>Min dungeon region width, in blocks.</summary>
        public int DungeonMinWidth;

        /// <summary>Max dungeon region width, in blocks.</summary>
        public int DungeonMaxWidth;

        /// <summary>Min distance from ocean edge to dungeon, in blocks.</summary>
        public int DungeonEdgeMargin;

        // ── Gap-filling params ──

        /// <summary>Max reroll attempts when partitioning fails.</summary>
        public int MaxRerolls;

        /// <summary>Min number of Primary regions to place in each gap.</summary>
        public int MinPrimaryPerGap;

        /// <summary>Max number of Primary regions to place in each gap.</summary>
        public int MaxPrimaryPerGap;

        // ── Biome catalogs ──

        /// <summary>Primary biome configs (world skeleton).</summary>
        public WorldLayoutBiomeConfig[] PrimaryConfigs;

        /// <summary>Secondary biome configs (local sub-regions).</summary>
        public WorldLayoutBiomeConfig[] SecondaryConfigs;

        // ───────────────────────────────
        //  Default preset
        // ───────────────────────────────

        public static WorldLayoutSettings Default => new WorldLayoutSettings
        {
            OceanWidth          = 120,
            SpawnForestMinWidth = 1200,
            SpawnJitterRadius   = 60,
            DungeonMinWidth     = 200,
            DungeonMaxWidth     = 400,
            DungeonEdgeMargin   = 100,
            MaxRerolls          = 8,
            MinPrimaryPerGap    = 1,
            MaxPrimaryPerGap    = 3,

            // ── Primary biomes (world skeleton) ──
            PrimaryConfigs = new[]
            {
                WorldLayoutBiomeConfig.Primary(
                    BiomeType.Snow, minW: 800, maxW: 1400, weight: 1f,
                    canRepeat: true,
                    forbidden: new[] { BiomeType.Desert },
                    allowedSecondaries: new[] { BiomeType.Taiga, BiomeType.Tundra },
                    maxSecondaryCount: 2),

                WorldLayoutBiomeConfig.Primary(
                    BiomeType.Desert, minW: 600, maxW: 1200, weight: 1f,
                    canRepeat: true,
                    forbidden: new[] { BiomeType.Snow },
                    allowedSecondaries: new[] { BiomeType.Savannah },
                    maxSecondaryCount: 1),

                WorldLayoutBiomeConfig.Primary(
                    BiomeType.Jungle, minW: 1000, maxW: 1600, weight: 0.9f,
                    canRepeat: false,
                    allowedSecondaries: new[] { BiomeType.Swamp },
                    maxSecondaryCount: 1,
                    avoidDungeonSide: true),

                WorldLayoutBiomeConfig.Primary(
                    BiomeType.Corruption, minW: 500, maxW: 900, weight: 0.6f,
                    canRepeat: true,
                    forbidden: new[] { BiomeType.Forest },
                    minSpawnDist: 400,
                    preferNearDungeon: true),

                // Forest is only the central spawn region, not a gap filler
                WorldLayoutBiomeConfig.Primary(
                    BiomeType.Forest, minW: 1800, maxW: 2600, weight: 2f,
                    canRepeat: false,
                    allowedSecondaries: new[] { BiomeType.Plains, BiomeType.Savannah },
                    maxSecondaryCount: 2),
            },

            // ── Secondary biomes (ecological field-based, not random blobs) ──
            // Each secondary specifies field ranges [0,1] for Temperature, Humidity,
            // Elevation, CaveDepth. It only activates where all fields match AND
            // the activation noise roll exceeds the threshold.
            //
            // Priority: higher wins when multiple rules match at the same location.
            // Surface rules (Plains, Savannah, Taiga, Tundra, Swamp) evaluate at
            // estimated surface Y. Underground rules (Mushroom) evaluate below surface.
            SecondaryConfigs = new[]
            {
                // ── Plains: broad surface biome in Forest ──
                WorldLayoutBiomeConfig.Secondary(
                    BiomeType.Plains,
                    weight: 2f,
                    parents: new[] { BiomeType.Forest },
                    maxPerWorld: 3,
                    minTemp: 0.10f, maxTemp: 0.90f,
                    minHumidity: 0.25f, maxHumidity: 0.75f,
                    minElevation: 0.35f, maxElevation: 0.65f,
                    minCaveDepth: 0f, maxCaveDepth: 0.10f,
                    activationThreshold: 0.30f,
                    priority: 1),

                // ── Savannah: hot + dry, in Forest or Desert ──
                WorldLayoutBiomeConfig.Secondary(
                    BiomeType.Savannah,
                    weight: 1f,
                    parents: new[] { BiomeType.Forest, BiomeType.Desert },
                    maxPerWorld: 2,
                    minTemp: 0.55f, maxTemp: 0.90f,
                    minHumidity: 0.05f, maxHumidity: 0.40f,
                    minElevation: 0.35f, maxElevation: 0.65f,
                    minCaveDepth: 0f, maxCaveDepth: 0.10f,
                    activationThreshold: 0.35f,
                    priority: 2),

                // ── Taiga: cold + medium humidity, in Snow ──
                WorldLayoutBiomeConfig.Secondary(
                    BiomeType.Taiga,
                    weight: 1f,
                    parents: new[] { BiomeType.Snow },
                    maxPerWorld: 2,
                    minTemp: 0.05f, maxTemp: 0.45f,
                    minHumidity: 0.30f, maxHumidity: 0.65f,
                    minElevation: 0.35f, maxElevation: 0.65f,
                    minCaveDepth: 0f, maxCaveDepth: 0.10f,
                    activationThreshold: 0.30f,
                    priority: 1),

                // ── Tundra: very cold + dry + high elevation, in Snow ──
                WorldLayoutBiomeConfig.Secondary(
                    BiomeType.Tundra,
                    weight: 0.8f,
                    parents: new[] { BiomeType.Snow },
                    maxPerWorld: 1,
                    minTemp: 0f, maxTemp: 0.30f,
                    minHumidity: 0.05f, maxHumidity: 0.50f,
                    minElevation: 0.50f, maxElevation: 0.85f,
                    minCaveDepth: 0f, maxCaveDepth: 0.10f,
                    activationThreshold: 0.40f,
                    priority: 2),

                // ── Swamp: warm + wet + low elevation, in Jungle ──
                WorldLayoutBiomeConfig.Secondary(
                    BiomeType.Swamp,
                    weight: 1f,
                    parents: new[] { BiomeType.Jungle },
                    maxPerWorld: 1,
                    minTemp: 0.40f, maxTemp: 0.75f,
                    minHumidity: 0.60f, maxHumidity: 1f,
                    minElevation: 0.20f, maxElevation: 0.50f,
                    minCaveDepth: 0f, maxCaveDepth: 0.15f,
                    activationThreshold: 0.35f,
                    priority: 2),

                // ── Mushroom: underground + humid, in Forest or Jungle ──
                WorldLayoutBiomeConfig.Secondary(
                    BiomeType.Mushroom,
                    weight: 0.5f,
                    parents: new[] { BiomeType.Forest, BiomeType.Jungle },
                    maxPerWorld: 2,
                    minTemp: 0.20f, maxTemp: 0.70f,
                    minHumidity: 0.50f, maxHumidity: 1f,
                    minElevation: 0.05f, maxElevation: 0.40f,
                    minCaveDepth: 0.20f, maxCaveDepth: 0.90f,
                    activationThreshold: 0.55f,
                    priority: 3),
            },
        };

        // ───────────────────────────────
        //  Fast lookup
        // ───────────────────────────────

        public WorldLayoutBiomeConfig? FindPrimary(BiomeType biome)
        {
            if (PrimaryConfigs == null) return null;
            for (int i = 0; i < PrimaryConfigs.Length; i++)
                if (PrimaryConfigs[i].Biome == biome)
                    return PrimaryConfigs[i];
            return null;
        }

        public WorldLayoutBiomeConfig? FindSecondary(BiomeType biome)
        {
            if (SecondaryConfigs == null) return null;
            for (int i = 0; i < SecondaryConfigs.Length; i++)
                if (SecondaryConfigs[i].Biome == biome)
                    return SecondaryConfigs[i];
            return null;
        }
    }
}
