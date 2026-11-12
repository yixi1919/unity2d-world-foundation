using System;
using RandomMap.Core;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation.Passes
{
    // ═══════════════════════════════════════
    //  TerrainPassConfig
    // ═══════════════════════════════════════

    /// <summary>
    /// TerrainPass 的轻量级配置 struct。
    ///
    /// 注意：地表高度、起伏幅度、Block 类型等参数由 BiomeDefinition 控制，
    /// 不再由 TerrainPassConfig 硬编码。此处仅配置基础地形噪声。
    ///
    /// 为什么 SurfaceBaseHeight/HeightAmplitude/DirtThickness 移除了：
    ///   旧设计对所有列使用统一参数 → 沙漠和雪山看起来一样。
    ///   新设计中，TerrainPass 从 ChunkBiomeData 读取每列的群系，
    ///   通过 BiomeTable.GetBlended() 获取该列的地形参数。
    ///   基础噪声提供底层地形形状，群系参数提供高度偏移和缩放。
    /// </summary>
    [Serializable]
    public struct TerrainPassConfig
    {
        /// <summary>
        /// 基础地形噪声的空间频率。
        /// 值越小 → 山丘越宽阔；值越大 → 起伏越密集。
        /// 建议 0.003-0.04。
        ///
        /// 注意：每个群系可通过 BiomeDefinition.FrequencyScale 调节此基础频率。
        /// 有效频率 = NoiseFrequency * FrequencyScale。
        /// </summary>
        public float NoiseFrequency;

        /// <summary>FBM 叠层数。1 = 纯 Perlin（圆润），4-6 = 自然地形（细节丰富）。</summary>
        public int Octaves;

        /// <summary>FBM 频率倍增因子。典型值 2.0。</summary>
        public float Lacunarity;

        /// <summary>FBM 振幅衰减因子。典型值 0.5。</summary>
        public float Persistence;

        // ───────────────────────────────
        //  默认
        // ───────────────────────────────

        public static TerrainPassConfig Default => new TerrainPassConfig
        {
            NoiseFrequency = 0.008f,
            Octaves        = 4,
            Lacunarity     = 2.0f,
            Persistence    = 0.5f,
        };

        // ───────────────────────────────
        //  构建
        // ───────────────────────────────

        /// <summary>
        /// 从此配置构建可执行的 TerrainPass。
        ///
        /// 噪声在构造时一次性创建（含 FBM 包装），后续 Execute 零分配。
        /// </summary>
        public readonly TerrainPass Build(int seed)
        {
            var perlin = new PerlinNoise2D(seed, NoiseFrequency);
            INoise2D noise = Octaves > 1
                ? new FBMModifier(perlin, Octaves, Lacunarity, Persistence)
                : perlin;

            return new TerrainPass(noise);
        }
    }

    // ═══════════════════════════════════════
    //  TerrainPass
    // ═══════════════════════════════════════

    /// <summary>
    /// 基础地形生成 Pass — 基于群系参数填充 Stone/Subsurface/Air。
    ///
    /// 执行时机：Order=10（紧接 BiomePass 之后，CavePass 之前）。
    ///
    /// 职责:
    ///   对每列读取 ChunkBiomeData，获取混合后的 BiomeDefinition，
    ///   使用群系特定的高度/Block 参数生成列数据。
    ///
    /// 生成规则（每列）:
    ///   effectiveSurfaceY = biomeDef.BaseHeight + noise * biomeDef.HeightScale
    ///
    ///   worldY >  effectiveSurfaceY                            → Air (默认已零初始化)
    ///   worldY <= effectiveSurfaceY
    ///     && worldY >  effectiveSurfaceY - subsurfaceThickness → SubsurfaceBlock
    ///   worldY <= effectiveSurfaceY - subsurfaceThickness      → DeepBlock
    ///
    ///   地表 Block (SurfaceBlock) 由 GrassPass（Order=350）放置。
    ///   这与当前架构一致：TerrainPass 做粗填，GrassPass 做地表精修。
    ///
    /// Chunk 边界连续性:
    ///   - 群系噪声绝对坐标采样 → 相邻 Chunk 共享列的 biome 一致
    ///   - 地形噪声绝对坐标采样 → 相邻 Chunk 共享列的高度一致
    ///
    /// Deterministic 保障:
    ///   - 只依赖 seed（噪声）+ biome（由 BiosePass 确定性写入）
    ///   - 同一 (seed, worldX) → 永远相同的地形
    /// </summary>
    public readonly struct TerrainPass : IGenerationPass
    {
        // ───────────────────────────────
        //  不可变状态
        // ───────────────────────────────

        /// <summary>基础地形噪声（FBM 包装的 Perlin，频率已内嵌）。
        /// 通过 worldX * biomeDef.FrequencyScale 实现每群系不同起伏密度。</summary>
        readonly INoise2D heightNoise;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public TerrainPass(INoise2D heightNoise)
        {
            this.heightNoise = heightNoise
                ?? throw new ArgumentNullException(nameof(heightNoise));
        }

        // ═══════════════════════════════════════
        //  IGenerationPass
        // ═══════════════════════════════════════

        public string Name   => "Terrain";
        public uint   PassId => GenerationPassSeed.Terrain;
        public int    Order  => 10;

        /// <summary>
        /// 执行地形填充。零分配。
        /// </summary>
        public GenerationPassResult Execute(ref ChunkGenerationContext ctx)
        {
            int sizeX   = ctx.SizeX;
            int sizeY   = ctx.SizeY;
            int originX = ctx.OriginX;
            int originY = ctx.OriginY;
            var noise   = heightNoise;

            // ── 读取 BiomeData ──
            var biomeData = ctx.ChunkData.BiomeData;
            if (biomeData == null)
            {
                // BiomePass 未执行 —— 使用 Forest 默认参数安全降级
                FillWithFallback(ref ctx, sizeX, sizeY, originX, originY, noise);
                if (ChunkGenerationDebugger.Enabled)
                {
                    int solid = ChunkGenerationDebugger.CountSolid(
                        ctx.ChunkData.Blocks.Raw, sizeX * sizeY);
                    ChunkGenerationDebugger.RecordTerrain(ctx.ChunkData.Position, solid);
                }
                return GenerationPassResult.Ok;
            }

            // ── 逐列处理 ──
            for (int lx = 0; lx < sizeX; lx++)
            {
                // ── 获取该列的群系混合参数 ──
                BiomeType primary     = biomeData[lx];
                BiomeType blendTo     = biomeData.BlendTo[lx];
                float     blendWeight = biomeData.BlendWeights[lx];

                if (primary == BiomeType.None)
                    continue; // 未分配群系的列（不应出现），保留 Air

                BiomeDefinition primaryDef   = BiomeTable.Get(primary);
                BiomeDefinition secondaryDef = blendTo != BiomeType.None
                    ? BiomeTable.Get(blendTo)
                    : default;
                BiomeDefinition def = BiomeTable.Blend(primaryDef, secondaryDef, blendWeight);

                int worldX = originX + lx;

                // ── 采样高度噪声（群系频率调节） ──
                float freqScale = def.FrequencyScale > 0.001f ? def.FrequencyScale : 1f;
                float noiseVal  = noise.Sample(worldX * freqScale, 0);
                int   surfaceY  = (int)(def.BaseHeight + noiseVal * def.HeightScale);

                int subsurfaceThickness = def.SubsurfaceThickness;
                ushort subsurfaceType   = (ushort)def.SubsurfaceBlock;
                ushort deepType         = (ushort)def.DeepBlock;

                for (int ly = 0; ly < sizeY; ly++)
                {
                    int worldY = originY + ly;

                    if (worldY > surfaceY)
                        continue; // Air

                    ref BlockData block = ref ctx.GetBlock(lx, ly);

                    if (worldY > surfaceY - subsurfaceThickness)
                        block.typeId = subsurfaceType;
                    else
                        block.typeId = deepType;
                }
            }

#if UNITY_EDITOR
            // 调试统计：每 50 个 Chunk 输出一次地形填充率
            if ((originX / sizeX) % 10 == 0 && (originY / sizeY) % 5 == 0)
            {
                int stone = 0, dirt = 0, air = 0;
                var raw = ctx.ChunkData.Blocks.Raw;
                for (int i = 0; i < raw.Length; i++)
                {
                    ushort t = raw[i].typeId;
                    if (t == (ushort)BlockType.Stone) stone++;
                    else if (t == (ushort)BlockType.Dirt) dirt++;
                    else if (t == 0) air++;
                }
                int total = raw.Length;
                float solidPct = (stone + dirt) * 100f / total;
                UnityEngine.Debug.Log($"[Terrain] Chunk({ctx.ChunkData.Position}) " +
                          $"surfaceY≈{originY + sizeY / 2}: Stone={stone} Dirt={dirt} Air={air} " +
                          $"solid={solidPct:F0}% (期望地表以下≈100%)");
            }
#endif

            if (ChunkGenerationDebugger.Enabled)
            {
                int solid = ChunkGenerationDebugger.CountSolid(
                    ctx.ChunkData.Blocks.Raw, sizeX * sizeY);
                ChunkGenerationDebugger.RecordTerrain(ctx.ChunkData.Position, solid);
            }

            return GenerationPassResult.Ok;
        }

        /// <summary>
        /// BiomeData 为 null 时的兜底路径。使用 Forest 默认参数。
        /// 这确保在管线配置错误时仍能生成可用的地形。
        /// </summary>
        static void FillWithFallback(
            ref ChunkGenerationContext ctx,
            int sizeX, int sizeY, int originX, int originY,
            INoise2D noise)
        {
            var def = BiomeDefinition.Forest;
            ushort subType = (ushort)def.SubsurfaceBlock;
            ushort deepType = (ushort)def.DeepBlock;
            int subThick = def.SubsurfaceThickness;
            float freqScale = def.FrequencyScale > 0.001f ? def.FrequencyScale : 1f;

            for (int lx = 0; lx < sizeX; lx++)
            {
                int worldX = originX + lx;
                float n = noise.Sample(worldX * freqScale, 0);
                int surfaceY = (int)(def.BaseHeight + n * def.HeightScale);

                for (int ly = 0; ly < sizeY; ly++)
                {
                    int worldY = originY + ly;
                    if (worldY > surfaceY) continue;
                    ref BlockData block = ref ctx.GetBlock(lx, ly);
                    block.typeId = worldY > surfaceY - subThick ? subType : deepType;
                }
            }
        }

        public override readonly string ToString()
            => $"TerrainPass(noise={heightNoise})";
    }
}
