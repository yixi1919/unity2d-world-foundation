using System.Collections.Generic;
using RandomMap.Core;
using RandomMap.Generation.Noise;
using RandomMap.Generation.Passes;

namespace RandomMap.Generation.Structure
{
    /// <summary>
    /// World-Level 结构预留 Pass — 在世界创建时运行一次，生成 StructureManifest。
    ///
    /// 这不是 IGenerationPass（它不处理单个 Chunk），而是整个世界的预生成步骤。
    ///
    /// 执行时机: Pipeline 构建之前，Chunk 生成之前。
    ///
    /// 职责:
    ///   1. 遍历 StructureRegistry 中所有已注册类型（按 Priority 降序）
    ///   2. 对每个类型，在世界 X 轴上按 GridSpacing 步进生成候选点位
    ///   3. 用 seeded noise 判断每个候选点是否放置
    ///   4. 检查群系约束（查询 WorldLayout → 验证 AllowedBiomes）
    ///   5. 估计地表高度（查询 WorldLayout 获取 biome + 采样地形噪声）
    ///   6. 检查 overlap（与已放置结构不重叠）
    ///   7. 通过所有检查 → 创建 StructureInstance，加入 StructureManifest
    ///
    /// 为什么使用 WorldLayout 替代噪声→群系映射:
    ///   WorldLayout 提供宏观 biome 区域分布（Terraria 风格大区块），
    ///   比纯噪声映射更可预测、更符合 progression 设计。
    ///   结构放置使用 layout.GetBiomeAt(worldX) 直接查询区域类型，
    ///   不再需要 biomeNoise + BiomeBand 间接映射。
    ///
    /// 为什么需要估计地表高度:
    ///   StructureReservePass 在 Chunk 生成之前运行。此时没有 SurfaceData。
    ///   但需要知道结构的 Y 坐标。通过采样与 TerrainPass 相同的噪声，
    ///   结合 BiomeDefinition 的高度参数，可以精确预测地表高度。
    ///   因为整个系统是 deterministic 的，预测与实际生成完全一致。
    ///
    /// Deterministic 保障:
    ///   - 所有随机通过 DeterministicRandom（基于 WorldSeed + StructureType 派生）
    ///   - 噪声采样使用绝对世界坐标
    ///   - 相同 seed → 永远相同的结构布局
    ///
    /// 线程安全:
    ///   - 仅在主线程创建世界时执行一次
    ///   - 输出的 StructureManifest 后续只读
    /// </summary>
    public static class StructureReservePass
    {
        /// <summary>
        /// 执行结构预留，返回填充好的 StructureManifest。
        ///
        /// 参数:
        ///   worldSeed    — 世界种子
        ///   settings     — 世界配置（提供边界信息）
        ///   biomeNoise   — 群系噪声（与 BiomePass 使用相同的 seed + frequency）
        ///   bands        — 群系映射规则（与 BiomePassConfig.Bands 相同）
        ///   terrainNoise — 地形噪声（与 TerrainPass 使用相同的 seed + frequency）
        ///
        /// 为什么传入噪声而非内部构造:
        ///   调用方（WorldGenerationTester）掌握正确的 seed 和 frequency。
        ///   StructureReservePass 只负责放置逻辑，不负责噪声配置。
        ///   这保持了单一职责（噪声配置属于 Pass config，放置逻辑属于 ReservePass）。
        /// </summary>
        public static StructureManifest Execute(
            WorldSeed worldSeed,
            WorldSettings settings,
            INoise2D biomeNoise,
            BiomeBand[] bands,
            INoise2D terrainNoise)
        {
            var manifest = new StructureManifest();
            var worldBounds = new WorldBounds(settings);

            // ── 按 Priority 降序遍历所有注册类型 ──
            foreach (var type in StructureRegistry.RegisteredTypes)
            {
                var cfg = StructureRegistry.GetConfig(type);
                int placedCount = 0;

                // 类型专属种子（用于网格偏移和候选随机）
                uint typeSalt = (uint)type * 12347u;
                var gridRand = new DeterministicRandom(
                    worldSeed.IntSeed ^ (int)typeSalt);

                // 网格起始偏移（随机化，避免所有类型对齐到同一网格）
                float gridOffset = gridRand.NextFloat(0f, cfg.GridSpacing);

                // ── 沿世界 X 轴步进 ──
                float stepX = cfg.GridSpacing;
                int worldMinX = worldBounds.BlockMinX;
                int worldMaxX = worldBounds.BlockMaxX;

                for (float fx = worldMinX + gridOffset; fx < worldMaxX; fx += stepX)
                {
                    if (cfg.MaxInstances > 0 && placedCount >= cfg.MaxInstances)
                        break;

                    int cx = (int)fx;

                    // ── 候选随机（确定性） ──
                    var cellRand = new DeterministicRandom(
                        worldSeed.IntSeed ^ (int)typeSalt ^ (cx * 16777619));

                    // 噪声阈值检查
                    float placementNoise = cellRand.NextFloat(0f, 1f);
                    if (placementNoise < cfg.Threshold)
                        continue;

                    // ── 确定 X 位置（格内抖动） ──
                    float jitterX = cellRand.NextFloat(-stepX * 0.3f, stepX * 0.3f);
                    int worldX = (int)(fx + jitterX);
                    worldX = Clamp(worldX, worldMinX, worldMaxX - 1);
                    if (System.Math.Abs(worldX) < cfg.MinDistanceFromOrigin) continue;

                    var template = StructureTemplateLibrary.Choose(type, worldSeed.IntSeed ^ cx);
                    if (template != null)
                    {
                        cfg = template.Placement != null ? template.Placement.Build(template) : StructurePlacementConfig.FixedTemplate(type, template.Width, template.Height, cfg.PlaceOnSurface);
                        cfg.AnchorX=template.AnchorX;cfg.AnchorY=template.AnchorY;
                    }

                    // ── 群系检查 ──
                    if (cfg.AllowedBiomes != null && cfg.AllowedBiomes.Length > 0)
                    {
                        float bn = biomeNoise.Sample(worldX, 0);
                        BiomeType biome = MapNoiseToBiome(bn, bands);
                        if (!IsBiomeAllowed(biome, cfg.AllowedBiomes))
                            continue;
                    }

                    // ── 确定 Y 位置 ──
                    int worldY;
                    if (cfg.PlaceOnSurface)
                    {
                        // 预测地表高度
                        float bn = biomeNoise.Sample(worldX, 0);
                        BiomeType biome = MapNoiseToBiome(bn, bands);
                        var biomeDef  = BiomeTable.Get(biome);
                        float freqScale = biomeDef.FrequencyScale > 0.001f
                            ? biomeDef.FrequencyScale : 1f;
                        float tn = terrainNoise.Sample(worldX * freqScale, 0);
                        int surfaceY = (int)(biomeDef.BaseHeight + tn * biomeDef.HeightScale);
                        worldY = surfaceY + cfg.SurfaceOffsetY;
                    }
                    else
                    {
                        // 非地表结构：使用候选 Y 坐标（未来扩展）
                        worldY = cfg.UndergroundY;
                    }

                    // ── 结构尺寸（确定性随机变化） ──
                    int width  = cellRand.NextInt(cfg.MinWidth, cfg.MaxWidth + 1);
                    int height = cellRand.NextInt(cfg.MinHeight, cfg.MaxHeight + 1);

                    // 包围盒（中心对齐）
                    var bounds = cfg.UseBottomAnchor
                        ? new StructureBoundingBox(worldX - cfg.AnchorX, worldY - cfg.AnchorY, worldX - cfg.AnchorX + width, worldY - cfg.AnchorY + height)
                        : StructureBoundingBox.FromCenter(worldX, worldY, width / 2, height / 2);

                    var snapshot=template!=null?template.Snapshot():null;
                    var reserved=new StructureInstance(type,bounds,0,0,snapshot).ReservedBounds;
                    if (!bounds.IsValid || reserved.MinX < worldBounds.BlockMinX || reserved.MaxX > worldBounds.BlockMaxX || reserved.MinY < worldBounds.BlockMinY || reserved.MaxY > worldBounds.BlockMaxY)
                        continue;

                    // ── Overlap 检查 ──
                    bool overlaps = false;
                    for (int i = 0; i < manifest.TotalCount; i++)
                    {
                        if (Expanded(manifest.AllStructures[i].ReservedBounds, cfg.Clearance).Overlaps(reserved))
                        {
                            overlaps = true;
                            break;
                        }
                    }
                    if (overlaps)
                        continue;

                    // ── 创建实例 ──
                    int instanceSeed = worldSeed.IntSeed
                        ^ (int)typeSalt
                        ^ (placedCount * 252149039);
                    var instance = new StructureInstance(
                        type, bounds, instanceSeed, placedCount, snapshot);

                    manifest.Add(instance);
                    placedCount++;
                }
            }

            return manifest;
        }

        /// <summary>
        /// 执行结构预留（Layout 版本 — 推荐）。
        ///
        /// 使用 WorldLayout 直接查询 biome 类型，不再需要 biomeNoise + Bands 映射。
        /// 这是 Terraria 风格世界生成的首选路径。
        /// </summary>
        /// <param name="worldSeed">世界种子</param>
        /// <param name="settings">世界配置</param>
        /// <param name="layout">世界群系布局（由 WorldLayoutGenerator 生成）</param>
        /// <param name="terrainNoise">地形噪声（用于地表高度预测）</param>
        public static StructureManifest Execute(
            WorldSeed worldSeed,
            WorldSettings settings,
            WorldLayout layout,
            INoise2D terrainNoise)
        {
            var manifest = new StructureManifest();
            var worldBounds = new WorldBounds(settings);

            foreach (var type in StructureRegistry.RegisteredTypes)
            {
                var cfg = StructureRegistry.GetConfig(type);
                int placedCount = 0;

                uint typeSalt = (uint)type * 12347u;
                var gridRand = new DeterministicRandom(
                    worldSeed.IntSeed ^ (int)typeSalt);

                float gridOffset = gridRand.NextFloat(0f, cfg.GridSpacing);

                float stepX = cfg.GridSpacing;
                int worldMinX = worldBounds.BlockMinX;
                int worldMaxX = worldBounds.BlockMaxX;

                for (float fx = worldMinX + gridOffset; fx < worldMaxX; fx += stepX)
                {
                    if (cfg.MaxInstances > 0 && placedCount >= cfg.MaxInstances)
                        break;

                    int cx = (int)fx;

                    var cellRand = new DeterministicRandom(
                        worldSeed.IntSeed ^ (int)typeSalt ^ (cx * 16777619));

                    float placementNoise = cellRand.NextFloat(0f, 1f);
                    if (placementNoise < cfg.Threshold)
                        continue;

                    float jitterX = cellRand.NextFloat(-stepX * 0.3f, stepX * 0.3f);
                    int worldX = (int)(fx + jitterX);
                    worldX = Clamp(worldX, worldMinX, worldMaxX - 1);
                    if (System.Math.Abs(worldX) < cfg.MinDistanceFromOrigin) continue;

                    var template = StructureTemplateLibrary.Choose(type, worldSeed.IntSeed ^ cx);
                    if (template != null)
                    {
                        cfg = template.Placement != null ? template.Placement.Build(template) : StructurePlacementConfig.FixedTemplate(type, template.Width, template.Height, cfg.PlaceOnSurface);
                        cfg.AnchorX=template.AnchorX;cfg.AnchorY=template.AnchorY;
                    }

                    // ── 群系检查（使用 Layout Primary biome） ──
                    if (cfg.AllowedBiomes != null && cfg.AllowedBiomes.Length > 0)
                    {
                        BiomeType biome = layout.GetPrimaryBiomeAt(worldX);
                        if (!IsBiomeAllowed(biome, cfg.AllowedBiomes))
                            continue;
                    }

                    // ── 确定 Y 位置 ──
                    int worldY;
                    if (cfg.PlaceOnSurface)
                    {
                        BiomeType biome = layout.GetPrimaryBiomeAt(worldX);
                        var biomeDef  = BiomeTable.Get(biome);
                        float freqScale = biomeDef.FrequencyScale > 0.001f
                            ? biomeDef.FrequencyScale : 1f;
                        float tn = terrainNoise.Sample(worldX * freqScale, 0);
                        int surfaceY = (int)(biomeDef.BaseHeight + tn * biomeDef.HeightScale);
                        worldY = surfaceY + cfg.SurfaceOffsetY;
                    }
                    else
                    {
                        worldY = cfg.UndergroundY;
                    }

                    int width  = cellRand.NextInt(cfg.MinWidth, cfg.MaxWidth + 1);
                    int height = cellRand.NextInt(cfg.MinHeight, cfg.MaxHeight + 1);

                    var bounds = cfg.UseBottomAnchor
                        ? new StructureBoundingBox(worldX - cfg.AnchorX, worldY - cfg.AnchorY, worldX - cfg.AnchorX + width, worldY - cfg.AnchorY + height)
                        : StructureBoundingBox.FromCenter(worldX, worldY, width / 2, height / 2);

                    var snapshot=template!=null?template.Snapshot():null;
                    var reserved=new StructureInstance(type,bounds,0,0,snapshot).ReservedBounds;
                    if (!bounds.IsValid || reserved.MinX < worldBounds.BlockMinX || reserved.MaxX > worldBounds.BlockMaxX || reserved.MinY < worldBounds.BlockMinY || reserved.MaxY > worldBounds.BlockMaxY)
                        continue;

                    bool overlaps = false;
                    for (int i = 0; i < manifest.TotalCount; i++)
                    {
                        if (Expanded(manifest.AllStructures[i].ReservedBounds, cfg.Clearance).Overlaps(reserved))
                        {
                            overlaps = true;
                            break;
                        }
                    }
                    if (overlaps)
                        continue;

                    int instanceSeed = worldSeed.IntSeed
                        ^ (int)typeSalt
                        ^ (placedCount * 252149039);
                    var instance = new StructureInstance(
                        type, bounds, instanceSeed, placedCount, snapshot);

                    manifest.Add(instance);
                    placedCount++;
                }
            }

            return manifest;
        }

        // ───────────────────────────────
        //  辅助
        // ───────────────────────────────

        static StructureBoundingBox Expanded(StructureBoundingBox b, int amount) =>
            new StructureBoundingBox(b.MinX - amount, b.MinY - amount, b.MaxX + amount, b.MaxY + amount);

        static BiomeType MapNoiseToBiome(float noiseValue, BiomeBand[] bands)
        {
            BiomeType result = BiomeType.None;
            for (int i = 0; i < bands.Length; i++)
            {
                if (noiseValue >= bands[i].MinNoise)
                    result = bands[i].Biome;
                else
                    break;
            }
            return result;
        }

        static bool IsBiomeAllowed(BiomeType biome, BiomeType[] allowed)
        {
            for (int i = 0; i < allowed.Length; i++)
                if (allowed[i] == biome)
                    return true;
            return false;
        }

        static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
