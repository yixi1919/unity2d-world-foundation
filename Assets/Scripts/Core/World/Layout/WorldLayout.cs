using System;
using System.Collections.Generic;
using System.Text;
using RandomMap.Generation.Layout;
using RandomMap.Generation.Noise;

namespace RandomMap.Core
{
    /// <summary>
    /// World-level horizontal biome layout — the "macro" layer of the biome system.
    ///
    /// Primary/Secondary hierarchy (Terraria-style world generation):
    ///
    ///   Primary biomes (Forest, Snow, Desert, Jungle, Corruption, Ocean) form the world
    ///   skeleton — large, continuous regions that define macro structure and progression.
    ///
    ///   Secondary biomes (Plains, Savannah, Taiga, Swamp, Mushroom, Tundra) emerge from
    ///   ecological field conditions (Temperature, Humidity, Elevation, CaveDepth) rather
    ///   than random circular blobs. They overlay Primary biomes without changing ownership.
    ///
    ///   Query model:
    ///     GetPrimaryBiomeAt(x)              → macro skeleton biome (always returns a biome)
    ///     EvaluateSecondaryBiome(x, y, sy, n) → ecological secondary, or None
    ///     GetBiomeAt(x, surfY, noise)       → Secondary at surface, else Primary
    ///
    ///   BiomePass uses EvaluateSecondaryBiome at surface and shallow-underground depths.
    ///   Structure placement uses GetPrimaryBiomeAt (should respect macro regions).
    ///   Boundary blend uses Primary regions only.
    ///
    /// Read-only after construction. Thread-safe for concurrent Chunk generation.
    /// </summary>
    public class WorldLayout
    {
        // ───────────────────────────────
        //  Region & ecology rule lists
        // ───────────────────────────────

        /// <summary>
        /// Primary skeleton regions in left-to-right order. Always non-empty,
        /// always covers the entire world X axis without gaps.
        /// </summary>
        public readonly List<WorldRegion> PrimaryRegions;

        /// <summary>
        /// Ecological evaluation rules for secondary biomes. May be empty.
        /// Each rule defines field ranges — if all fields match at a location,
        /// the secondary biome overlays the Primary. Highest priority wins.
        /// </summary>
        public readonly List<SecondaryEcologyRule> EcologyRules;

        /// <summary>
        /// Backward-compat alias for PrimaryRegions.
        /// </summary>
        public List<WorldRegion> Regions => PrimaryRegions;

        // ───────────────────────────────
        //  Key world coordinates
        // ───────────────────────────────

        /// <summary>Player spawn X coordinate (world block units).</summary>
        public readonly int SpawnX;

        /// <summary>Dungeon entrance X coordinate (world block units).</summary>
        public readonly int DungeonX;

        /// <summary>World X minimum (inclusive).</summary>
        public readonly int WorldMinX;

        /// <summary>World X maximum (exclusive).</summary>
        public readonly int WorldMaxX;

        /// <summary>World Y minimum (bottom, inclusive).</summary>
        public readonly int WorldMinY;

        /// <summary>World Y maximum (top, exclusive).</summary>
        public readonly int WorldMaxY;

        // ───────────────────────────────
        //  Convenience region indices
        //  -1 means "not present"
        // ───────────────────────────────

        public readonly int ForestRegionIndex;
        public readonly int DesertWestIndex;
        public readonly int DesertEastIndex;
        public readonly int SnowRegionIndex;
        public readonly int JungleRegionIndex;
        public readonly int DungeonRegionIndex;

        // ───────────────────────────────
        //  Convenience accessors
        // ───────────────────────────────

        public WorldRegion ForestRegion  => PrimaryRegions[ForestRegionIndex];
        public bool HasDesertWest        => DesertWestIndex >= 0;
        public bool HasDesertEast        => DesertEastIndex >= 0;
        public bool HasSnowRegion        => SnowRegionIndex >= 0;
        public bool HasJungleRegion      => JungleRegionIndex >= 0;
        public bool HasDungeonRegion     => DungeonRegionIndex >= 0;

        public WorldRegion? DesertWestRegion =>
            DesertWestIndex >= 0 ? PrimaryRegions[DesertWestIndex] : (WorldRegion?)null;
        public WorldRegion? DesertEastRegion =>
            DesertEastIndex >= 0 ? PrimaryRegions[DesertEastIndex] : (WorldRegion?)null;
        public WorldRegion? SnowRegion =>
            SnowRegionIndex >= 0 ? PrimaryRegions[SnowRegionIndex] : (WorldRegion?)null;
        public WorldRegion? JungleRegion =>
            JungleRegionIndex >= 0 ? PrimaryRegions[JungleRegionIndex] : (WorldRegion?)null;
        public WorldRegion? DungeonRegion =>
            DungeonRegionIndex >= 0 ? PrimaryRegions[DungeonRegionIndex] : (WorldRegion?)null;

        // ───────────────────────────────
        //  Construction
        // ───────────────────────────────

        public WorldLayout(
            List<WorldRegion> primaryRegions,
            List<SecondaryEcologyRule> ecologyRules,
            int spawnX, int dungeonX,
            int forestIdx, int desertWestIdx, int desertEastIdx,
            int snowIdx, int jungleIdx, int dungeonIdx,
            int worldMinX, int worldMaxX,
            int worldMinY, int worldMaxY)
        {
            PrimaryRegions      = primaryRegions ?? throw new ArgumentNullException(nameof(primaryRegions));
            EcologyRules        = ecologyRules ?? new List<SecondaryEcologyRule>(0);
            SpawnX              = spawnX;
            DungeonX            = dungeonX;
            ForestRegionIndex   = forestIdx;
            DesertWestIndex     = desertWestIdx;
            DesertEastIndex     = desertEastIdx;
            SnowRegionIndex     = snowIdx;
            JungleRegionIndex   = jungleIdx;
            DungeonRegionIndex  = dungeonIdx;
            WorldMinX           = worldMinX;
            WorldMaxX           = worldMaxX;
            WorldMinY           = worldMinY;
            WorldMaxY           = worldMaxY;
        }

        // ═══════════════════════════════════════
        //  Primary query
        // ═══════════════════════════════════════

        /// <summary>
        /// Returns the Primary (macro skeleton) biome at a given world X coordinate.
        /// Binary search over PrimaryRegions — O(log N), zero allocation.
        /// </summary>
        public BiomeType GetPrimaryBiomeAt(int worldX)
        {
            if (worldX < WorldMinX) return PrimaryRegions[0].Biome;
            if (worldX >= WorldMaxX) return PrimaryRegions[PrimaryRegions.Count - 1].Biome;

            int lo = 0, hi = PrimaryRegions.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (PrimaryRegions[mid].MaxX <= worldX)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return PrimaryRegions[lo].Biome;
        }

        // ═══════════════════════════════════════
        //  Secondary ecological evaluation
        // ═══════════════════════════════════════

        /// <summary>
        /// Evaluate secondary biomes via ecological field rules at (worldX, worldY).
        ///
        /// Computes Temperature, Humidity, Elevation, and CaveDepth fields from the
        /// given coordinates + primary biome + noise, then checks each EcologyRule
        /// by descending priority. Returns the first matching rule's biome, or None.
        ///
        /// O(R) where R = number of ecology rules (typically 5-8). Zero allocation.
        ///
        /// </summary>
        /// <param name="worldX">World X coordinate.</param>
        /// <param name="worldY">World Y coordinate being evaluated.</param>
        /// <param name="surfaceY">Estimated surface Y for this column (for cave depth).</param>
        /// <param name="noise">Noise source for field perturbation and activation rolls.</param>
        public BiomeType EvaluateSecondaryBiome(int worldX, int worldY, int surfaceY, INoise2D noise)
        {
            if (EcologyRules.Count == 0) return BiomeType.None;
            if (noise == null) return BiomeType.None;

            BiomeType primary = GetPrimaryBiomeAt(worldX);

            // Compute ecological fields
            float temp     = ClimateField.Temperature(worldX, worldY, primary, noise, WorldMinX, WorldMaxX);
            float humidity = ClimateField.Humidity(worldX, worldY, primary, noise, WorldMinX, WorldMaxX);
            float elevation = ClimateField.Elevation(worldY, WorldMinY, WorldMaxY);
            float caveDepth = ClimateField.CaveDepth(worldY, surfaceY);

            // Activation noise: separate from climate noise for independent roll
            float actNoise = noise.Sample(worldX * 0.01f + 9999f, worldY * 0.01f + 8888f);

            // Check rules by descending priority
            int bestPriority = int.MinValue;
            BiomeType best = BiomeType.None;

            for (int i = 0; i < EcologyRules.Count; i++)
            {
                var rule = EcologyRules[i];
                if (rule.Priority <= bestPriority) continue;
                if (rule.Matches(primary, temp, humidity, elevation, caveDepth, actNoise))
                {
                    bestPriority = rule.Priority;
                    best = rule.Biome;
                }
            }

            return best;
        }

        /// <summary>
        /// Evaluate secondary at (worldX, estimatedSurfaceY). Convenience for BiomePass
        /// surface-level evaluation. Cave depth is always 0 here.
        /// </summary>
        public BiomeType GetSecondaryBiomeAtSurface(int worldX, int estimatedSurfaceY, INoise2D noise)
        {
            return EvaluateSecondaryBiome(worldX, estimatedSurfaceY, estimatedSurfaceY, noise);
        }

        /// <summary>
        /// Returns the effective biome: Secondary at surface Y if present, otherwise Primary.
        /// </summary>
        public BiomeType GetBiomeAt(int worldX, int estimatedSurfaceY, INoise2D noise)
        {
            BiomeType sec = GetSecondaryBiomeAtSurface(worldX, estimatedSurfaceY, noise);
            return sec != BiomeType.None ? sec : GetPrimaryBiomeAt(worldX);
        }

        /// <summary>
        /// Backward-compat: effective biome using Y=0 (no surface estimate, no noise).
        /// Always returns Primary since ecological evaluation requires noise.
        /// </summary>
        public BiomeType GetBiomeAt(int worldX)
        {
            return GetPrimaryBiomeAt(worldX);
        }

        // ═══════════════════════════════════════
        //  Boundary queries (Primary only)
        // ═══════════════════════════════════════

        /// <summary>
        /// Returns the minimum distance from worldX to either edge of its containing
        /// Primary region. Zero at boundaries, increasing toward region center.
        /// O(log N), zero allocation.
        /// </summary>
        public int GetDistanceToNearestBoundary(int worldX)
        {
            int idx = FindPrimaryRegionIndex(worldX);
            if (idx < 0) return 0;
            var r = PrimaryRegions[idx];
            int distLeft  = worldX - r.MinX;
            int distRight = r.MaxX - worldX;
            return distLeft < distRight ? distLeft : distRight;
        }

        /// <summary>
        /// Returns (adjacent primary biome type, distance to that boundary).
        /// O(log N), zero allocation.
        /// </summary>
        public (BiomeType adjacentBiome, int distance) GetNearestBoundaryInfo(int worldX)
        {
            int idx = FindPrimaryRegionIndex(worldX);
            if (idx < 0)
                return (BiomeType.None, 0);

            var r = PrimaryRegions[idx];
            int distLeft  = worldX - r.MinX;
            int distRight = r.MaxX - worldX;

            if (distLeft < distRight)
            {
                if (idx > 0)
                    return (PrimaryRegions[idx - 1].Biome, distLeft);
                else
                    return (BiomeType.None, distLeft);
            }
            else
            {
                if (idx + 1 < PrimaryRegions.Count)
                    return (PrimaryRegions[idx + 1].Biome, distRight);
                else
                    return (BiomeType.None, distRight);
            }
        }

        /// <summary>
        /// Returns all primary regions of a given biome type.
        /// O(N), zero allocation beyond the enumerator.
        /// </summary>
        public IEnumerable<WorldRegion> GetRegionsOfType(BiomeType biome)
        {
            for (int i = 0; i < PrimaryRegions.Count; i++)
                if (PrimaryRegions[i].Biome == biome)
                    yield return PrimaryRegions[i];
        }

        // ───────────────────────────────
        //  Internal
        // ───────────────────────────────

        int FindPrimaryRegionIndex(int worldX)
        {
            if (worldX < WorldMinX || worldX >= WorldMaxX)
                return -1;

            int lo = 0, hi = PrimaryRegions.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (PrimaryRegions[mid].MaxX <= worldX)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return lo;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append($"WorldLayout[spawn={SpawnX}, dungeon={DungeonX}, ");
            sb.Append($"primary={PrimaryRegions.Count} regions");
            if (EcologyRules.Count > 0)
                sb.Append($", ecologyRules={EcologyRules.Count}");
            sb.Append(": ");
            for (int i = 0; i < PrimaryRegions.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(PrimaryRegions[i].ToString());
            }
            sb.Append(']');
            return sb.ToString();
        }
    }
}
