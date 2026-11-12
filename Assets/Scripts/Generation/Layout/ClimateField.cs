using System;
using RandomMap.Core;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation.Layout
{
    /// <summary>
    /// Ecological field computation for secondary biome evaluation.
    ///
    /// Four scalar fields [0,1] drive rule-based biome placement:
    ///   Temperature — X-gradient (warm center, cold edges) + biome modifier + noise
    ///   Humidity    — X-gradient + biome modifier + noise (independent of temperature)
    ///   Elevation   — Normalized world Y (0=bottom, 1=top)
    ///   CaveDepth   — Distance below estimated surface (0=at/above surface, 1=deep)
    ///
    /// All methods are pure functions — same inputs → same outputs (deterministic).
    /// Zero allocation. Called from WorldLayout.EvaluateSecondaryBiome hot path.
    /// </summary>
    public static class ClimateField
    {
        // ── Temperature ──

        /// <summary>
        /// Temperature [0,1] at (worldX, worldY).
        /// Warm center gradient + primary biome modifier + low-freq noise.
        /// </summary>
        public static float Temperature(
            int worldX, int worldY,
            BiomeType primaryBiome,
            INoise2D noise,
            int worldMinX, int worldMaxX)
        {
            float range = worldMaxX - worldMinX;
            if (range <= 0) return 0.5f;

            // X gradient: warm center, cold edges
            float nx = (float)(worldX - worldMinX) / range;
            float temp = 1f - 2f * Math.Abs(nx - 0.5f);

            // Primary biome modifier
            temp += PrimaryTempModifier(primaryBiome);

            // Noise perturbation (low frequency, independent of humidity noise via Y offset)
            float sn = noise.Sample(worldX * 0.0006f, worldY * 0.0006f + 1739f);
            temp += sn * 0.12f;

            // Slight Y gradient: cooler higher up
            float ny = worldY * 0.00003f;
            temp -= ny * 0.05f;

            return Clamp01(temp);
        }

        // ── Humidity ──

        /// <summary>
        /// Humidity [0,1] at (worldX, worldY).
        /// X-gradient + primary biome modifier + noise.
        /// Independent noise offset from Temperature for decorrelated fields.
        /// </summary>
        public static float Humidity(
            int worldX, int worldY,
            BiomeType primaryBiome,
            INoise2D noise,
            int worldMinX, int worldMaxX)
        {
            float range = worldMaxX - worldMinX;
            if (range <= 0) return 0.5f;

            // X gradient: wetter toward edges (more jungle/swamp on edges)
            float nx = (float)(worldX - worldMinX) / range;
            float humidity = 0.5f + 0.15f * (float)Math.Sin(nx * Math.PI * 2.3f);

            // Primary biome modifier
            humidity += PrimaryHumidityModifier(primaryBiome);

            // Noise perturbation (different frequency and Y offset from temperature)
            float sn = noise.Sample(worldX * 0.0007f + 5813f, worldY * 0.0007f + 2741f);
            humidity += sn * 0.15f;

            // Slight Y gradient: wetter underground
            float ny = worldY * 0.00002f;
            humidity += ny * 0.04f;

            return Clamp01(humidity);
        }

        // ── Elevation ──

        /// <summary>
        /// Elevation [0,1] — normalized world Y position.
        /// 0 = world bottom, 1 = world top.
        /// Typical surface sits around 0.35-0.55 depending on terrain height.
        /// </summary>
        public static float Elevation(int worldY, int worldMinY, int worldMaxY)
        {
            float range = worldMaxY - worldMinY;
            if (range <= 0) return 0.5f;
            return Clamp01((float)(worldY - worldMinY) / range);
        }

        // ── Cave Depth ──

        /// <summary>
        /// Cave depth [0,1] — how far below the estimated surface.
        /// 0 = at or above surface, 1 = deep underground.
        /// maxDepth caps the normalization (typical: 200-400 blocks).
        /// </summary>
        public static float CaveDepth(int worldY, int surfaceY, float maxDepth = 300f)
        {
            if (worldY >= surfaceY || maxDepth <= 0f) return 0f;
            float depth = surfaceY - worldY;
            return Clamp01(depth / maxDepth);
        }

        // ── Primary biome modifiers ──

        static float PrimaryTempModifier(BiomeType primary)
        {
            switch (primary)
            {
                case BiomeType.Desert:     return  0.30f;
                case BiomeType.Jungle:     return  0.15f;
                case BiomeType.Savannah:   return  0.20f;
                case BiomeType.Corruption: return  0.05f;
                case BiomeType.Snow:       return -0.35f;
                case BiomeType.Tundra:     return -0.25f;
                case BiomeType.Taiga:      return -0.10f;
                case BiomeType.Ocean:      return -0.05f;
                default:                   return  0f;
            }
        }

        static float PrimaryHumidityModifier(BiomeType primary)
        {
            switch (primary)
            {
                case BiomeType.Jungle:     return  0.30f;
                case BiomeType.Swamp:      return  0.25f;
                case BiomeType.Mushroom:   return  0.20f;
                case BiomeType.Forest:     return  0.10f;
                case BiomeType.Desert:     return -0.30f;
                case BiomeType.Savannah:   return -0.20f;
                case BiomeType.Snow:       return -0.10f;
                case BiomeType.Tundra:     return -0.20f;
                case BiomeType.Ocean:      return  0.35f;
                default:                   return  0f;
            }
        }

        static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
