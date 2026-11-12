using System;
using System.Collections.Generic;
using RandomMap.Core;
using RandomMap.Generation;

namespace RandomMap.Generation.Layout
{
    /// <summary>
    /// Generates a WorldLayout via Terraria-style macro biome skeleton chain.
    ///
    /// Design — Skeleton chain + ecological field evaluation:
    ///
    ///   The world is built as a single continuous chain:
    ///     Ocean | [Primary chain] | Ocean
    ///
    ///   Forest is always central, unique, continuous, and the largest biome.
    ///   All other Primary biomes are placed in contiguous chains on the left
    ///   and right sides of Forest, with no gaps between them.
    ///
    ///   Secondary biomes are NOT random blobs. Instead, EcologyRules define
    ///   field ranges (Temperature, Humidity, Elevation, CaveDepth) and the
    ///   actual emergence is determined at evaluation time by climate conditions.
    ///
    ///   Algorithm:
    ///
    ///   Phase 1 — Fixed placements:
    ///     - Oceans at world edges
    ///     - Spawn X = center + jitter
    ///     - Forest centered on spawn (min width = SpawnForestMinWidth)
    ///
    ///   Phase 2 — Side assignments (random per seed):
    ///     - Dungeon side: left or right (coin flip)
    ///     - Snow side: left or right (coin flip)
    ///     - Desert side: opposite of Snow (Snow ↔ Desert forbidden neighbors)
    ///     - Jungle side: opposite of Dungeon (AvoidDungeonSide)
    ///     - Corruption side: same as Dungeon (PreferNearDungeon)
    ///
    ///   Phase 3 — Build side chains:
    ///     For each side (left, right), collect assigned Primary biomes and
    ///     place them contiguously from the ocean edge toward Forest.
    ///
    ///   Phase 4 — Convert SecondaryConfigs to EcologyRules.
    ///     No blob generation — rules are just passed through to WorldLayout.
    ///
    ///   Phase 5 — Cleanup:
    ///     Sort, merge adjacent same-type Primary regions.
    ///
    /// Deterministic: same seed + same config → identical layout every time.
    /// Zero GC after layout is constructed.
    /// </summary>
    public static class WorldLayoutGenerator
    {
        const ulong LayoutSalt = 0x4C61796F7574;

        /// <summary>
        /// Generate a complete WorldLayout with Primary/Secondary hierarchy.
        /// </summary>
        public static WorldLayout Generate(
            WorldSeed seed,
            WorldSettings settings,
            WorldLayoutSettings? cfg = null)
        {
            var ls = cfg ?? WorldLayoutSettings.Default;
            var bounds = new WorldBounds(settings);
            int worldMinX = bounds.BlockMinX;
            int worldMaxX = bounds.BlockMaxX;
            int worldMinY = bounds.BlockMinY;
            int worldMaxY = bounds.BlockMaxY;

            var rand = new DeterministicRandom(seed.IntSeed ^ unchecked((int)LayoutSalt));

            // ── Phase 1: Fixed placements ──

            // Spawn position
            int centerX = (worldMinX + worldMaxX) / 2;
            int spawnX = Clamp(centerX + rand.NextInt(-ls.SpawnJitterRadius, ls.SpawnJitterRadius + 1),
                               worldMinX, worldMaxX - 1);

            // Oceans
            int leftOceanRight = worldMinX + ls.OceanWidth;
            int rightOceanLeft  = worldMaxX - ls.OceanWidth;

            // Forest (central, large, unique, continuous)
            int forestHalfW = Math.Max(ls.SpawnForestMinWidth / 2,
                (int)((worldMaxX - worldMinX) * 0.14f));
            int forestLeft  = Clamp(spawnX - forestHalfW, leftOceanRight, rightOceanLeft);
            int forestRight = Clamp(spawnX + forestHalfW, leftOceanRight, rightOceanLeft);
            if (forestRight - forestLeft < ls.SpawnForestMinWidth)
            {
                int deficit = ls.SpawnForestMinWidth - (forestRight - forestLeft);
                forestLeft  = Math.Max(forestLeft - deficit / 2, leftOceanRight);
                forestRight = Math.Min(forestRight + (deficit - deficit / 2), rightOceanLeft);
            }

            // ── Phase 2: Side assignments ──

            bool dungeonOnLeft = rand.NextBool();
            bool snowOnLeft    = rand.NextBool();
            bool desertOnLeft  = !snowOnLeft;
            bool jungleOnLeft  = !dungeonOnLeft;
            bool corruptionOnLeft = dungeonOnLeft;

            // ── Phase 3: Build side chains ──

            var primaryRegions = new List<WorldRegion>();

            BuildSideChain(primaryRegions, leftOceanRight, forestLeft,
                          ls, rand, spawnX, isLeft: true,
                          snowOnLeft, desertOnLeft, jungleOnLeft, corruptionOnLeft);

            BuildSideChain(primaryRegions, forestRight, rightOceanLeft,
                          ls, rand, spawnX, isLeft: false,
                          snowOnLeft, desertOnLeft, jungleOnLeft, corruptionOnLeft);

            primaryRegions.Add(new WorldRegion(BiomeType.Ocean, worldMinX, leftOceanRight));
            primaryRegions.Add(new WorldRegion(BiomeType.Ocean, rightOceanLeft, worldMaxX));
            primaryRegions.Add(new WorldRegion(BiomeType.Forest, forestLeft, forestRight));

            // ── Phase 4: Convert SecondaryConfigs to EcologyRules ──

            primaryRegions.Sort((a, b) => a.MinX.CompareTo(b.MinX));
            var filledPrimaries = FillSlivers(primaryRegions, worldMinX, worldMaxX);
            var mergedPrimaries = MergeAdjacentSameType(filledPrimaries);

            var ecologyRules = new List<SecondaryEcologyRule>();
            if (ls.SecondaryConfigs != null)
            {
                for (int i = 0; i < ls.SecondaryConfigs.Length; i++)
                {
                    var sc = ls.SecondaryConfigs[i];
                    ecologyRules.Add(new SecondaryEcologyRule(
                        sc.Biome,
                        sc.MinTemperature, sc.MaxTemperature,
                        sc.MinHumidity, sc.MaxHumidity,
                        sc.MinElevation, sc.MaxElevation,
                        sc.MinCaveDepth, sc.MaxCaveDepth,
                        sc.ActivationThreshold,
                        sc.Priority,
                        sc.ParentBiomes));
                }
            }

            // ── Phase 5: Auto-detect convenience indices ──

            int dungeonX = (leftOceanRight + worldMinX + ls.OceanWidth + ls.DungeonEdgeMargin +
                           (corruptionOnLeft ? forestLeft : rightOceanLeft)) / 2;

            for (int i = 0; i < mergedPrimaries.Count; i++)
            {
                if (mergedPrimaries[i].Biome == BiomeType.Corruption)
                {
                    dungeonX = mergedPrimaries[i].CenterX;
                    break;
                }
            }

            var (forestIdx, desertWestIdx, desertEastIdx, snowIdx, jungleIdx, dungeonIdx) =
                DetectIndices(mergedPrimaries, spawnX);

            return new WorldLayout(
                mergedPrimaries, ecologyRules,
                spawnX, dungeonX,
                forestIdx, desertWestIdx, desertEastIdx,
                snowIdx, jungleIdx, dungeonIdx,
                worldMinX, worldMaxX,
                worldMinY, worldMaxY);
        }

        // ═══════════════════════════════════════
        //  Phase 3: Side chain builder
        // ═══════════════════════════════════════

        /// <summary>
        /// Build a contiguous chain of Primary regions on one side.
        ///
        /// isLeft=true:  chain runs left→right from ocean toward forest
        /// isLeft=false: chain runs left→right from forest toward ocean
        /// </summary>
        static void BuildSideChain(
            List<WorldRegion> regions,
            int gapStart, int gapEnd,
            WorldLayoutSettings ls,
            DeterministicRandom rand,
            int spawnX,
            bool isLeft,
            bool snowOnLeft, bool desertOnLeft,
            bool jungleOnLeft, bool corruptionOnLeft)
        {
            int G = gapEnd - gapStart;
            if (G <= 0) return;

            // Collect biomes assigned to this side
            var sideBiomes = new List<WorldLayoutBiomeConfig>();
            if (ls.PrimaryConfigs != null)
            {
                for (int i = 0; i < ls.PrimaryConfigs.Length; i++)
                {
                    var cfg = ls.PrimaryConfigs[i];
                    if (!cfg.IsPrimary) continue;
                    if (cfg.Biome == BiomeType.Forest) continue;

                    bool assignedToThisSide;
                    switch (cfg.Biome)
                    {
                        case BiomeType.Snow:
                            assignedToThisSide = snowOnLeft == isLeft;
                            break;
                        case BiomeType.Desert:
                            assignedToThisSide = desertOnLeft == isLeft;
                            break;
                        case BiomeType.Jungle:
                            assignedToThisSide = jungleOnLeft == isLeft;
                            break;
                        case BiomeType.Corruption:
                            assignedToThisSide = corruptionOnLeft == isLeft;
                            break;
                        default:
                            assignedToThisSide = false;
                            break;
                    }

                    if (!assignedToThisSide) continue;
                    if (cfg.MinWidth > G) continue;

                    if (cfg.MinDistanceFromSpawn > 0)
                    {
                        int regionCenter = gapStart + G / 2;
                        if (Math.Abs(regionCenter - spawnX) < cfg.MinDistanceFromSpawn)
                            continue;
                    }

                    sideBiomes.Add(cfg);
                }
            }

            if (sideBiomes.Count == 0) return;

            // Order biomes by distance from ocean edge
            sideBiomes.Sort((a, b) =>
            {
                int OrderKey(WorldLayoutBiomeConfig c)
                {
                    if (c.Biome == BiomeType.Corruption) return 0;
                    if (c.Biome == BiomeType.Jungle)     return 2;
                    return 1;
                }

                int ka = OrderKey(a);
                int kb = OrderKey(b);
                if (!isLeft) return kb.CompareTo(ka);
                return ka.CompareTo(kb);
            });

            int[] widths = AssignChainWidths(sideBiomes, G, rand);

            int cursor = gapStart;
            for (int i = 0; i < sideBiomes.Count; i++)
            {
                int w = widths[i];
                if (w <= 0) continue;
                if (cursor + w > gapEnd)
                    w = gapEnd - cursor;
                if (w <= 0) break;

                regions.Add(new WorldRegion(sideBiomes[i].Biome, cursor, cursor + w));
                cursor += w;
            }

            if (cursor < gapEnd)
                regions.Add(new WorldRegion(BiomeType.Forest, cursor, gapEnd));
        }

        /// <summary>
        /// Assign widths to a chain of biomes. Weight-proportional, clamped to MinWidth/MaxWidth.
        /// </summary>
        static int[] AssignChainWidths(
            List<WorldLayoutBiomeConfig> biomes, int totalSpace, DeterministicRandom rand)
        {
            int N = biomes.Count;
            int[] widths = new int[N];

            int totalMin = 0;
            for (int i = 0; i < N; i++)
                totalMin += biomes[i].MinWidth;

            if (totalMin > totalSpace && N > 1)
            {
                var trimmed = new List<WorldLayoutBiomeConfig>(biomes);
                while (trimmed.Count > 1)
                {
                    float minW = float.MaxValue;
                    int minIdx = 0;
                    for (int i = 0; i < trimmed.Count; i++)
                    {
                        if (trimmed[i].Weight < minW)
                        { minW = trimmed[i].Weight; minIdx = i; }
                    }
                    trimmed.RemoveAt(minIdx);

                    int newMin = 0;
                    for (int i = 0; i < trimmed.Count; i++)
                        newMin += trimmed[i].MinWidth;
                    if (newMin <= totalSpace)
                    {
                        biomes = trimmed;
                        N = biomes.Count;
                        widths = new int[N];
                        break;
                    }
                }
            }

            float totalWeight = 0f;
            for (int i = 0; i < N; i++)
                totalWeight += biomes[i].Weight;

            int[] suffixMin = new int[N];
            int running = 0;
            for (int i = N - 1; i >= 0; i--)
            {
                suffixMin[i] = running;
                running += biomes[i].MinWidth;
            }

            int remaining = totalSpace;
            for (int i = 0; i < N - 1; i++)
            {
                var cfg = biomes[i];
                int myMax = Math.Min(cfg.MaxWidth, remaining - suffixMin[i]);
                int myMin = Math.Min(cfg.MinWidth, myMax);

                float share = cfg.Weight / totalWeight;
                int target = (int)(totalSpace * share);
                float jitter = 1f + (rand.NextFloat() - 0.5f) * 0.5f;
                int width = (int)(target * jitter);
                width = Clamp(width, myMin, myMax);

                widths[i] = width;
                remaining -= width;
            }

            if (N > 0)
            {
                var lastCfg = biomes[N - 1];
                widths[N - 1] = Clamp(remaining, lastCfg.MinWidth, lastCfg.MaxWidth);

                if (widths[N - 1] < lastCfg.MinWidth && N > 1)
                {
                    int deficit = lastCfg.MinWidth - widths[N - 1];
                    for (int i = N - 2; i >= 0 && deficit > 0; i--)
                    {
                        int give = Math.Min(deficit, widths[i] - biomes[i].MinWidth);
                        if (give > 0)
                        {
                            widths[i] -= give;
                            deficit -= give;
                        }
                    }
                    widths[N - 1] = remaining + (lastCfg.MinWidth - deficit);
                }
            }

            return widths;
        }

        // ═══════════════════════════════════════
        //  Phase 5: Cleanup
        // ═══════════════════════════════════════

        static List<WorldRegion> FillSlivers(List<WorldRegion> regions, int worldMinX, int worldMaxX)
        {
            var result = new List<WorldRegion>();
            int cursor = worldMinX;

            regions.Sort((a, b) => a.MinX.CompareTo(b.MinX));

            for (int i = 0; i < regions.Count; i++)
            {
                var r = regions[i];
                if (r.MinX > cursor)
                    result.Add(new WorldRegion(BiomeType.Forest, cursor, r.MinX));
                result.Add(r);
                cursor = r.MaxX;
            }
            if (cursor < worldMaxX)
                result.Add(new WorldRegion(BiomeType.Forest, cursor, worldMaxX));

            return result;
        }

        static List<WorldRegion> MergeAdjacentSameType(List<WorldRegion> regions)
        {
            var result = new List<WorldRegion>();
            WorldRegion? pending = null;

            for (int i = 0; i < regions.Count; i++)
            {
                var r = regions[i];
                if (pending.HasValue && pending.Value.Biome == r.Biome)
                    pending = new WorldRegion(r.Biome, pending.Value.MinX, r.MaxX);
                else
                {
                    if (pending.HasValue) result.Add(pending.Value);
                    pending = r;
                }
            }
            if (pending.HasValue) result.Add(pending.Value);

            return result;
        }

        // ═══════════════════════════════════════
        //  Convenience index detection
        // ═══════════════════════════════════════

        static (int forestIdx, int desertWestIdx, int desertEastIdx,
                int snowIdx, int jungleIdx, int dungeonIdx)
        DetectIndices(List<WorldRegion> regions, int spawnX)
        {
            int forestIdx = -1, desertWestIdx = -1, desertEastIdx = -1;
            int snowIdx = -1, jungleIdx = -1, dungeonIdx = -1;

            for (int i = 0; i < regions.Count; i++)
            {
                var r = regions[i];
                switch (r.Biome)
                {
                    case BiomeType.Forest:
                        if (forestIdx < 0) forestIdx = i;
                        break;
                    case BiomeType.Desert:
                        if (r.CenterX < spawnX && desertWestIdx < 0) desertWestIdx = i;
                        else if (r.CenterX >= spawnX && desertEastIdx < 0) desertEastIdx = i;
                        break;
                    case BiomeType.Snow:
                        if (snowIdx < 0) snowIdx = i;
                        break;
                    case BiomeType.Jungle:
                        if (jungleIdx < 0) jungleIdx = i;
                        break;
                    case BiomeType.Corruption:
                        if (dungeonIdx < 0) dungeonIdx = i;
                        break;
                }
            }

            return (forestIdx, desertWestIdx, desertEastIdx, snowIdx, jungleIdx, dungeonIdx);
        }

        // ═══════════════════════════════════════
        //  Helpers
        // ═══════════════════════════════════════

        static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
