using RandomMap.Core;

namespace RandomMap.Generation.Passes
{
    // ═══════════════════════════════════════
    //  GrassPass (地表 Block 替换)
    // ═══════════════════════════════════════

    /// <summary>
    /// 地表 Block 替换 Pass — 将地表 SubsurfaceBlock 替换为群系对应的 SurfaceBlock。
    ///
    /// 执行时机：Order=350（紧接 SurfacePass 之后）。
    ///
    /// 职责：
    ///   利用 SurfaceData 缓存获取每列地表位置，
    ///   读取该列的群系（ChunkBiomeData），
    ///   若地表 Block 为该群系的 SubsurfaceBlock 且上方为 Air，
    ///   将其替换为该群系的 SurfaceBlock。
    ///
    /// 群系对应示例：
    ///   Forest: Dirt → Grass
    ///   Desert: Sand → Sand (SubsurfaceBlock==SurfaceBlock, 跳过)
    ///   Snow:   Dirt → Snow
    ///   Mountain: Stone → Stone (跳过)
    ///
    /// 为什么检查 SubsurfaceBlock 而非 Dirt：
    ///   旧设计硬编码 Dirt→Grass，无法处理沙漠/雪原等群系。
    ///   新设计以群系的 SubsurfaceBlock 为"原材料"，
    ///   替换为对应的 SurfaceBlock "成品"。
    ///   这样 TerrainPass 可以自由选择每个群系的 SubsurfaceBlock。
    ///
    /// Chunk 边界处理：
    ///   SurfaceData 存储绝对 worldY。若地表在相邻 Chunk 中，
    ///   跳过该列（由相邻 Chunk 的 GrassPass 处理）。
    /// </summary>
    public readonly struct GrassPass : IGenerationPass
    {
        // ═══════════════════════════════════════
        //  IGenerationPass
        // ═══════════════════════════════════════

        public string Name   => "Grass";
        public uint   PassId => GenerationPassSeed.Grass;
        public int    Order  => 350;

        /// <summary>全局单例。</summary>
        public static readonly GrassPass Instance = default;

        /// <summary>
        /// 执行地表 Block 替换。零分配。
        /// </summary>
        public GenerationPassResult Execute(ref ChunkGenerationContext ctx)
        {
            var surfaceData = ctx.ChunkData.SurfaceData;
            if (surfaceData == null)
                return GenerationPassResult.Ok;

            var biomeData = ctx.ChunkData.BiomeData;
            if (biomeData == null)
            {
                ApplyDefaultGrass(ref ctx, surfaceData);
                return GenerationPassResult.Ok;
            }

            int sizeX   = ctx.SizeX;
            int sizeY   = ctx.SizeY;
            int originY = ctx.OriginY;

            for (int lx = 0; lx < sizeX; lx++)
            {
                int surfaceWorldY = surfaceData[lx];
                if (surfaceWorldY == int.MinValue)
                    continue;

                int localY = surfaceWorldY - originY;
                if (localY < 0 || localY >= sizeY)
                    continue;

                // ── 读取群系 ──
                BiomeType biome = biomeData[lx];
                if (biome == BiomeType.None)
                    biome = BiomeType.Forest; // 未分配 → 兜底

                BiomeDefinition def = BiomeTable.Get(biome);

                // 若 SurfaceBlock == SubsurfaceBlock，无需替换
                if (def.SurfaceBlock == def.SubsurfaceBlock)
                    continue;

                ref BlockData surfaceBlock = ref ctx.GetBlock(lx, localY);

                // 仅当当前 Block 是 SubsurfaceBlock 时才替换
                if (surfaceBlock.typeId != (ushort)def.SubsurfaceBlock)
                    continue;

                // 检查上方是否为 Air
                int aboveLocalY = localY + 1;
                if (aboveLocalY < sizeY)
                {
                    if (ctx.GetBlock(lx, aboveLocalY).typeId != 0)
                        continue;
                }
                // aboveLocalY >= sizeY → 上方在相邻 Chunk，
                // 由 SurfaceData 定义保证为 Air

                surfaceBlock.typeId = (ushort)def.SurfaceBlock;
            }

            return GenerationPassResult.Ok;
        }

        /// <summary>
        /// 无 BiomeData 时的兜底：Forest 默认行为（Dirt→Grass）。
        /// </summary>
        static void ApplyDefaultGrass(ref ChunkGenerationContext ctx, ChunkSurfaceData surfaceData)
        {
            int sizeX   = ctx.SizeX;
            int sizeY   = ctx.SizeY;
            int originY = ctx.OriginY;
            ushort grassType  = (ushort)BlockType.Grass;
            ushort dirtType   = (ushort)BlockType.Dirt;

            for (int lx = 0; lx < sizeX; lx++)
            {
                int surfaceWorldY = surfaceData[lx];
                if (surfaceWorldY == int.MinValue) continue;

                int localY = surfaceWorldY - originY;
                if (localY < 0 || localY >= sizeY) continue;

                ref BlockData block = ref ctx.GetBlock(lx, localY);
                if (block.typeId != dirtType) continue;

                int aboveLocalY = localY + 1;
                if (aboveLocalY < sizeY && ctx.GetBlock(lx, aboveLocalY).typeId != 0)
                    continue;

                block.typeId = grassType;
            }
        }

        public override readonly string ToString() => "GrassPass";
    }
}
