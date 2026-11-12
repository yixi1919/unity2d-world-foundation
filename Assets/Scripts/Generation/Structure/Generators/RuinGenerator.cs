using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation.Structure.Generators
{
    /// <summary>
    /// 废墟生成器。
    ///
    /// 生成一个破损的石砖结构:
    ///   - StoneBrick / Gravel 混合墙壁（部分缺失）
    ///   - Gravel 地板（不完整）
    ///   - 无天花板
    ///   - 内部有随机碎片
    ///
    /// 为什么墙壁随机缺失:
    ///   用 seed 派生的概率决定每个 block 是否存在。
    ///   同一 seed 在同一坐标永远给出同一结果（deterministic）。
    ///   相邻 chunk 在边界处共享坐标 → 一致的缺失模式。
    /// </summary>
    public readonly struct RuinGenerator : IStructureGenerator
    {
        public StructureType Type => StructureType.Ruin;

        public void Generate(ref ChunkGenerationContext ctx, StructureInstance instance)
        {
            var bounds = instance.Bounds;
            var chunk  = ctx.ChunkData.Bounds;

            if (!bounds.GetChunkIntersection(chunk,
                    out int lx0, out int ly0, out int lx1, out int ly1))
                return;

            var rand = new DeterministicRandom(instance.Seed);

            int relMinX = bounds.MinX;
            int relMinY = bounds.MinY;
            int width   = bounds.Width;
            int height  = bounds.Height;

            // 预设缺口位置（确定性随机）
            int gapCount = rand.NextInt(1, 4);
            var gapPositions = new (int relX, int relY, int w, int h)[gapCount];
            for (int g = 0; g < gapCount; g++)
            {
                gapPositions[g] = (
                    rand.NextInt(0, width),
                    rand.NextInt(0, height),
                    rand.NextInt(1, 3),
                    rand.NextInt(1, 3));
            }

            for (int lx = lx0; lx < lx1; lx++)
            {
                int worldX = chunk.BlockMinX + lx;
                int relX   = worldX - relMinX;

                for (int ly = ly0; ly < ly1; ly++)
                {
                    int worldY = chunk.BlockMinY + ly;
                    int relY   = worldY - relMinY;

                    // ── 检查是否在缺口内 ──
                    bool inGap = false;
                    for (int g = 0; g < gapCount; g++)
                    {
                        var gap = gapPositions[g];
                        if (relX >= gap.relX && relX < gap.relX + gap.w
                            && relY >= gap.relY && relY < gap.relY + gap.h)
                        {
                            inGap = true;
                            break;
                        }
                    }
                    if (inGap)
                        continue; // 缺口 → 不放置 block

                    ref var block = ref ctx.GetBlock(lx, ly);

                    // ── 地板: Gravel（不完整概率） ──
                    if (relY == 0)
                    {
                        float floorChance = 0.7f;
                        // 用坐标哈希做确定性概率（避免随机生成器调用过多）
                        int hash = unchecked((worldX * 92837111) ^ (worldY * 68928701) ^ instance.Seed);
                        if ((hash & 0x7FFFFFFF) < floorChance * int.MaxValue)
                        {
                            block.typeId = (ushort)BlockType.Gravel;
                        }
                        continue;
                    }

                    // ── 墙壁: StoneBrick 或 Gravel（仅边框） ──
                    bool isWall = relX == 0 || relX == width - 1;
                    bool isTop  = relY == height - 1;

                    if (isWall && relY < height)
                    {
                        // 墙壁存在概率
                        float wallChance = 0.75f;
                        int h = unchecked((worldX * 78922123) ^ (worldY * 43567987) ^ instance.Seed);
                        if ((h & 0x7FFFFFFF) < wallChance * int.MaxValue)
                        {
                            block.typeId = (ushort)((h & 3) == 0
                                ? BlockType.Gravel
                                : BlockType.StoneBrick);
                        }
                        continue;
                    }

                    // ── 顶部残骸 ──
                    if (isTop && rand.NextFloat(0f, 1f) > 0.5f)
                    {
                        block.typeId = (ushort)BlockType.Gravel;
                        continue;
                    }

                    // ── 内部碎片（稀疏） ──
                    if (relX > 0 && relX < width - 1 && relY > 0 && relY < height - 1)
                    {
                        int h2 = unchecked((worldX * 34762843) ^ (worldY * 98245163) ^ instance.Seed);
                        if ((h2 & 0x7FFFFFFF) < 0.08f * int.MaxValue)
                        {
                            block.typeId = (ushort)BlockType.Gravel;
                        }
                    }
                }
            }
        }
    }
}
